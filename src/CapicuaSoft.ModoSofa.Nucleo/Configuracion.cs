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

using System.Text.Json;
using System.Text.Json.Serialization;

namespace CapicuaSoft.ModoSofa.Nucleo;

/// <summary>
/// Toda la configuración de ModoSofá. Vive en <c>%APPDATA%\ModoSofa\config.json</c>; si falta,
/// se crea con estos valores por defecto. Los fragmentos de nombre se comparan sin distinguir
/// mayúsculas.
/// </summary>
public sealed class Configuracion
{
    /// <summary>Puerto HTTP del agente (móvil, overlay, Alexa vía Tailscale).</summary>
    public int Puerto { get; set; } = 5790;

    /// <summary>Si es false, solo escucha en 127.0.0.1 (el móvil tendría que entrar por Tailscale serve).</summary>
    public bool EscucharEnRed { get; set; } = true;

    public TeleConfig Tele { get; set; } = new();
    public AudioConfig Audio { get; set; } = new();
    public VentanasConfig Ventanas { get; set; } = new();
    public EnergiaConfig Energia { get; set; } = new();
    public LanzadoresConfig Lanzadores { get; set; } = new();
    public MandoConfig Mando { get; set; } = new();
    public GuardianConfig Guardian { get; set; } = new();
    public AlexaConfig Alexa { get; set; } = new();
    public ActualizacionesConfig Actualizaciones { get; set; } = new();

    public static readonly JsonSerializerOptions OpcionesJson = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Carga el fichero; si no existe lo crea con los valores por defecto.</summary>
    public static Configuracion Cargar(string ruta)
    {
        if (!File.Exists(ruta))
        {
            var porDefecto = new Configuracion();
            porDefecto.Guardar(ruta);
            return porDefecto;
        }

        var json = File.ReadAllText(ruta);
        return Deserializar(json);
    }

    public static Configuracion Deserializar(string json) =>
        JsonSerializer.Deserialize<Configuracion>(json, OpcionesJson)
        ?? throw new InvalidDataException("La configuración está vacía.");

    public string Serializar() => JsonSerializer.Serialize(this, OpcionesJson);

    public void Guardar(string ruta) => Ficheros.EscribirAtomico(ruta, Serializar());
}

public sealed class TeleConfig
{
    /// <summary>
    /// Fragmento del nombre que la tele anuncia por HDMI (EDID). «Auto» (o vacío): ModoSofá la
    /// reconoce comparando las pantallas con la tele que encuentra en la red, o por llamarse «… TV»,
    /// y la recuerda en tele.json. También se elige desde el móvil (Ajustes → Tele).
    /// </summary>
    public string NombrePantalla { get; set; } = IdentificacionTele.Auto;

    /// <summary>Entrar en modo sofá en cuanto se detecta la tele conectada.</summary>
    public bool EntrarAlConectar { get; set; } = true;

    /// <summary>Volver al modo trabajo cuando la tele desaparece (se desenchufa el cable).</summary>
    public bool SalirAlDesconectar { get; set; } = true;

    /// <summary>Tiempo que el cambio debe mantenerse antes de reaccionar (anti-rebote del HDMI).</summary>
    public int EsperaDeteccionMs { get; set; } = 4000;

    /// <summary>
    /// Segundos que se espera a que la tele acepte la imagen del PC (se enchufa el cable y después
    /// se enciende la tele y se busca su entrada HDMI).
    /// </summary>
    public int EsperaImagenS { get; set; } = 90;

    /// <summary>
    /// Controlar la tele por red: LG (webOS o NetCast) o Roku (Hisense, TCL…). Las opciones llevan
    /// el prefijo «Lg» de cuando solo había LG, y valen para todas.
    /// </summary>
    public bool ControlarLg { get; set; } = true;
    /// <summary>IP de la tele. «Auto» (o vacío): se busca en la red de casa y se recuerda en tele.json.</summary>
    public string LgIp { get; set; } = IdentificacionTele.Auto;
    /// <summary>
    /// MAC de la tele para encenderla por Wake-on-LAN (webOS: «Encender con Wi-Fi/LAN»). En una Roku
    /// es opcional: con «Inicio rápido de TV» se enciende por la red sin ella.
    /// </summary>
    public string LgMac { get; set; } = "";
    /// <summary>
    /// «Auto» (pregunta a la tele), «WebOs» (LG de 2014 en adelante: encender, entrada, apagar),
    /// «NetCast» (LG anteriores, p. ej. la 50LB5830: solo apagar; no se pueden encender por red) o
    /// «Roku» (Hisense, TCL…: encender, entrada y apagar por ECP, puerto 8060).
    /// </summary>
    public string LgTipo { get; set; } = "Auto";
    /// <summary>
    /// Entrada a la que cambiar al entrar en modo sofá (HDMI_1, HDMI_2…; en Roku también TV o AV).
    /// «Auto» (Roku): la que se llama «Computadora», «PC»… y después la última en la que se vio la
    /// imagen del PC. Vacío: no cambiar.
    /// </summary>
    public string LgEntrada { get; set; } = IdentificacionTele.Auto;
    public bool EncenderAlEntrar { get; set; } = true;
    public bool ApagarAlSalir { get; set; } = true;
}

