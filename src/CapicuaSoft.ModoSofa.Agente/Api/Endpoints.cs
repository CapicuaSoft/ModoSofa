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
using CapicuaSoft.ModoSofa.Agente.Servicios;
using CapicuaSoft.ModoSofa.Agente.Win32;
using CapicuaSoft.ModoSofa.Nucleo;

namespace CapicuaSoft.ModoSofa.Agente.Api;

public static class Endpoints
{
    /// <summary>
    /// /api/* exige el token del móvil (cabecera Authorization: Bearer o ?t= para EventSource).
    /// /api/alexa exige su propio token: es lo único que se expone a internet (Tailscale Funnel).
    /// </summary>
    public static void UsarSeguridad(this WebApplication app)
    {
        app.Use(async (ctx, siguiente) =>
        {
            var ruta = ctx.Request.Path;
            if (!ruta.StartsWithSegments("/api"))
            {
                await siguiente();
                return;
            }

            var secretos = ctx.RequestServices.GetRequiredService<AlmacenSecretos>().Valor;
            var cabecera = ctx.Request.Headers.Authorization.ToString();
            var token = cabecera.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? cabecera["Bearer ".Length..].Trim()
                : ctx.Request.Query["t"].ToString();

            var esperado = ruta.StartsWithSegments("/api/alexa") ? secretos.TokenAlexa : secretos.TokenApi;
            if (!AlmacenSecretos.Iguales(token, esperado))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await siguiente();
        });
    }

    public static void MapearApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/estado", (PanelEstado panel) => panel.Tomar());

        // Ayuda del menú en la tele: atajos del mando (los configurados incluidos) y frases de Alexa.
        api.MapGet("/ayuda", (Configuracion config, RegistroAcciones r) => new
        {
            lanzador = config.Lanzadores.AlEntrar().ToString(),
            menu = new { combo = config.Mando.ComboOverlay, segundos = config.Mando.MantenerMs / 1000.0 },
            atajos = config.Mando.Atajos.Select(a => new { combo = a.Key, accion = r.Buscar(a.Value)?.Nombre ?? a.Value }),
            juegos = config.Mando.AyudaJuegos.Select(j => new { donde = j.Donde, botones = j.Botones, mantener = j.Mantener, que = j.Que }),
            alexa = new
            {
                activada = config.Alexa.Activada,
                invocacion = PuenteAlexa.Invocacion,
                ejemplos = PuenteAlexa.Ejemplos.Select(e => new { frase = e.Frase, que = e.Que }),
            },
        });

        api.MapGet("/acciones", (RegistroAcciones r) =>
            r.Todas.Select(a => new { a.Id, a.Nombre, a.Grupo, a.Peligrosa }));

        api.MapPost("/acciones/{id}", (string id, RegistroAcciones r) =>
            r.Lanzar(id, "móvil") ? Results.Accepted() : Results.NotFound());

