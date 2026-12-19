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
using System.Net.NetworkInformation;
using System.Net.Sockets;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Efectos;

/// <summary>
/// Busca la tele en la red de casa: prueba los puertos de cada marca en los equipos de la subred
/// (Roku 8060, LG NetCast 8080, LG webOS 3000/3001) y confirma con su API antes de darla por
/// buena. Tarda 1-3 s. Solo mira las redes con puerta de enlace (la de casa), no Tailscale ni las
/// virtuales.
/// </summary>
public static class BuscadorTeles
{
    private static readonly int[] Puertos = [RokuProtocolo.Puerto, 8080, 3001, 3000];
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private static readonly TimeSpan EsperaConexion = TimeSpan.FromMilliseconds(700);

    /// <summary>Recorre la red; antes prueba <paramref name="preferida"/> (la IP de la última vez).</summary>
    public static async Task<TeleEnRed?> BuscarAsync(string? preferida, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(preferida) && await ProbarAsync(preferida, ct) is { } deSiempre)
            return deSiempre;

        var abiertos = new List<(string Ip, int Puerto)>();
        using var limite = new SemaphoreSlim(256);
        var tareas = Candidatas().SelectMany(ip => Puertos.Select(async puerto =>
        {
            await limite.WaitAsync(ct);
            try
            {
                if (await AbiertoAsync(ip, puerto, ct))
                    lock (abiertos) abiertos.Add((ip, puerto));
            }
            finally { limite.Release(); }
        }));
        await Task.WhenAll(tareas);

        // Primero las que se identifican del todo (Roku, NetCast) y después las webOS.
        foreach (var ip in abiertos.OrderBy(a => Array.IndexOf(Puertos, a.Puerto)).Select(a => a.Ip).Distinct())
        {
            var puertos = abiertos.Where(a => a.Ip == ip).Select(a => a.Puerto).ToHashSet();
            if (await IdentificarAsync(ip, puertos, ct) is { } tele) return tele;
        }
        return null;
    }

    /// <summary>Si en esa IP hay una tele, cuál.</summary>
    public static async Task<TeleEnRed?> ProbarAsync(string ip, CancellationToken ct = default)
    {
        var puertos = new HashSet<int>();
        await Task.WhenAll(Puertos.Select(async p => { if (await AbiertoAsync(ip, p, ct)) lock (puertos) puertos.Add(p); }));
        return await IdentificarAsync(ip, puertos, ct);
    }

    private static async Task<TeleEnRed?> IdentificarAsync(string ip, HashSet<int> puertos, CancellationToken ct)
    {
        if (puertos.Contains(RokuProtocolo.Puerto))
        {
            var info = await LeerAsync(new HttpRequestMessage(HttpMethod.Get, $"http://{ip}:{RokuProtocolo.Puerto}/query/device-info"), ct);
            if (info is not null && RokuProtocolo.Modelo(info) is not null)
                return new TeleEnRed(TipoTele.Roku, ip, RokuProtocolo.Dato(info, "vendor-name"), RokuProtocolo.Dato(info, "model-name"),
                    RokuProtocolo.Mac(info) ?? MacDe(ip));
        }
        if (puertos.Contains(8080))
        {
            var peticion = new HttpRequestMessage(HttpMethod.Get, $"http://{ip}:8080/udap/api/data?target=netrcu.model");
            peticion.Headers.UserAgent.ParseAdd(NetCastProtocolo.AgenteDeUsuario);
            if (await LeerAsync(peticion, ct) is { } respuesta && NetCastProtocolo.Modelo(respuesta) is { } modelo)
                return new TeleEnRed(TipoTele.NetCast, ip, "LG", modelo, MacDe(ip));
        }
        // webOS no se deja preguntar sin emparejarse: basta con que escuche en sus dos puertos.
        if (puertos.Contains(3000) && puertos.Contains(3001))
            return new TeleEnRed(TipoTele.WebOs, ip, "LG", null, MacDe(ip));
        return null;
    }

    /// <summary>MAC de un equipo de la red local por ARP (ya se le ha hablado: está en la caché).</summary>
    private static string? MacDe(string ip)
    {
        try
        {
            var destino = BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes());
            var mac = new byte[6];
            var largo = (uint)mac.Length;
            if (SendARP(destino, 0, mac, ref largo) != 0 || largo != 6) return null;
            return string.Join(':', mac.Select(b => b.ToString("X2")));
        }
        catch (Exception)
        {
            return null;
        }
    }

    [System.Runtime.InteropServices.DllImport("iphlpapi.dll")]
    private static extern int SendARP(uint destino, uint origen, byte[] mac, ref uint largo);

    private static async Task<string?> LeerAsync(HttpRequestMessage peticion, CancellationToken ct)
    {
        try
        {
            using (peticion)
            using (var r = await Http.SendAsync(peticion, ct))
                return r.IsSuccessStatusCode ? await r.Content.ReadAsStringAsync(ct) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task<bool> AbiertoAsync(string ip, int puerto, CancellationToken ct)
    {
        using var tcp = new TcpClient();
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(EsperaConexion);
        try
        {
            await tcp.ConnectAsync(ip, puerto, limite.Token);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Los demás equipos de las redes con puerta de enlace IPv4. Una red más grande que /24 se
    /// recorre solo en el /24 del PC: la tele de casa está ahí.
    /// </summary>
    private static IEnumerable<string> Candidatas()
    {
        var vistas = new HashSet<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var propiedades = nic.GetIPProperties();
            if (!propiedades.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                continue;

            foreach (var u in propiedades.UnicastAddresses.Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork))
            {
                var prefijo = Math.Max(u.PrefixLength, 24);
                if (prefijo >= 31) continue;
                var propia = BitConverter.ToUInt32(u.Address.GetAddressBytes().Reverse().ToArray());
                var mascara = uint.MaxValue << (32 - prefijo);
                var red = propia & mascara;
                for (var host = 1u; host < ~mascara; host++)
                {
                    var valor = red | host;
                    if (valor == propia) continue;
                    var ip = new IPAddress(BitConverter.GetBytes(valor).Reverse().ToArray()).ToString();
                    if (vistas.Add(ip)) yield return ip;
                }
            }
        }
    }
}
