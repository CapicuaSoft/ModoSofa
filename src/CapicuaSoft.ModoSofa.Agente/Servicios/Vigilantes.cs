// ModoSofá (CapicuaSoft) - Convierte el PC de trabajo en una consola de salón.
// Copyright (C) 2026  José Luis Bautista Martín
//
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public
// License as published by the Free Software Foundation; either
// version 2.1 of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA

using CapicuaSoft.ModoSofa.Agente.Efectos;
using CapicuaSoft.ModoSofa.Agente.Win32;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Servicios;

/// <summary>Detecta la tele por su nombre EDID y entra o sale del modo sofá solo.</summary>
public sealed class VigilantePantallas(
    Configuracion config, Pantallas pantallas, IdentidadTele identidad, ModoServicio modo, RegistroAcciones registro,
    ILogger<VigilantePantallas> log) : BackgroundService
{
    public bool TeleConectada { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var detector = new DetectorTele(config.Tele.EsperaDeteccionMs);
        string? ultimoError = null;
        var noDisponibles = false;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var lista = pantallas.Conectadas();
                var tele = identidad.Pantalla(lista);
                var conectada = tele is not null && lista.Any(p => p.Nombre.Contains(tele, StringComparison.OrdinalIgnoreCase));
                TeleConectada = conectada;
                switch (detector.Procesar(conectada, Environment.TickCount64))
                {
                    case true:
                        log.LogInformation("Tele conectada.");
                        if (config.Tele.EntrarAlConectar && modo.Modo == Modo.Trabajo)
                            registro.Lanzar("modo.sofa", "tele");
                        break;
                    case false:
                        log.LogInformation("Tele desconectada.");
                        if (config.Tele.SalirAlDesconectar && modo.Modo == Modo.Sofa)
                            registro.Lanzar("modo.trabajo", "tele");
                        break;
                }
                ultimoError = null;
                if (noDisponibles) log.LogInformation("Las pantallas se pueden consultar de nuevo.");
                noDisponibles = false;
            }
            catch (PantallasNoDisponibles ex)
            {
                // Sesión bloqueada, escritorio remoto o pantallas cambiando: se espera sin cambiar
                // el estado de la tele y sin llenar el log.
                if (!noDisponibles)
                    log.LogInformation("Windows no deja consultar las pantallas ahora (código {Codigo}: sesión bloqueada, escritorio remoto o pantallas cambiando); se reintenta.", ex.Codigo);
                noDisponibles = true;
            }
            catch (Exception ex) when (ex.Message != ultimoError)
            {
                ultimoError = ex.Message;
                log.LogWarning(ex, "No se pudo consultar las pantallas.");
            }
            catch { /* mismo error que la vez anterior: no repetir en el log */ }

            await Task.Delay(1000, ct);
        }
    }
}

/// <summary>
/// En modo sofá, si una ventana de un programa de trabajo (los que tenían ventanas al entrar) se
/// pone delante, se minimiza y se devuelve el foco al juego. Los procesos nuevos —juegos y
/// lanzadores— nunca se tocan, así que un juego desconocido no puede ser minimizado por error.
/// </summary>
public sealed class GuardianFoco(
    Configuracion config, ModoServicio modo, Ventanas ventanas, Lanzadores lanzadores, IOverlay overlay,
    ILogger<GuardianFoco> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.Guardian.Activado) return;
        var avisadas = new HashSet<IntPtr>();

        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(config.Guardian.IntervaloMs, ct);
            if (modo.Modo != Modo.Sofa || !modo.GuardianActivo || overlay.Visible)
            {
                avisadas.Clear();
                continue;
            }

            try
            {
                var delante = Nativo.GetForegroundWindow();
                if (delante == IntPtr.Zero) continue;
                var raiz = Nativo.GetAncestor(delante, Nativo.GA_ROOTOWNER);
                if (raiz == IntPtr.Zero) raiz = delante;
                var pid = Nativo.ProcesoDeVentana(raiz);
                if (pid == Environment.ProcessId || !modo.ProcesosTrabajo.Contains(pid)) continue;
                if (!Ventanas.EsDeUsuario(raiz)) continue;

                if (avisadas.Add(raiz))
                    log.LogInformation("Guardián: «{Titulo}» ({Proceso}) se puso delante; se aparta.",
                        Nativo.TextoVentana(raiz), Ventanas.NombreProceso(pid));
                ventanas.Minimizar(raiz);
                await Task.Delay(150, ct);
                var activo = lanzadores.Detectar();
                if (activo.Hwnd != IntPtr.Zero) ventanas.Enfocar(activo.Hwnd);
            }
            catch (Exception ex)
            {
                log.LogDebug(ex, "Guardián de foco.");
            }
        }
    }
}

