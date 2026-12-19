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

/// <summary>
/// Qué tele es y dónde está: su pantalla (nombre HDMI), su salida de audio y su IP. Lo que está
/// escrito en la configuración manda; con «Auto» (o vacío) se averigua y se recuerda en
/// <c>tele.json</c>. Así, con una instalación nueva basta con enchufar la tele.
/// </summary>
public sealed class IdentidadTele(Configuracion config, ILogger<IdentidadTele> log)
{
    private readonly Lock _cerrojo = new();
    private readonly SemaphoreSlim _buscando = new(1, 1);
    private readonly TeleRecordada _recordada = Ficheros.CargarJson<TeleRecordada>(Rutas.Tele);

    public event Action? Cambio;

    public bool PantallaAuto => IdentificacionTele.EsAuto(config.Tele.NombrePantalla);
    public bool IpAuto => IdentificacionTele.EsAuto(config.Tele.LgIp);

    /// <summary>La tele que se encontró en la red la última vez (null si nunca o con IP fija).</summary>
    public TeleEnRed? EnRed { get { lock (_cerrojo) return _recordada.EnRed; } }

    /// <summary>IP de la tele: la escrita o la encontrada. Vacía si no se sabe todavía.</summary>
    public string Ip
    {
        get
        {
            if (!IpAuto) return config.Tele.LgIp.Trim();
            lock (_cerrojo) return _recordada.Ip;
        }
    }

