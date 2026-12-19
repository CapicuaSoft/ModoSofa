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
/// La tele no contesta en la red: apagada del todo, desenchufada o sin red. Al apagarla no es un
/// error (ya lo está); al encenderla o mandarle otra orden, sí.
/// </summary>
public sealed class TeleNoResponde(string mensaje, Exception? causa = null) : InvalidOperationException(mensaje, causa);

/// <summary>
/// La tele por red, sea del tipo que sea: LG webOS (encender, entrada, apagar), LG NetCast (solo
/// apagar) o Roku (encender, entrada, apagar). Con <c>Tele.LgTipo = "Auto"</c> vale el tipo que se
/// encontró al buscarla en la red y, si la IP es fija, se le pregunta. Con la IP automática, si la
/// tele no responde se vuelve a buscar (el router pudo cambiarle la IP) y se repite la orden.
/// Las opciones conservan el prefijo «Lg» de cuando solo había LG.
/// </summary>
public sealed class ControlTele(Configuracion config, IdentidadTele identidad, TeleWebOs webOs, TeleNetCast netCast, TeleRoku roku, ILogger<ControlTele> log)
{
    private TipoTele? _preguntado;

    /// <summary>Se controla la tele por red (con la IP escrita o por encontrar).</summary>
    public bool Configurada => config.Tele.ControlarLg && (identidad.IpAuto || identidad.Ip.Length > 0);

    public TeleNetCast NetCast => netCast;
    public TeleRoku Roku => roku;

    /// <summary>El tipo fijado en la configuración, o null si es «Auto».</summary>
    public static TipoTele? TipoConfigurado(TeleConfig tele) =>
        Enum.TryParse<TipoTele>(tele.LgTipo, ignoreCase: true, out var tipo) ? tipo : null;

    public async Task<TipoTele> TipoAsync(CancellationToken ct = default)
    {
        if (TipoConfigurado(config.Tele) is { } fijo) return fijo;
        await identidad.IpAsync(ct);
        if (identidad.TipoEncontrado is { } encontrado) return encontrado;
        if (_preguntado is { } sabido) return sabido;

        // IP fija con tipo automático: se le pregunta a la tele.
        if (await BuscadorTeles.ProbarAsync(identidad.Ip, ct) is { } tele)
        {
            log.LogInformation("Tele detectada: {Tele}.", tele.Descripcion);
            return (_preguntado = tele.Tipo).Value;
        }
        return TipoTele.WebOs; // no se recuerda: quizá estaba apagada
    }

    public Task EncenderAsync(CancellationToken ct = default) => ConReintentoAsync(async () =>
    {
        switch (await TipoAsync(ct))
        {
            case TipoTele.NetCast:
                throw new NotSupportedException("Esta tele (NetCast) no se puede encender por red: enciéndela con su mando.");
            case TipoTele.Roku: await roku.EncenderAsync(ct); break;
            default: await webOs.EncenderAsync(ct); break;
        }
    }, ct);

    /// <summary>Apaga la tele. Si no contesta en la red, es que ya está apagada: no es un error.</summary>
    public async Task ApagarAsync(CancellationToken ct = default)
    {
        try
        {
            await ConReintentoAsync(async () =>
            {
                switch (await TipoAsync(ct))
                {
                    case TipoTele.NetCast: await netCast.ApagarAsync(ct); break;
                    case TipoTele.Roku: await roku.ApagarAsync(ct); break;
                    default: await webOs.ApagarAsync(ct); break;
                }
            }, ct);
        }
        catch (TeleNoResponde)
        {
            log.LogInformation("Tele: no contesta en la red; ya estaba apagada.");
        }
    }

    /// <summary>Al entrar en modo sofá: encender y cambiar de entrada (en NetCast, nada).</summary>
    public Task PrepararAsync(CancellationToken ct = default) => ConReintentoAsync(async () =>
    {
        switch (await TipoAsync(ct))
        {
            case TipoTele.NetCast: return;
            case TipoTele.Roku: await roku.PrepararAsync(ct); break;
            default: await webOs.PrepararAsync(ct); break;
        }
    }, ct);

    /// <summary>Con la imagen del PC en la tele: apunta su entrada (Roku). Nunca lanza.</summary>
    public async Task AprenderEntradaAsync(CancellationToken ct = default)
    {
        try
        {
            if (Configurada && await TipoAsync(ct) == TipoTele.Roku) await roku.AprenderEntradaAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogDebug(ex, "No se pudo leer la entrada de la tele.");
        }
    }

    private async Task ConReintentoAsync(Func<Task> orden, CancellationToken ct)
    {
        try
        {
            await orden();
        }
        catch (InvalidOperationException) when (identidad.IpAuto && !ct.IsCancellationRequested)
        {
            var antes = identidad.Ip;
            var tele = await identidad.BuscarAsync(ct);
            if (tele is null || tele.Ip == antes) throw;
            log.LogInformation("La tele cambió de IP ({Antes} → {Ahora}); se repite la orden.", antes, tele.Ip);
            await orden();
        }
    }
}
