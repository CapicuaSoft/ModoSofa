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

using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Efectos;

public enum TipoTele { WebOs, NetCast, Roku }

/// <summary>
/// La tele por red, sea del tipo que sea: LG webOS (encender, entrada, apagar), LG NetCast (solo
/// apagar) o Roku (encender, entrada, apagar). Con <c>Tele.LgTipo = "Auto"</c> se averigua
/// preguntándole a la tele. Las opciones conservan el prefijo «Lg» de cuando solo había LG.
/// </summary>
public sealed class ControlTele(Configuracion config, TeleWebOs webOs, TeleNetCast netCast, TeleRoku roku, ILogger<ControlTele> log)
{
    private TipoTele? _detectado;

    public bool Configurada => config.Tele.ControlarLg && !string.IsNullOrWhiteSpace(config.Tele.LgIp);

    public TeleNetCast NetCast => netCast;
    public TeleRoku Roku => roku;

    /// <summary>El tipo fijado en la configuración, o null si es «Auto».</summary>
    public static TipoTele? TipoConfigurado(TeleConfig tele) =>
        Enum.TryParse<TipoTele>(tele.LgTipo, ignoreCase: true, out var tipo) ? tipo : null;

    public async Task<TipoTele> TipoAsync(CancellationToken ct = default)
    {
        if (TipoConfigurado(config.Tele) is { } fijo) return fijo;
        if (_detectado is { } sabido) return sabido;

        if (await roku.InformacionAsync(ct) is { } info)
        {
            log.LogInformation("Tele Roku detectada: {Modelo}.", RokuProtocolo.Modelo(info));
            return (_detectado = TipoTele.Roku).Value;
        }
        if (await netCast.ModeloAsync(ct) is { } modelo)
        {
            log.LogInformation("Tele LG NetCast detectada: {Modelo}.", modelo);
            return (_detectado = TipoTele.NetCast).Value;
        }
        return TipoTele.WebOs; // no se recuerda: quizá estaba apagada
    }

    public async Task EncenderAsync(CancellationToken ct = default)
    {
        switch (await TipoAsync(ct))
        {
            case TipoTele.NetCast:
                throw new InvalidOperationException("Esta tele (NetCast) no se puede encender por red: enciéndela con su mando.");
            case TipoTele.Roku: await roku.EncenderAsync(ct); break;
            default: await webOs.EncenderAsync(ct); break;
        }
    }

    public async Task ApagarAsync(CancellationToken ct = default)
    {
        switch (await TipoAsync(ct))
        {
            case TipoTele.NetCast: await netCast.ApagarAsync(ct); break;
            case TipoTele.Roku: await roku.ApagarAsync(ct); break;
            default: await webOs.ApagarAsync(ct); break;
        }
    }

    /// <summary>Al entrar en modo sofá: encender y cambiar de entrada (en NetCast, nada).</summary>
    public async Task PrepararAsync(CancellationToken ct = default)
    {
        switch (await TipoAsync(ct))
        {
            case TipoTele.NetCast: return;
            case TipoTele.Roku: await roku.PrepararAsync(ct); break;
            default: await webOs.PrepararAsync(ct); break;
        }
    }
}
