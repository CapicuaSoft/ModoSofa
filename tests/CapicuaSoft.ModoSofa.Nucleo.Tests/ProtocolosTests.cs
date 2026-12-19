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

public class EdidTests
{
    // DisplayConfigGetDeviceInfo devuelve los bytes del EDID (big-endian) leídos como little-endian.
    [Theory]
    [InlineData((ushort)0xEF04, "AGO")] // el monitor de este PC (comprobado con WmiMonitorID)
    [InlineData((ushort)0x6D1E, "GSM")] // LG Electronics
    [InlineData((ushort)0x2D4C, "SAM")] // Samsung
    public void Decodifica_el_fabricante(ushort id, string esperado)
    {
        Assert.Equal(esperado, Edid.Fabricante(id));
    }

    [Fact]
    public void Sin_fabricante()
    {
        Assert.Equal("?", Edid.Fabricante(0));
    }
}

public class WakeOnLanTests
{
    [Theory]
    [InlineData("02:11:22:33:44:55")]
    [InlineData("02-11-22-33-44-55")]
    [InlineData("021122334455")]
    public void Paquete_magico(string mac)
    {
        var p = WakeOnLanPaquete.Crear(mac);
        Assert.Equal(102, p.Length);
        Assert.All(p[..6], b => Assert.Equal(0xFF, b));
        byte[] esperada = [0x02, 0x11, 0x22, 0x33, 0x44, 0x55];
        for (var i = 1; i <= 16; i++) Assert.Equal(esperada, p[(i * 6)..(i * 6 + 6)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("02:11:22:33:44")]
    [InlineData("ZZ:11:22:33:44:55")]
    public void Rechaza_MAC_no_validas(string mac)
    {
        Assert.Throws<FormatException>(() => WakeOnLanPaquete.Crear(mac));
    }
}

public class RetroArchProtocoloTests
{
    [Theory]
    [InlineData("GET_STATUS PLAYING snes,Super Mario World,crc32=b19ed489\n", "PLAYING")]
    [InlineData("GET_STATUS PAUSED snes,Juego,crc32=0", "PAUSED")]
    [InlineData("GET_STATUS CONTENTLESS", "CONTENTLESS")]
    public void Lee_el_estado(string respuesta, string esperado)
    {
        Assert.Equal(esperado, RetroArchProtocolo.EstadoDe(respuesta));
    }

    [Theory]
    [InlineData("")]
    [InlineData("GET_STATUS")]
    [InlineData("VERSION 1.22.2")]
    public void Ignora_respuestas_ajenas(string respuesta)
    {
        Assert.Null(RetroArchProtocolo.EstadoDe(respuesta));
    }
}

public class NetCastProtocoloTests
{
    [Fact]
    public void Saludo_lleva_solo_las_cifras_del_codigo()
    {
        var xml = NetCastProtocolo.Saludo(" 123 456 ");
        Assert.Contains("<name>hello</name><value>123456</value><port>8080</port>", xml);
        Assert.Throws<FormatException>(() => NetCastProtocolo.Saludo("abc"));
    }

    [Fact]
    public void Apagar_es_la_tecla_1()
    {
        Assert.Contains("<name>HandleKeyInput</name><value>1</value>", NetCastProtocolo.Pulsar(NetCastProtocolo.Tecla.Encendido));
    }

    [Fact]
    public void Lee_el_modelo_de_la_respuesta_real_de_la_50LB5830()
    {
        const string respuesta = """<?xml version="1.0" encoding="utf-8"?><envelope><device><deviceType>TV</deviceType><modelName>50LB5830-UV_36</modelName><friendlyName>[TV][LG]TVLG</friendlyName></device></envelope>""";
        Assert.Equal("50LB5830-UV_36", NetCastProtocolo.Modelo(respuesta));
        Assert.Null(NetCastProtocolo.Modelo("<html>404</html>"));
    }
}

public class RokuProtocoloTests
{
    // Recorte de la respuesta real de la Hisense 65" (QLED-Series-65, Roku OS 15.3.4).
    private const string DeviceInfo = """
        <?xml version="1.0" encoding="UTF-8" ?>
        <device-info>
            <vendor-name>Hisense</vendor-name>
            <model-name>QLED-Series-65</model-name>
            <is-tv>true</is-tv>
            <ecp-setting-mode>permissive</ecp-setting-mode>
            <power-mode>PowerOn</power-mode>
            <supports-warm-standby>true</supports-warm-standby>
        </device-info>
        """;

    [Theory]
    [InlineData("HDMI_2", "InputHDMI2")]
    [InlineData("HDMI2", "InputHDMI2")]
    [InlineData(" hdmi 1 ", "InputHDMI1")]
    [InlineData("tvinput.hdmi3", "InputHDMI3")]
    [InlineData("InputHDMI4", "InputHDMI4")]
    [InlineData("TV", "InputTuner")]
    [InlineData("av", "InputAV1")]
    public void Traduce_la_entrada_a_tecla(string entrada, string tecla)
    {
        Assert.Equal(tecla, RokuProtocolo.TeclaEntrada(entrada));
    }

    [Theory]
    [InlineData("HDMI")]
    [InlineData("Netflix")]
    public void Entrada_desconocida(string entrada)
    {
        Assert.Throws<FormatException>(() => RokuProtocolo.TeclaEntrada(entrada));
    }

    [Fact]
    public void Lee_modelo_y_encendido_de_la_Hisense()
    {
        Assert.Equal("Hisense QLED-Series-65", RokuProtocolo.Modelo(DeviceInfo));
        Assert.True(RokuProtocolo.Encendida(DeviceInfo));
        Assert.False(RokuProtocolo.Encendida(DeviceInfo.Replace("PowerOn", "DisplayOff")));
        Assert.Null(RokuProtocolo.Modelo("<html>404</html>"));
    }

    [Fact]
    public void Lee_la_MAC_de_la_interfaz_que_usa()
    {
        const string cable = "<device-info><wifi-mac>7c:8a:3c:19:a4:cf</wifi-mac><ethernet-mac>c4:8a:ce:10:87:7c</ethernet-mac><network-type>ethernet</network-type></device-info>";
        Assert.Equal("C4:8A:CE:10:87:7C", RokuProtocolo.Mac(cable));
        Assert.Equal("7C:8A:3C:19:A4:CF", RokuProtocolo.Mac(cable.Replace(">ethernet<", ">wifi<")));
        Assert.Null(RokuProtocolo.Mac("<device-info></device-info>"));
    }

    [Fact]
    public void Lee_la_entrada_activa()
    {
        // Respuestas reales de la Hisense: en HDMI 2 y en el menú de inicio.
        Assert.Equal("HDMI_2", RokuProtocolo.EntradaActiva(
            """<active-app><app id="tvinput.hdmi2" type="tvin" version="1.0.0" ui-location="tvinput.hdmi2">Reproductor Blu-ray</app></active-app>"""));
        Assert.Null(RokuProtocolo.EntradaActiva(
            """<active-app><app id="562859" type="home" version="26.40.12" ui-location="home">Roku Dynamic Menu</app></active-app>"""));
    }

    [Fact]
    public void Adivina_la_entrada_del_PC_por_su_nombre()
    {
        const string apps = """
            <apps>
                <app id="tvinput.hdmi1" type="tvin" version="1.0.0">Reproductor Blu-ray</app>
                <app id="tvinput.hdmi2" type="tvin" version="1.0.0">Computadora</app>
                <app id="tvinput.hdmi3" type="tvin" version="1.0.0">HDMI 3</app>
                <app id="12" type="appl" version="61.2523.1521020">Netflix</app>
            </apps>
            """;
        Assert.Equal("HDMI_2", RokuProtocolo.EntradaDelPc(apps));
        Assert.Equal("HDMI_3", RokuProtocolo.EntradaDelPc(apps.Replace("Computadora", "Consola").Replace("HDMI\u00a03", "PC")));
        Assert.Null(RokuProtocolo.EntradaDelPc(apps.Replace("Computadora", "HDMI 2")));
    }
}