    /// <summary>MAC para despertarla: la escrita (Tele.LgMac) o la apuntada al encontrarla.</summary>
    public string Mac
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(config.Tele.LgMac)) return config.Tele.LgMac.Trim();
            lock (_cerrojo) return _recordada.Mac;
        }
    }

    /// <summary>
    /// Entrada a la que cambiar: la escrita, o con «Auto» la aprendida (vacía si aún no se sabe).
    /// Vacía en la configuración: no cambiar.
    /// </summary>
    public string Entrada
    {
        get
        {
            if (!IdentificacionTele.EsAuto(config.Tele.LgEntrada) || config.Tele.LgEntrada.Length == 0)
                return config.Tele.LgEntrada.Trim();
            lock (_cerrojo) return _recordada.Entrada;
        }
    }

    public bool EntradaAuto => config.Tele.LgEntrada.Length > 0 && IdentificacionTele.EsAuto(config.Tele.LgEntrada);

    /// <summary>Apunta en qué entrada está la imagen del PC (solo con la entrada automática).</summary>
    public void RecordarEntrada(string entrada)
    {
        if (!EntradaAuto) return;
        lock (_cerrojo) if (_recordada.Entrada == entrada) return;
        Recordar(r => r.Entrada = entrada);
        log.LogInformation("Entrada de la tele para el PC: {Entrada}.", entrada);
    }

    /// <summary>Tipo encontrado al buscarla (null si no se buscó o la IP es fija).</summary>
    public TipoTele? TipoEncontrado
    {
        get
        {
            if (!IpAuto) return null;
            lock (_cerrojo) return _recordada.Tipo;
        }
    }

    /// <summary>
    /// Nombre de la pantalla de la tele, o null si aún no se sabe. Si es automático y la que se
    /// recordaba no está, mira si alguna de las conectadas es, con seguridad, la tele de la red
    /// (p. ej. al cambiar de tele).
    /// </summary>
    public string? Pantalla(IReadOnlyList<PantallaInfo> conectadas)
    {
        if (!PantallaAuto) return config.Tele.NombrePantalla.Trim();

        string recordada;
        TeleEnRed? enRed;
        lock (_cerrojo) { recordada = _recordada.Pantalla; enRed = _recordada.EnRed; }

        var nombres = conectadas.Select(p => p.Nombre).ToList();
        var estaConectada = recordada.Length > 0 && nombres.Any(n => n.Contains(recordada, StringComparison.OrdinalIgnoreCase));
        if (estaConectada) return recordada;

        var elegida = IdentificacionTele.ElegirPantalla(nombres, enRed, soloSegura: recordada.Length > 0);
        if (elegida is null || elegida == recordada) return recordada.Length > 0 ? recordada : null;

        Recordar(r => r.Pantalla = elegida);
        log.LogInformation("Tele reconocida: pantalla «{Pantalla}»{Pista}.", elegida, enRed is null ? "" : $" ({enRed.Descripcion})");
        return elegida;
    }

    /// <summary>La pantalla conocida sin consultar las conectadas (para mostrarla).</summary>
    public string? PantallaConocida
    {
        get
        {
            if (!PantallaAuto) return config.Tele.NombrePantalla.Trim();
            lock (_cerrojo) return _recordada.Pantalla.Length > 0 ? _recordada.Pantalla : null;
        }
    }

    /// <summary>
    /// Fragmento de la salida de audio de la tele, o null para no tocar el audio. Con «Auto», el
    /// nombre de su pantalla: Windows llama igual a su salida HDMI («QLEDSeries65 (NVIDIA…)»).
    /// </summary>
    public string? Audio(string? pantalla)
    {
        var valor = config.Audio.DispositivoSofa;
        if (string.IsNullOrWhiteSpace(valor)) return null;
        return IdentificacionTele.EsAuto(valor) ? pantalla : valor.Trim();
    }

    /// <summary>La IP; si es automática y no se conoce, la busca. Lanza si no la encuentra.</summary>
    public async Task<string> IpAsync(CancellationToken ct = default)
    {
        if (Ip is { Length: > 0 } ip) return ip;
        await BuscarAsync(ct);
        return Ip is { Length: > 0 } encontrada
            ? encontrada
            : throw new InvalidOperationException("No encuentro la tele en la red: ¿está enchufada y conectada al router? (o escribe Tele.LgIp)");
    }

    /// <summary>
    /// Busca la tele en la red (primero en la IP de la última vez) y la recuerda. Con IP fija no
    /// hace nada. Devuelve la encontrada o null.
    /// </summary>
    public async Task<TeleEnRed?> BuscarAsync(CancellationToken ct = default)
    {
        if (!IpAuto) return null;
        await _buscando.WaitAsync(ct);
        try
        {
            var anterior = EnRed;
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            var tele = await BuscadorTeles.BuscarAsync(anterior?.Ip, ct);
            if (tele is null)
            {
                log.LogInformation("No se encontró ninguna tele en la red ({Ms} ms).", reloj.ElapsedMilliseconds);
                return null;
            }

            var otraTele = anterior is not null && (anterior.Modelo != tele.Modelo || anterior.Tipo != tele.Tipo);
            if (!otraTele && tele.Mac is null && anterior?.Mac is not null) tele = tele with { Mac = anterior.Mac };
            if (tele != anterior)
            {
                Recordar(r =>
                {
                    r.Ip = tele.Ip;
                    r.Tipo = tele.Tipo;
                    r.Fabricante = tele.Fabricante ?? "";
                    r.Modelo = tele.Modelo ?? "";
                    if (tele.Mac is not null) r.Mac = tele.Mac;
                    if (otraTele) r.Pantalla = ""; // es otra tele: su pantalla se volverá a reconocer
                });
                log.LogInformation("Tele encontrada en la red: {Tele} en {Ip} ({Ms} ms).", tele.Descripcion, tele.Ip, reloj.ElapsedMilliseconds);
            }
            return tele;
        }
        finally
        {
            _buscando.Release();
        }
    }

    /// <summary>
    /// Desde el móvil: usar esta pantalla como la tele (se escribe en la configuración), o volver
    /// a reconocerla sola (null).
    /// </summary>
    public void ElegirPantalla(string? nombre)
    {
        config.Tele.NombrePantalla = nombre is null ? IdentificacionTele.Auto : IdentificacionTele.Separar(nombre).Nombre;
        config.Guardar(Rutas.Config);
        if (nombre is null) Recordar(r => r.Pantalla = "");
        log.LogInformation("Pantalla de la tele: {Pantalla}.", nombre is null ? "automática" : config.Tele.NombrePantalla);
        Cambio?.Invoke();
    }

    private void Recordar(Action<TeleRecordada> cambio)
    {
        lock (_cerrojo)
        {
            cambio(_recordada);
            Ficheros.GuardarJson(Rutas.Tele, _recordada);
        }
        Cambio?.Invoke();
    }
}

/// <summary>Al arrancar, si la IP es automática, busca la tele en la red (o comprueba la de siempre).</summary>
public sealed class BusquedaTeleInicial(Configuracion config, IdentidadTele identidad, ILogger<BusquedaTeleInicial> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.Tele.ControlarLg || !identidad.IpAuto) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            await identidad.BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            log.LogWarning(ex, "No se pudo buscar la tele en la red.");
        }
    }
}
