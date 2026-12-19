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

using CapicuaSoft.ModoSofa.Agente.Servicios;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Efectos;

/// <summary>
/// Teles Roku (probado con la Hisense 65" QLED-Series-65) por ECP: HTTP en el puerto 8060, sin
/// vinculación. Con «Inicio rápido de TV» la tele apagada sigue atendiendo la red, así que se
/// puede encender, cambiar de entrada y apagar.
/// </summary>
public sealed class TeleRoku(Configuracion config, IdentidadTele identidad, ILogger<TeleRoku> log)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private string Base => $"http://{identidad.Ip}:{RokuProtocolo.Puerto}/";

    /// <summary>Respuesta de /query/device-info, o null si no contesta una Roku.</summary>
    public async Task<string?> InformacionAsync(CancellationToken ct = default)
    {
        try
        {
            var xml = await Http.GetStringAsync(Base + "query/device-info", ct);
            return RokuProtocolo.Modelo(xml) is null ? null : xml;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    public async Task EncenderAsync(CancellationToken ct = default)
    {
        // Tras un rato apagada, la Roku apaga también la red (comprobado con la Hisense) y solo
        // la despierta el Wake-on-LAN, que además la enciende. No estorba si ya atiende la red.
        if (identidad.Mac.Length > 0)
            await WakeOnLan.EnviarAsync(identidad.Mac);
        await ReintentarAsync(() => PulsarAsync("PowerOn", ct), ct);
    }

    public Task ApagarAsync(CancellationToken ct = default) => PulsarAsync("PowerOff", ct);

    public Task CambiarEntradaAsync(string entrada, CancellationToken ct = default) =>
        PulsarAsync(RokuProtocolo.TeclaEntrada(entrada), ct);

    /// <summary>Al entrar en modo sofá: encender (si se pide) y cambiar a la entrada del PC.</summary>
    public async Task PrepararAsync(CancellationToken ct = default)
    {
        if (config.Tele.EncenderAlEntrar) await EncenderAsync(ct);
        var entrada = identidad.Entrada;
        if (entrada.Length == 0 && identidad.EntradaAuto)
        {
            // Primera vez: la entrada a la que el usuario llamó «Computadora», «PC»…
            entrada = await LeerAsync("query/apps", ct) is { } apps ? RokuProtocolo.EntradaDelPc(apps) ?? "" : "";
            if (entrada.Length == 0)
            {
                log.LogInformation("Tele: aún no sé en qué entrada está el PC; pon la entrada a mano esta vez y la apunto.");
                return;
            }
        }
        if (entrada.Length == 0) return;
        await ReintentarAsync(() => CambiarEntradaAsync(entrada, ct), ct);
        log.LogInformation("Tele en {Entrada}.", entrada);
    }

    /// <summary>Con la imagen del PC ya en la tele: apunta en qué entrada está (para la próxima vez).</summary>
    public async Task AprenderEntradaAsync(CancellationToken ct = default)
    {
        if (!identidad.EntradaAuto) return;
        if (await LeerAsync("query/active-app", ct) is { } app && RokuProtocolo.EntradaActiva(app) is { } entrada)
            identidad.RecordarEntrada(entrada);
    }

    private async Task<string?> LeerAsync(string ruta, CancellationToken ct)
    {
        try { return await Http.GetStringAsync(Base + ruta, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    public async Task PulsarAsync(string tecla, CancellationToken ct = default)
    {
        HttpResponseMessage r;
        try
        {
            r = await Http.PostAsync(Base + "keypress/" + Uri.EscapeDataString(tecla), null, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"La tele Roku no responde en {identidad.Ip}: ¿está enchufada, con «Inicio rápido de TV» activado?", ex);
        }
        using (r)
        {
            if (r.StatusCode == System.Net.HttpStatusCode.Forbidden)
                throw new InvalidOperationException(
                    "La tele Roku rechaza las órdenes: en la tele, Configuración → Sistema → Configuración avanzada del sistema → Control por aplicaciones móviles → Acceso a la red: Predeterminado.");
            if (!r.IsSuccessStatusCode)
                throw new InvalidOperationException($"La tele rechazó {tecla} (HTTP {(int)r.StatusCode}).");
        }
        log.LogInformation("Tele: {Tecla}.", tecla);
    }

    /// <summary>Recién encendida, la tele tarda unos segundos en atender la red.</summary>
    private static async Task ReintentarAsync(Func<Task> orden, CancellationToken ct)
    {
        for (var intento = 0; ; intento++)
        {
            try
            {
                await orden();
                return;
            }
            catch (InvalidOperationException) when (intento < 9)
            {
                await Task.Delay(2000, ct);
            }
        }
    }
}