/// <summary>Lee los mandos (XInput) en un hilo propio y convierte combinaciones en acciones.</summary>
public sealed class MandoServicio(
    Configuracion config, RegistroAcciones registro, IOverlay overlay, ILogger<MandoServicio> log) : BackgroundService
{
    public int Conectados { get; private set; }

    protected override Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.Mando.Activado) return Task.CompletedTask;

        DetectorCombos detector;
        try
        {
            detector = DetectorCombos.DesdeConfig(config.Mando);
        }
        catch (FormatException ex)
        {
            log.LogError("Combinaciones del mando no válidas: {Mensaje}", ex.Message);
            return Task.CompletedTask;
        }

        var hilo = new Thread(() => Bucle(detector, ct)) { IsBackground = true, Name = "ModoSofa.Mando" };
        hilo.Start();
        log.LogInformation("Mando: {Overlay} mantenido {Segundos:0.#} s abre el menú; {Atajos} atajos.",
            config.Mando.ComboOverlay, config.Mando.MantenerMs / 1000.0, config.Mando.Atajos.Count);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Un único detector para todas las ranuras, sobre la unión de sus botones. Steam Input crea un
    /// mando virtual que repite los botones del físico: con un detector por ranura, mantener Back
    /// disparaba dos veces a la vez (el menú se abría y se cerraba en el mismo instante) y cada
    /// pulsación movía dos posiciones en el menú. Comprobado con el F710 y Steam Big Picture.
    /// </summary>
    private void Bucle(DetectorCombos detector, CancellationToken ct)
    {
        var conectado = new bool[XInput.MaxMandos];
        var proximaComprobacion = new long[XInput.MaxMandos];

        while (!ct.IsCancellationRequested)
        {
            var ahora = Environment.TickCount64;
            var union = Botones.Ninguno;
            for (var i = 0; i < XInput.MaxMandos; i++)
            {
                // Consultar una ranura vacía es caro en XInput: se mira solo una vez por segundo.
                if (!conectado[i] && ahora < proximaComprobacion[i]) continue;
                var botones = XInput.Leer(i);
                if (botones is null)
                {
                    if (conectado[i]) log.LogInformation("Mando {Indice} desconectado.", i + 1);
                    conectado[i] = false;
                    proximaComprobacion[i] = ahora + 1000;
                    continue;
                }
                if (!conectado[i]) log.LogInformation("Mando {Indice} conectado.", i + 1);
                conectado[i] = true;
                union |= botones.Value;
            }
            Conectados = conectado.Count(c => c);

            foreach (var evento in detector.Procesar(union, ahora))
            {
                try
                {
                    switch (evento)
                    {
                        case AlternarOverlay:
                            log.LogInformation("Mando: {Accion} el menú en la tele.", overlay.Visible ? "cerrando" : "abriendo");
                            overlay.Alternar();
                            break;
                        case Atajo a:
                            registro.Lanzar(a.AccionId, "mando");
                            break;
                        case Pulsado p when overlay.Visible:
                            overlay.Boton(p.Boton);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Error atendiendo al mando.");
                }
            }
            Thread.Sleep(16);
        }
    }
}
