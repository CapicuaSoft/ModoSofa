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

using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CapicuaSoft.ModoSofa.Nucleo;

public enum TipoTele { WebOs, NetCast, Roku }

/// <summary>Una tele encontrada en la red de casa. La MAC sirve para despertarla (Wake-on-LAN).</summary>
public sealed record TeleEnRed(TipoTele Tipo, string Ip, string? Fabricante, string? Modelo, string? Mac = null)
{
    public string Descripcion => string.Join(' ', new[] { Fabricante, Modelo ?? Tipo.ToString() }.Where(p => !string.IsNullOrEmpty(p)));
}

/// <summary>
/// Lo que se averiguó de la tele sin que nadie lo escribiera en la configuración. Vive en
/// <c>%APPDATA%\CapicuaSoft\ModoSofa\tele.json</c>.
/// </summary>
public sealed class TeleRecordada
{
    /// <summary>Nombre que anuncia por HDMI (sin el código de fabricante), p. ej. «QLEDSeries65».</summary>
    public string Pantalla { get; set; } = "";
    public string Ip { get; set; } = "";
    public TipoTele? Tipo { get; set; }
    public string Fabricante { get; set; } = "";
    public string Modelo { get; set; } = "";
    public string Mac { get; set; } = "";
    /// <summary>Entrada en la que se vio la imagen del PC la última vez (HDMI_2…).</summary>
    public string Entrada { get; set; } = "";

    [JsonIgnore]
    public TeleEnRed? EnRed => string.IsNullOrEmpty(Ip) || Tipo is null
        ? null
        : new TeleEnRed(Tipo.Value, Ip, Vacio(Fabricante), Vacio(Modelo), Vacio(Mac));

    private static string? Vacio(string s) => s.Length > 0 ? s : null;
}

/// <summary>
/// Reconoce cuál de las pantallas conectadas es la tele, para no tener que escribir su nombre en
/// la configuración. Solo elige cuando la pista es clara: equivocarse con el monitor del trabajo
/// metería al PC en modo sofá sin motivo.
/// </summary>
public static partial class IdentificacionTele
{
    public const string Auto = "Auto";

    /// <summary>Vacío o «Auto»: lo averigua ModoSofá.</summary>
    public static bool EsAuto(string? valor) =>
        string.IsNullOrWhiteSpace(valor) || valor.Trim().Equals(Auto, StringComparison.OrdinalIgnoreCase);

    /// <summary>Códigos PnP del EDID de cada fabricante de teles (el que acompaña al nombre).</summary>
    private static readonly Dictionary<string, string[]> CodigosPnp = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hisense"] = ["HEC", "HIS"],
        ["LG"] = ["GSM"],
        ["TCL"] = ["TCL"],
        ["Samsung"] = ["SAM", "SEC"],
        ["Sony"] = ["SNY"],
        ["Philips"] = ["PHL"],
        ["Sharp"] = ["SHP"],
        ["Panasonic"] = ["MEI"],
        ["Toshiba"] = ["TSB"],
        ["Vizio"] = ["VIZ"],
        ["Insignia"] = ["BBY"],
    };

    /// <summary>«QLEDSeries65 [HEC]» → («QLEDSeries65», «HEC»), como lo da la API de pantallas.</summary>
    public static (string Nombre, string? Fabricante) Separar(string pantalla)
    {
        var m = SufijoFabricante().Match(pantalla);
        return m.Success ? (pantalla[..m.Index].Trim(), m.Groups[1].Value) : (pantalla.Trim(), null);
    }

    /// <summary>
    /// La pantalla que es la tele, o null si no está claro. Por orden: la que coincide con el
    /// modelo de la tele encontrada en la red («QLED-Series-65» ↔ «QLEDSeries65»); la única de su
    /// fabricante (Hisense = HEC, LG = GSM…); y, sin tele en la red, la única que se llama «… TV».
    /// </summary>
    /// <param name="soloSegura">Sin la última pista (la de «TV»), que no viene de la tele de la red.</param>
    public static string? ElegirPantalla(IEnumerable<string> pantallas, TeleEnRed? tele, bool soloSegura = false)
    {
        var lista = pantallas.Select(Separar).Where(p => p.Nombre.Length > 0 && p.Nombre != "(sin nombre)").ToList();

        if (tele?.Modelo is { } modelo && Normalizar(modelo) is { Length: >= 4 } m)
        {
            var porModelo = lista.Where(p => Normalizar(p.Nombre) is { Length: >= 4 } n && (m.Contains(n) || n.Contains(m))).ToList();
            if (porModelo.Count == 1) return porModelo[0].Nombre;
        }

        var fabricante = tele?.Fabricante ?? (tele?.Tipo is TipoTele.WebOs or TipoTele.NetCast ? "LG" : null);
        if (fabricante is not null && CodigosPnp.TryGetValue(fabricante.Split(' ')[0], out var codigos))
        {
            var porFabricante = lista.Where(p => p.Fabricante is { } f && codigos.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList();
            if (porFabricante.Count == 1) return porFabricante[0].Nombre;
        }

        if (soloSegura) return null;
        var porNombre = lista.Where(p => PalabraTv().IsMatch(p.Nombre)).ToList();
        return porNombre.Count == 1 ? porNombre[0].Nombre : null;
    }

    private static string Normalizar(string texto) =>
        new string(texto.Where(char.IsAsciiLetterOrDigit).ToArray()).ToLowerInvariant();

    [GeneratedRegex(@"\s*\[([A-Z@]{3})\]\s*$")]
    private static partial Regex SufijoFabricante();

    [GeneratedRegex(@"\bTV\b", RegexOptions.IgnoreCase)]
    private static partial Regex PalabraTv();
}
