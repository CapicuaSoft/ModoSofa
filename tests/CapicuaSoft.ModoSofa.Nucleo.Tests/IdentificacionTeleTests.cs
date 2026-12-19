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

namespace CapicuaSoft.ModoSofa.Nucleo.Tests;

public class IdentificacionTeleTests
{
    // Lo que da la API de pantallas en el equipo real: el monitor sin nombre y la Hisense.
    private static readonly string[] PantallasReales = ["(sin nombre) [AGO]", "QLEDSeries65 [HEC]"];
    private static readonly TeleEnRed Hisense = new(TipoTele.Roku, "192.168.100.76", "Hisense", "QLED-Series-65");

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData(" auto ", true)]
    [InlineData("QLEDSeries65", false)]
    public void Reconoce_auto(string? valor, bool esAuto)
    {
        Assert.Equal(esAuto, IdentificacionTele.EsAuto(valor));
    }

    [Fact]
    public void Separa_nombre_y_fabricante()
    {
        Assert.Equal(("QLEDSeries65", "HEC"), IdentificacionTele.Separar("QLEDSeries65 [HEC]"));
        Assert.Equal(("LG TV", (string?)null), IdentificacionTele.Separar("LG TV"));
    }

    [Fact]
    public void Elige_la_Hisense_por_su_modelo_de_red()
    {
        Assert.Equal("QLEDSeries65", IdentificacionTele.ElegirPantalla(PantallasReales, Hisense));
    }

    [Fact]
    public void Elige_por_fabricante_si_el_modelo_no_se_parece()
    {
        var tele = Hisense with { Modelo = "65U6N" };
        Assert.Equal("QLEDSeries65", IdentificacionTele.ElegirPantalla(PantallasReales, tele));
    }

    [Fact]
    public void Una_LG_webOS_se_reconoce_por_GSM()
    {
        var lg = new TeleEnRed(TipoTele.WebOs, "192.168.1.50", null, null);
        Assert.Equal("LG TV SSCR2", IdentificacionTele.ElegirPantalla(["DELL U2720Q [DEL]", "LG TV SSCR2 [GSM]"], lg));
    }

    [Fact]
    public void Con_monitor_y_tele_LG_decide_el_nombre_TV()
    {
        var lg = new TeleEnRed(TipoTele.WebOs, "192.168.1.50", null, null);
        string[] pantallas = ["LG ULTRAGEAR [GSM]", "LG TV SSCR2 [GSM]"];
        Assert.Equal("LG TV SSCR2", IdentificacionTele.ElegirPantalla(pantallas, lg));
        Assert.Null(IdentificacionTele.ElegirPantalla(pantallas, lg, soloSegura: true));
    }

    [Fact]
    public void Sin_tele_en_la_red_solo_elige_si_se_llama_TV()
    {
        Assert.Equal("LG TV", IdentificacionTele.ElegirPantalla(["(sin nombre) [AGO]", "LG TV [GSM]"], null));
        Assert.Null(IdentificacionTele.ElegirPantalla(PantallasReales, null));
    }

    [Fact]
    public void Con_dudas_no_elige_ninguna()
    {
        Assert.Null(IdentificacionTele.ElegirPantalla(["SAMSUNG TV [SAM]", "LG TV [GSM]"], null));
        Assert.Null(IdentificacionTele.ElegirPantalla(["(sin nombre) [AGO]"], Hisense));
    }

    [Fact]
    public void La_tele_recordada_sin_ip_no_esta_en_red()
    {
        Assert.Null(new TeleRecordada { Pantalla = "QLEDSeries65" }.EnRed);
        var r = new TeleRecordada { Ip = "192.168.100.76", Tipo = TipoTele.Roku, Fabricante = "Hisense", Modelo = "QLED-Series-65" };
        Assert.Equal(Hisense, r.EnRed);
        Assert.Equal("Hisense QLED-Series-65", r.EnRed!.Descripcion);
    }
}