public sealed class AudioConfig
{
    /// <summary>
    /// Fragmento del nombre del dispositivo de salida de la tele. «Auto»: el de su pantalla (Windows
    /// llama igual a su salida HDMI). Vacío: no cambiar el audio.
    /// </summary>
    public string DispositivoSofa { get; set; } = IdentificacionTele.Auto;

    /// <summary>Volumen (0-100) al entrar en modo sofá; -1 para no tocarlo.</summary>
    public int VolumenInicialSofa { get; set; } = -1;

    /// <summary>Pasos por cada orden de subir/bajar volumen.</summary>
    public int Pasos { get; set; } = 2;
}

public sealed class VentanasConfig
{
    /// <summary>Minimizar todas las ventanas de trabajo al entrar (y restaurarlas al salir).</summary>
    public bool Minimizar { get; set; } = true;

    /// <summary>Procesos (sin .exe) que se cierran al entrar.</summary>
    public List<string> CerrarProcesos { get; set; } = ["ms-teams", "Teams", "OUTLOOK", "olk"];

    /// <summary>Si sigue vivo tras <see cref="EsperaCierreMs"/>, se termina el proceso.</summary>
    public bool ForzarCierre { get; set; } = true;
    public int EsperaCierreMs { get; set; } = 5000;

    /// <summary>Volver a abrir al salir los procesos que se cerraron al entrar.</summary>
    public bool RelanzarAlSalir { get; set; } = true;

    /// <summary>Procesos cuyas ventanas nunca se minimizan.</summary>
    public List<string> NoMinimizar { get; set; } = [];
}

public sealed class EnergiaConfig
{
    /// <summary>GUID del plan de energía para jugar (powercfg /list). Vacío: no cambiar.</summary>
    public string PlanSofa { get; set; } = "";

    /// <summary>Impedir que el PC o la pantalla se suspendan mientras dura el modo sofá.</summary>
    public bool EvitarSuspension { get; set; } = true;
}

/// <summary>Lo que se abre a pantalla completa al entrar en modo sofá.</summary>
public enum Lanzador
{
    /// <summary>Steam Big Picture.</summary>
    Steam,
    /// <summary>Playnite en modo pantalla completa (con Steam abierto y minimizado detrás).</summary>
    Playnite,
    /// <summary>ES-DE (EmulationStation).</summary>
    EsDe,
}

public sealed class LanzadoresConfig
{
    /// <summary>Qué se abre al entrar en modo sofá: «Steam», «Playnite» o «EsDe».</summary>
    public Lanzador Principal { get; set; } = Lanzador.Steam;

    /// <summary>Ruta de steam.exe. Vacío: se lee del registro.</summary>
    public string SteamExe { get; set; } = "";
    public bool CerrarSteamAlSalir { get; set; } = true;

    /// <summary>
    /// Ruta de Playnite.FullscreenApp.exe (o de la carpeta de Playnite). Vacío: se busca la
    /// instalación en marcha, la normal (%LOCALAPPDATA%\Playnite) y C:\Games\Playnite.
    /// </summary>
    public string PlayniteExe { get; set; } = "";

    /// <summary>
    /// Con Playnite, arrancar también Steam minimizado (en la bandeja): así los juegos de Steam
    /// que lance Playnite no esperan los ~15 s que tarda Steam en arrancar.
    /// </summary>
    public bool SteamEnSegundoPlano { get; set; } = true;

    /// <summary>
    /// Al salir, cerrar Playnite. Si estaba abierto en modo escritorio al entrar, se cierra la
    /// pantalla completa y se vuelve a abrir en escritorio.
    /// </summary>
    public bool CerrarPlayniteAlSalir { get; set; } = true;

    public string EsdeExe { get; set; } = @"C:\Games\EmulationStation\ES-DE.exe";
    /// <summary>Obsoleto: equivale a <c>"Principal": "EsDe"</c> (se respeta si sigue en el fichero).</summary>
    public bool AbrirEsdeAlEntrar { get; set; } = false;

