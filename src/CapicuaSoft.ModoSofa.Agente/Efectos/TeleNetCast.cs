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

using System.Net;
using System.Text;
using CapicuaSoft.ModoSofa.Agente.Servicios;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Efectos;

/// <summary>
/// Teles LG NetCast (UDAP por HTTP, puerto 8080). Probado con la 50LB5830 (NetCast 4.0).
/// Apagada no escucha la red: no se puede encender. Para hablar con ella hay que saludarla con el
/// código de vinculación; se saluda antes de cada orden porque la sesión caduca.
/// </summary>
public sealed class TeleNetCast(IdentidadTele identidad, AlmacenSecretos secretos, ILogger<TeleNetCast> log)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private string Base => $"http://{identidad.Ip}:8080/udap/api/";

    public bool Vinculada => !string.IsNullOrEmpty(secretos.Valor.LgCodigoNetCast);

    /// <summary>Modelo si la tele responde como NetCast; null si no (apagada, webOS u otra cosa).</summary>
    public async Task<string?> ModeloAsync(CancellationToken ct = default)
    {
        try
        {
            using var r = await Enviar(HttpMethod.Get, "data?target=netrcu.model", null, ct);
            return r.IsSuccessStatusCode ? NetCastProtocolo.Modelo(await r.Content.ReadAsStringAsync(ct)) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>La tele muestra en pantalla el código de vinculación.</summary>
    public async Task MostrarCodigoAsync(CancellationToken ct = default)
    {
        using var r = await Enviar(HttpMethod.Post, "pairing", NetCastProtocolo.PedirCodigo(), ct);
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"La tele no mostró el código (HTTP {(int)r.StatusCode}).");
        log.LogInformation("Tele: mostrando el código de vinculación en pantalla.");
    }

    /// <summary>Comprueba el código con la tele y, si lo acepta, lo guarda.</summary>
    public async Task VincularAsync(string codigo, CancellationToken ct = default)
    {
        using var r = await Enviar(HttpMethod.Post, "pairing", NetCastProtocolo.Saludo(codigo), ct);
        if (r.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("La tele no acepta ese código.");
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"La tele respondió HTTP {(int)r.StatusCode}.");
        secretos.Modificar(s => s.LgCodigoNetCast = new string(codigo.Where(char.IsAsciiDigit).ToArray()));
        log.LogInformation("Tele vinculada.");
    }

    public Task ApagarAsync(CancellationToken ct = default) => PulsarAsync(NetCastProtocolo.Tecla.Encendido, ct);

    public async Task PulsarAsync(NetCastProtocolo.Tecla tecla, CancellationToken ct = default)
    {
        if (!Vinculada) throw new InvalidOperationException("La tele no está vinculada: en el móvil, Ajustes → Tele → Vincular.");
        using (var saludo = await Enviar(HttpMethod.Post, "pairing", NetCastProtocolo.Saludo(secretos.Valor.LgCodigoNetCast), ct))
        {
            if (saludo.StatusCode == HttpStatusCode.Unauthorized)
                throw new InvalidOperationException("La tele ya no reconoce el código: vuelve a vincularla.");
        }
        using var r = await Enviar(HttpMethod.Post, "command", NetCastProtocolo.Pulsar(tecla), ct);
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"La tele rechazó la orden (HTTP {(int)r.StatusCode}).");
        log.LogInformation("Tele: {Tecla}.", tecla);
    }

    private async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string ruta, string? xml, CancellationToken ct)
    {
        var peticion = new HttpRequestMessage(metodo, Base + ruta);
        peticion.Headers.UserAgent.ParseAdd(NetCastProtocolo.AgenteDeUsuario);
        if (xml is not null) peticion.Content = new StringContent(xml, Encoding.UTF8, "text/xml");
        try
        {
            return await Http.SendAsync(peticion, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // Las NetCast apagadas no escuchan la red.
            throw new TeleNoResponde($"La tele no responde en {identidad.Ip}: ¿está encendida?", ex);
        }
    }
}