        api.MapGet("/eventos", async (HttpContext ctx, Eventos eventos, PanelEstado panel, RegistroLog registroLog) =>
        {
            ctx.Response.Headers.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers["X-Accel-Buffering"] = "no";

            var (lector, baja) = eventos.Suscribir();
            using (baja)
            {
                eventos.Publicar("estado", panel.Tomar());
                var ct = ctx.RequestAborted;
                while (!ct.IsCancellationRequested)
                {
                    using var latido = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    latido.CancelAfter(TimeSpan.FromSeconds(15));
                    try
                    {
                        var mensaje = await lector.ReadAsync(latido.Token);
                        await ctx.Response.WriteAsync(mensaje, ct);
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    {
                        await ctx.Response.WriteAsync(": latido\n\n", ct); // mantiene viva la conexión
                    }
                    catch (OperationCanceledException) { break; }
                    await ctx.Response.Body.FlushAsync(ct);
                }
            }
        });

        api.MapGet("/log", (RegistroLog l, int? n) => l.Ultimas(Math.Clamp(n ?? 300, 1, 1000)));
        api.MapDelete("/log", (RegistroLog l) => { l.Vaciar(); return Results.NoContent(); });

        api.MapGet("/config", () => Results.Text(File.ReadAllText(Rutas.Config), "application/json"));

        api.MapPut("/config", async (HttpRequest req, IHostApplicationLifetime vida, ILoggerFactory lf) =>
        {
            var json = await new StreamReader(req.Body).ReadToEndAsync();
            try
            {
                Configuracion.Deserializar(json).Guardar(Rutas.Config);
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            lf.CreateLogger("ModoSofa.Api").LogInformation("Configuración guardada desde el móvil; reiniciando.");
            Reiniciar(vida);
            return Results.Ok(new { reiniciando = true });
        });

        api.MapGet("/diagnostico", async (Pantallas pantallas, Audio audio, Lanzadores lanzadores, RetroArch ra,
            Configuracion config, MandoServicio mando, IdentidadTele identidad) =>
        {
            object? Probar(Func<object?> f)
            {
                try { return f(); }
                catch (Exception ex) { return new { error = ex.Message }; }
            }

            return new
            {
                version = PanelEstado.Version,
                pantallas = Probar(() => pantallas.Conectadas()),
                tele = Probar(() =>
                {
                    var nombre = identidad.Pantalla(pantallas.Conectadas());
                    return new { fragmento = nombre ?? "(sin reconocer)", conectada = nombre is not null && pantallas.EstaConectada(nombre) };
                }),
                audio = Probar(() => audio.Salidas().Select(d => new { d.Nombre, d.PorDefecto })),
                audioSofa = identidad.Audio(identidad.PantallaConocida) ?? "(no se cambia)",
                lanzador = config.Lanzadores.AlEntrar().ToString(),
                steam = Probar(() => lanzadores.RutaSteam()),
                playnite = Probar(() => lanzadores.RutaPlaynite()),
                esde = new { ruta = config.Lanzadores.EsdeExe, existe = File.Exists(config.Lanzadores.EsdeExe) },
                retroArch = new { abierto = ra.Abierto(), comandosDeRed = ra.Abierto() ? await ra.EstadoAsync() ?? "sin respuesta" : "(cerrado)" },
                activo = Probar(() => { var a = lanzadores.Detectar(); return new { tipo = a.Tipo.ToString(), a.Nombre }; }),
                mandos = mando.Conectados,
                red = Probar(() => Red()),
                rutas = new { config = Rutas.Config, logs = Rutas.Logs },
            };
        });

        // La tele: qué pantalla es, dónde está en la red y en qué estado (para la tarjeta del móvil).
        api.MapGet("/tele", async (ControlTele tele, IdentidadTele identidad, Pantallas pantallas, Configuracion config) =>
        {
            var lista = pantallas.Conectadas();
            var nombre = identidad.Pantalla(lista);
            var pantalla = new
            {
                nombre,
                automatica = identidad.PantallaAuto,
                conectada = nombre is not null && lista.Any(p => p.Nombre.Contains(nombre, StringComparison.OrdinalIgnoreCase)),
                audio = identidad.Audio(nombre),
                conectadas = lista.Select(p => new
                {
                    p.Nombre,
                    esTele = nombre is not null && p.Nombre.Contains(nombre, StringComparison.OrdinalIgnoreCase),
                }),
            };
            if (!tele.Configurada) return Results.Ok(new { control = false, pantalla });

            string? tipo = null, modelo = null, error = null;
            bool? vinculada = null, encendida = null;
            try
            {
                switch (await tele.TipoAsync())
                {
                    case TipoTele.NetCast:
                        tipo = "NetCast";
                        modelo = await tele.NetCast.ModeloAsync();
                        vinculada = tele.NetCast.Vinculada;
                        encendida = modelo is not null;
                        break;
                    case TipoTele.Roku:
                        tipo = "Roku";
                        var info = await tele.Roku.InformacionAsync();
                        modelo = info is null ? identidad.EnRed?.Descripcion : RokuProtocolo.Modelo(info);
                        encendida = info is null ? null : RokuProtocolo.Encendida(info);
                        break;
                    default:
                        tipo = "webOS";
                        modelo = identidad.EnRed?.Descripcion;
                        break;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return Results.Ok(new { control = true, ip = identidad.Ip, ipAutomatica = identidad.IpAuto, tipo, modelo, vinculada, encendida, error, pantalla });
        });
        api.MapPost("/tele/buscar", async (IdentidadTele identidad) =>
        {
            if (!identidad.IpAuto) return Results.BadRequest(new { error = "La IP de la tele está escrita en la configuración (Tele.LgIp)." });
            var tele = await identidad.BuscarAsync();
            return tele is null
                ? Results.BadRequest(new { error = "No encuentro ninguna tele en la red." })
                : Results.Ok(new { tele.Ip, descripcion = tele.Descripcion });
        });
        api.MapPost("/tele/pantalla", (PantallaTele datos, IdentidadTele identidad) =>
        {
            identidad.ElegirPantalla(string.IsNullOrWhiteSpace(datos.Nombre) ? null : datos.Nombre);
            return Results.NoContent();
        });
        api.MapPost("/tele/codigo", async (ControlTele tele) =>
        {
            try { await tele.NetCast.MostrarCodigoAsync(); return Results.NoContent(); }
            catch (Exception ex) { return Results.BadRequest(new { error = ex.Message }); }
        });
        api.MapPost("/tele/vincular", async (ControlTele tele, CodigoTele datos) =>
        {
            try { await tele.NetCast.VincularAsync(datos.Codigo); return Results.NoContent(); }
            catch (Exception ex) { return Results.BadRequest(new { error = ex.Message }); }
        });

        api.MapPost("/alexa", (PeticionAlexa peticion, Configuracion config, RegistroAcciones r, ILoggerFactory lf) =>
        {
            if (!config.Alexa.Activada) return Results.NotFound();
            var (accion, respuesta) = PuenteAlexa.Resolver(peticion);
            lf.CreateLogger("ModoSofa.Alexa").LogInformation("Alexa: {Intent} → {Accion}", peticion.Intent, accion ?? "(sin acción)");
            if (accion is not null && !r.Lanzar(accion, "Alexa"))
                return Results.Ok(new RespuestaAlexa("Esa acción no existe en el equipo.", true, null));
            return Results.Ok(respuesta);
        });
    }

    /// <summary>Interfaces activas con su IPv4 y MAC: la app Android guarda la MAC para el Wake-on-LAN.</summary>
    private static object Red() =>
        System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                     && n.NetworkInterfaceType is System.Net.NetworkInformation.NetworkInterfaceType.Ethernet
                        or System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211
                     // Los adaptadores virtuales (Hyper-V, VPN…) no despiertan el equipo.
                     && !n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
                     && !n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase))
            .Select(n => new
            {
                nombre = n.Name,
                cable = n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,
                mac = string.Join(":", n.GetPhysicalAddress().GetAddressBytes().Select(b => b.ToString("X2"))),
                ip = n.GetIPProperties().UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString(),
            })
            .Where(n => n.ip is not null && n.mac.Length > 0)
            .ToList();

    /// <summary>Lanza una nueva instancia que espera a que esta suelte el mutex, y se cierra.</summary>
    private static void Reiniciar(IHostApplicationLifetime vida)
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--esperar") { UseShellExecute = false });
        _ = Task.Delay(300).ContinueWith(_ => vida.StopApplication());
    }
}

public sealed record CodigoTele(string Codigo);
public sealed record PantallaTele(string? Nombre);