    /// <summary>El lanzador que se abre al entrar, contando con la opción antigua.</summary>
    public Lanzador AlEntrar() => AbrirEsdeAlEntrar && Principal == Lanzador.Steam ? Lanzador.EsDe : Principal;

    /// <summary>
    /// Pantalla de espera a pantalla completa mientras se entra en modo sofá: Steam tarda en
    /// arrancar y, sin ella, parece que el PC no hace nada.
    /// </summary>
    public bool PantallaEspera { get; set; } = true;

    public int RetroArchPuerto { get; set; } = 55355;

    /// <summary>
    /// Otros emuladores que lanza ES-DE, aparte de RetroArch. Se tratan como él: no se minimizan,
    /// «Cerrar juego» los cierra sin preguntar y vuelve a ES-DE. OpenBOR se lanza a través de
    /// LanzarOpenBor.exe (pantalla de carga que abre OpenBOR.exe y espera a que termine).
    /// </summary>
    public List<string> EmuladoresEsDe { get; set; } = ["OpenBOR", "LanzarOpenBor"];

    /// <summary>Fragmentos de ruta que identifican el ejecutable de un juego.</summary>
    public List<string> PatronesRutaJuegos { get; set; } = [@"steamapps\common", @"C:\Games"];

    /// <summary>Procesos que nunca se consideran «el juego» (se suman a la lista interna).</summary>
    public List<string> ProcesosNoJuego { get; set; } = [];
}

public sealed class MandoConfig
{
    public bool Activado { get; set; } = true;

    /// <summary>
    /// Combinación que, mantenida <see cref="MantenerMs"/>, abre o cierra el menú en la tele.
    /// Back solo: Back+Start lo usa Steam (abre su menú y su teclado en pantalla), y en RetroArch
    /// Select (= Back) ya no forma parte de ninguna combinación. Probado en el equipo real.
    /// </summary>
    public string ComboOverlay { get; set; } = "Back";
    public int MantenerMs { get; set; } = 2000;

    /// <summary>
    /// Combinación exacta → id de acción, sin abrir el menú. Vacío por defecto: cualquier
    /// combinación que no use el juego la usa Steam o RetroArch, y todo está en el menú.
    /// Ejemplo: { "LB+RB+B": "juego.cerrar" }.
    /// </summary>
    public Dictionary<string, string> Atajos { get; set; } = new();

    /// <summary>Pausar RetroArch mientras el overlay está abierto.</summary>
    public bool PausarRetroArchConOverlay { get; set; } = true;

    /// <summary>
    /// «Dentro de los juegos» en la pestaña Mando del menú de la tele: botones que usan los juegos,
    /// emuladores y lanzadores (no ModoSofá). Solo informativo; se añaden los de cada equipo.
    /// </summary>
    public List<AyudaBoton> AyudaJuegos { get; set; } =
    [
        new() { Donde = "RetroArch", Botones = "Start", Mantener = true, Que = "Abre el menú de RetroArch" },
        new() { Donde = "Steam", Botones = "Back+Start", Que = "Menú y teclado de Steam" },
    ];
}

/// <summary>Una línea de la ayuda del mando: «Dolphin (Wii): L3 → cambia la orientación del mando».</summary>
public sealed class AyudaBoton
{
    /// <summary>Juego, emulador o lanzador (vacío: vale para todos).</summary>
    public string Donde { get; set; } = "";
    /// <summary>Botones con los nombres de siempre, unidos con «+»: «Back+Start», «L3», «LB+RB+A».</summary>
    public string Botones { get; set; } = "";
    /// <summary>Hay que mantenerlos pulsados.</summary>
    public bool Mantener { get; set; }
    public string Que { get; set; } = "";
}

public sealed class GuardianConfig
{
    /// <summary>Durante el modo sofá, si una ventana de trabajo se pone delante, se minimiza.</summary>
    public bool Activado { get; set; } = true;
    public int IntervaloMs { get; set; } = 750;
}

public sealed class ActualizacionesConfig
{
    /// <summary>Preguntar a GitHub una vez al día si hay un release más nuevo.</summary>
    public bool Comprobar { get; set; } = true;

    /// <summary>
    /// Instalarlo solo, con el instalador del release verificado por SHA-256. Únicamente en modo
    /// trabajo: con el modo sofá activo se espera a que termine. Si es false, solo avisa.
    /// </summary>
    public bool InstalarSolo { get; set; } = true;
}

public sealed class AlexaConfig
{
    /// <summary>Aceptar órdenes en /api/alexa (con su propio token).</summary>
    public bool Activada { get; set; } = true;
}
