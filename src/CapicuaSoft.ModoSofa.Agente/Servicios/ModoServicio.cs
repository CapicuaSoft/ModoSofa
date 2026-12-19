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

using System.Diagnostics;
using CapicuaSoft.ModoSofa.Agente.Efectos;
using CapicuaSoft.ModoSofa.Agente.Infraestructura;
using CapicuaSoft.ModoSofa.Agente.Win32;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Servicios;

/// <summary>
/// Entrar y salir del modo sofá. Cada paso es independiente: si uno falla se registra y se sigue,
/// y todo lo que se cambia se apunta en el estado persistente antes de cambiarlo, para poder
/// deshacerlo aunque el agente se caiga a mitad.
/// </summary>
public sealed class ModoServicio(
    Configuracion config,
    AlmacenEstado almacen,
    Pantallas pantallas,
    Audio audio,
    Ventanas ventanas,
    Energia energia,
    Lanzadores lanzadores,
    Procesos procesos,
    ControlTele tele,
    IdentidadTele identidad,
    ILogger<ModoServicio> log)
{
    /// <summary>
    /// Procesos cuyas ventanas no se minimizan nunca (los lanzadores del modo sofá). Playnite en
    /// escritorio tampoco: va a cambiar a pantalla completa, y si quedara apuntado como programa
    /// de trabajo el guardián de foco lo apartaría.
    /// </summary>
    private static readonly HashSet<string> NoMinimizar = new(
        ["steam", "steamwebhelper", "ES-DE", "retroarch", .. Lanzadores.ProcesosPlaynite],
        StringComparer.OrdinalIgnoreCase);

    public Modo Modo => almacen.Valor.Modo;
    public DateTimeOffset? Desde => almacen.Valor.Desde;

    /// <summary>El guardián se puede pausar desde el overlay o el móvil sin tocar la configuración.</summary>
    public bool GuardianActivo { get; set; } = true;

    public IReadOnlyCollection<int> ProcesosTrabajo => almacen.Valor.ProcesosTrabajo;

    public event Action? Cambio;

    /// <summary>
    /// Paso en curso al entrar en modo sofá, para la pantalla de espera; <c>null</c> al terminar.
    /// </summary>
    public event Action<string?>? Progreso;

    public async Task EntrarAsync(CancellationToken ct = default)
    {
        var e = almacen.Valor;
        if (e.Modo == Modo.Sofa)
        {
            log.LogInformation("Ya está en modo sofá.");
            return;
        }

        log.LogInformation("Entrando en modo sofá…");
        var reloj = Stopwatch.StartNew();
        e.Limpiar();
        e.Modo = Modo.Sofa;
        e.Desde = DateTimeOffset.Now;
        GuardianActivo = true;
        almacen.Guardar();
        Cambio?.Invoke();
        Progreso?.Invoke("Preparando el salón…");
        try
        {
            await PasosEntrarAsync(e, ct);
        }
        finally
        {
            Progreso?.Invoke(null);
        }

        log.LogInformation("Modo sofá activo ({Segundos:0.0} s).", reloj.Elapsed.TotalSeconds);
        Cambio?.Invoke();
    }

    private async Task PasosEntrarAsync(EstadoPersistente e, CancellationToken ct)
    {
        if (tele.Configurada)
        {
            Progreso?.Invoke("Encendiendo la tele…");
            await PasoAsync("Tele", () => tele.PrepararAsync(ct));
        }

        var fragmentoTele = identidad.Pantalla(pantallas.Conectadas()) ?? "";
        Progreso?.Invoke("Cambiando la imagen a la tele…");
        await PasoAsync("Pantallas", async () =>
        {
            if (!pantallas.EstaConectada(fragmentoTele))
            {
                log.LogWarning("La tele («{Fragmento}») no está conectada; no se cambian las pantallas.", fragmentoTele);
                return;
            }
            e.PantallasAnteriores = pantallas.Guardar();
            almacen.Guardar();

            // Lo normal es enchufar el cable y después encender la tele y buscar su entrada HDMI.
            // Hasta que la tele muestra la entrada del PC, Windows la ve conectada pero no puede
            // activarla (ERROR_BAD_CONFIGURATION, 1610): se reintenta durante un rato.
            var limite = DateTime.UtcNow.AddSeconds(config.Tele.EsperaImagenS);
            var avisado = false;
            while (!pantallas.SoloPantalla(fragmentoTele, avisar: false))
            {
                if (DateTime.UtcNow > limite || !pantallas.EstaConectada(fragmentoTele))
                {
                    pantallas.SoloPantalla(fragmentoTele); // último intento, ya con sus avisos en el log
                    log.LogWarning("La tele no aceptó la imagen del PC en {Segundos} s: ¿está encendida y en la entrada HDMI del PC?", config.Tele.EsperaImagenS);
                    return;
                }
                if (!avisado)
                {
                    log.LogInformation("Esperando a que la tele muestre la entrada HDMI del PC…");
                    Progreso?.Invoke("Esperando a que la tele muestre la entrada HDMI del PC…");
                    avisado = true;
                }
                await Task.Delay(3000, ct);
            }
            await Task.Delay(1500, ct); // que Windows termine de recolocar el escritorio
            await tele.AprenderEntradaAsync(ct); // la imagen del PC ya está en la tele
        });

        if (identidad.Audio(fragmentoTele) is { Length: > 0 } fragmentoAudio)
        {
            Progreso?.Invoke("Pasando el sonido a la tele…");
            await PasoAsync("Audio", async () =>
            {
                e.AudioAnterior = audio.SalidaActual();
                e.VolumenAnterior = audio.Volumen();
                almacen.Guardar();
                // Windows crea la salida de audio HDMI de la tele unos segundos después de la imagen
                // (comprobado con la LG: no existía 2 s después de detectar la pantalla). Sin la
                // tele conectada no va a aparecer: se intenta una vez sin esperar.
                var fragmento = fragmentoAudio;
                if (pantallas.EstaConectada(fragmentoTele))
                    for (var i = 0; i < 20 && !audio.Existe(fragmento); i++) await Task.Delay(1000, ct);
                if (audio.CambiarA(fragmento) && config.Audio.VolumenInicialSofa >= 0)
                    audio.FijarVolumen(config.Audio.VolumenInicialSofa / 100f);
            });
        }

        if (config.Ventanas.CerrarProcesos.Count > 0)
        {
            Progreso?.Invoke("Cerrando programas de trabajo…");
            await PasoAsync("Cerrar programas", async () =>
            {
                e.ProcesosCerrados = await procesos.CerrarListaAsync();
                almacen.Guardar();
            });
        }

        if (config.Ventanas.Minimizar)
        {
            Progreso?.Invoke("Apartando las ventanas de trabajo…");
            await PasoAsync("Minimizar ventanas", () =>
            {
                var excluidos = new HashSet<string>(config.Ventanas.NoMinimizar, StringComparer.OrdinalIgnoreCase);
                var lista = ventanas.DeUsuario()
                    .Where(v => !NoMinimizar.Contains(v.Proceso) && !excluidos.Contains(v.Proceso) && !lanzadores.EsEmulador(v.Proceso))
                    .ToList();
                foreach (var v in lista)
                    e.Ventanas.Add(new VentanaGuardada(v.Hwnd, v.ProcesoId, v.Proceso, v.Titulo, Ventanas.GuardarPosicion(v.Hwnd)));
                e.ProcesosTrabajo = lista.Select(v => v.ProcesoId).Distinct().ToList();
                almacen.Guardar();
                foreach (var v in lista) ventanas.Minimizar(v.Hwnd);
                log.LogInformation("{Cantidad} ventanas minimizadas.", lista.Count);
                return Task.CompletedTask;
            });
        }

        await PasoAsync("Energía", () =>
        {
            if (!string.IsNullOrWhiteSpace(config.Energia.PlanSofa))
            {
                e.PlanEnergiaAnterior = energia.PlanActivo();
                almacen.Guardar();
                energia.ActivarPlan(config.Energia.PlanSofa);
            }
            if (config.Energia.EvitarSuspension) energia.EvitarSuspension();
            return Task.CompletedTask;
        });

        switch (config.Lanzadores.AlEntrar())
        {
            case Lanzador.EsDe:
                Progreso?.Invoke("Abriendo EmulationStation…");
                await PasoAsync("Lanzador", () => lanzadores.AbrirEsDeAsync(ct));
                break;
            case Lanzador.Playnite:
                // Steam se arranca minimizado justo después de lanzar Playnite y sin esperarlo:
                // así un juego de Steam lanzado desde Playnite no espera los ~15 s de Steam.
                Progreso?.Invoke("Abriendo Playnite… (recién encendido el PC tarda un par de minutos)");
                await PasoAsync("Lanzador", () =>
                {
                    // Apuntar antes de cambiar: si estaba en escritorio, al salir se devuelve ahí.
                    e.PlayniteEnEscritorio = Lanzadores.PlayniteEnEscritorio();
                    almacen.Guardar();
                    return lanzadores.AbrirPlayniteAsync(config.Lanzadores.SteamEnSegundoPlano, ct);
                });
                break;
            default:
                Progreso?.Invoke("Abriendo Steam Big Picture… (puede tardar un poco)");
                await PasoAsync("Lanzador", () => lanzadores.BigPictureAsync(ct));
                break;
        }
    }

    public async Task SalirAsync(CancellationToken ct = default)
    {
        var e = almacen.Valor;
        if (e.Modo == Modo.Trabajo)
        {
            log.LogInformation("Ya está en modo trabajo.");
            return;
        }

        log.LogInformation("Volviendo al modo trabajo…");
        var reloj = Stopwatch.StartNew();
        // El guardián no debe apartar ventanas mientras se restauran.
        GuardianActivo = false;
        energia.PermitirSuspension();

        if (config.Lanzadores.CerrarPlayniteAlSalir)
            await PasoAsync("Cerrar Playnite", () => lanzadores.CerrarPlayniteAsync(volverAEscritorio: e.PlayniteEnEscritorio));

        if (config.Lanzadores.CerrarSteamAlSalir)
        {
            await PasoAsync("Cerrar ES-DE", () => CerrarEsDeAsync());
            await PasoAsync("Cerrar Steam", () => lanzadores.CerrarSteamAsync());
        }

        if (e.PlanEnergiaAnterior is { } plan)
            await PasoAsync("Energía", () => { energia.ActivarPlan(plan); return Task.CompletedTask; });

        // Siempre, aunque no se guardara nada: si la entrada falló antes de guardar (la tele no
        // aceptaba la imagen), Restaurar(null) extiende a todas las pantallas y no deja un monitor
        // apagado (pasó en las pruebas).
        await PasoAsync("Pantallas", async () =>
        {
            pantallas.Restaurar(e.PantallasAnteriores);
            await Task.Delay(2000, ct); // las ventanas se recolocan contra la topología restaurada
        });

        if (e.AudioAnterior is { } salida)
        {
            await PasoAsync("Audio", () =>
            {
                audio.CambiarPorId(salida);
                if (e.VolumenAnterior is { } v) audio.FijarVolumen(v);
                log.LogInformation("Audio restaurado: {Nombre}.", audio.NombreActual());
                return Task.CompletedTask;
            });
        }

        if (e.Ventanas.Count > 0)
        {
            await PasoAsync("Restaurar ventanas", () =>
            {
                var restauradas = e.Ventanas.Count(v => ventanas.Restaurar(v.Hwnd, v.ProcesoId, v.Posicion));
                log.LogInformation("{Restauradas} de {Total} ventanas restauradas.", restauradas, e.Ventanas.Count);
                return Task.CompletedTask;
            });
        }

        if (config.Ventanas.RelanzarAlSalir && e.ProcesosCerrados.Count > 0)
            await PasoAsync("Relanzar programas", () => { procesos.Relanzar(e.ProcesosCerrados); return Task.CompletedTask; });

        if (tele.Configurada && config.Tele.ApagarAlSalir)
            await PasoAsync("Apagar tele", () => tele.ApagarAsync(ct));

        e.Limpiar();
        almacen.Guardar();
        log.LogInformation("Modo trabajo ({Segundos:0.0} s).", reloj.Elapsed.TotalSeconds);
        Cambio?.Invoke();
    }

    /// <summary>
    /// Si el agente arranca en modo sofá (cuelgue, reinicio), sigue en él si la tele está
    /// conectada y, si no, deshace lo que quedó apuntado.
    /// </summary>
    public async Task RecuperarAlArrancarAsync()
    {
        if (almacen.Valor.Modo != Modo.Sofa) return;
        if (identidad.Pantalla(pantallas.Conectadas()) is { } nombreTele && pantallas.EstaConectada(nombreTele))
        {
            log.LogInformation("Arranque en modo sofá con la tele conectada: se continúa.");
            if (config.Energia.EvitarSuspension) energia.EvitarSuspension();
            return;
        }
        log.LogWarning("Arranque en modo sofá sin la tele: se vuelve al modo trabajo.");
        await SalirAsync();
    }

    private async Task CerrarEsDeAsync()
    {
        foreach (var p in Process.GetProcessesByName("ES-DE"))
        {
            p.CloseMainWindow();
            if (!p.WaitForExit(5000))
                try { p.Kill(); } catch { /* ya cerrado */ }
        }
        await Task.CompletedTask;
    }

    private async Task PasoAsync(string nombre, Func<Task> paso)
    {
        try
        {
            await paso();
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Paso «{Paso}» fallido: {Mensaje}", nombre, ex.Message);
        }
    }
}
