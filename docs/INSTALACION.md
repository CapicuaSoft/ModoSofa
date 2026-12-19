# Instalación y puesta en marcha

## 1. El agente en el PC

**Con el instalador** (lo normal): descarga `ModoSofa-Setup-X.Y.Z.exe` de la
[página de releases](https://github.com/CapicuaSoft/ModoSofa/releases/latest) y ejecútalo.
Se instala para tu usuario en `%LOCALAPPDATA%\Programs\ModoSofa`, sin permisos de administrador.
Opciones: iniciar con Windows, regla de firewall para el móvil (pide administrador una vez y
además bloquea la entrada a RetroArch desde la red), comandos de red de RetroArch e inicio de
sesión automático. Lo que hace cada paso queda en
`%LOCALAPPDATA%\CapicuaSoft\ModoSofa\instalacion.log`.
Se desinstala desde *Configuración → Aplicaciones*; al final pregunta si borrar la configuración.

Después **se actualiza solo**: una vez al día busca un release nuevo y, si lo hay, lo instala en
silencio en modo trabajo, con la misma configuración. La 0.1.0 solo sabía avisar: desde ella hay
que instalar la versión nueva a mano una vez.

**Desde el repositorio** (desarrollo):

1. `./tools/publicar.ps1` genera `dist/` (agente autocontenido, Lambda, modelo de Alexa y APK).
2. `./tools/instalar.ps1` lo copia a `%LOCALAPPDATA%\Programs\ModoSofa`, lo registra para arrancar
   con Windows y lo inicia. Sirve también para actualizar: para la instancia en marcha y la
   sustituye (si estaba en modo sofá, la nueva versión lo recupera al arrancar).
   Aparece un sofá en la bandeja del sistema.
3. Para que el móvil llegue por la Wi-Fi de casa: ejecuta `tools/permitir-firewall.ps1` (pide
   permisos de administrador una sola vez; abre el puerto 5790 solo en redes privadas).

> AlexaController usa el puerto 5780 y ModoSofá el 5790, así que pueden convivir. Si vienes de
> AlexaController, quita su tarea programada («Iniciar AlexaController») y su túnel ngrok cuando
> ModoSofá funcione.

## 2. Ajustar la configuración

La configuración está en `%APPDATA%\CapicuaSoft\ModoSofa\config.json` (bandeja → *Abrir carpeta de
configuración*, o desde el móvil en **Ajustes**, que reinicia el agente al guardar).

La tele se reconoce sola (ver [La tele](#6-la-tele)); lo demás, según tus programas:

| Clave | Qué poner |
|---|---|
| `Ventanas.CerrarProcesos` | Programas de trabajo que se cierran al entrar (nombre del proceso sin `.exe`) |
| `Energia.PlanSofa` | GUID de un plan de energía (`powercfg /list`), o vacío para no tocarlo |
| `Audio.VolumenInicialSofa` | 0-100, o -1 para no tocar el volumen |
| `Tele.EsperaImagenS` | Segundos que se espera a que la tele muestre la entrada HDMI del PC (90) |
| `Lanzadores.Principal` | Qué se abre al entrar: `Steam` (Big Picture, por defecto), `Playnite` (pantalla completa) o `EsDe` |
| `Lanzadores.PlayniteExe` | Ruta de Playnite; vacío la busca sola (la instancia abierta, `%LOCALAPPDATA%\Playnite`, `C:\Games\Playnite`) |
| `Lanzadores.SteamEnSegundoPlano` | Con Playnite, abrir también Steam minimizado para que sus juegos arranquen sin esperar a Steam (`true`) |
| `Lanzadores.CerrarPlayniteAlSalir` | Cerrar Playnite al volver a trabajar (`true`); si estaba abierto en escritorio al entrar, se vuelve a abrir en escritorio |
| `Mando.AyudaJuegos` | Lo que muestra «Dentro de los juegos» en la pestaña Mando del menú: `[{ "Donde": "Dolphin (Wii)", "Botones": "L3", "Que": "Cambia la orientación del mando" }]` (`"Mantener": true` si hay que mantenerlos) |
| `Lanzadores.PantallaEspera` | `false` para no mostrar la pantalla de espera al entrar |

Por defecto entra en modo sofá al detectar la tele y vuelve al trabajo al desenchufarla
(`Tele.EntrarAlConectar` y `Tele.SalirAlDesconectar`). Comprueba en el móvil (**Ajustes → Tele**)
que la pantalla reconocida es la tele y no uno de tus monitores.

Los programas de `Ventanas.CerrarProcesos` se relanzan al volver (`Ventanas.RelanzarAlSalir`). Si
alguno estaba solo en el área de notificaciones, se relanza sin abrir su ventana.

## 3. El móvil

1. Bandeja → **Vincular móvil…** y escanea el QR con la cámara (misma Wi-Fi).
2. En Chrome: menú → **Añadir a pantalla de inicio**.

Por HTTP en la red local Chrome crea un acceso directo; para que se instale como app completa
(sin barra del navegador y con caché sin conexión) hace falta HTTPS, que da Tailscale (sección 4).

### App Android (opcional, para encender el PC)

La PWA no puede encender el PC apagado. La app de `android/` es la misma web dentro de un
envoltorio que sí envía el paquete Wake-on-LAN.

1. Compila: `cd android; ./gradlew assembleRelease` → `app/build/outputs/apk/release/app-release.apk`
   (`tools/publicar.ps1` lo copia a `dist/modosofa.apk`). Necesita el SDK en
   `%LOCALAPPDATA%\Android\Sdk` y `JAVA_HOME` apuntando al JBR de Android Studio. Se firma con
   `C:\Proyectos\Claves\CapicuaSoft.jks` si `android/local.properties` trae `KEYSTORE_PATH`,
   `KEYSTORE_PASSWORD`, `KEY_ALIAS` y `KEY_PASSWORD`. Lo normal es descargar el APK del release.
   La app es `com.capicuasoft.modosofa`: si tenías una versión anterior a la 1.0.0 (otro
   identificador y otra firma), desinstálala antes.
2. En la app, **Ajustes** → **Escanear QR** (el de bandeja → *Vincular móvil…*) o pega el enlace
   (*Copiar enlace*).
3. La MAC del PC se guarda sola la primera vez que conecta.
4. En el PC: activa *Wake on LAN* en la BIOS y, en el Administrador de dispositivos → adaptador
   Ethernet → *Administración de energía*, «Permitir que este dispositivo reactive el equipo».
   Wake-on-LAN funciona por cable; por Wi-Fi casi nunca.

## 4. Tailscale (acceso fuera de casa y HTTPS)

1. Instala Tailscale en el PC y en el móvil con la misma cuenta.
2. En el PC, en una consola:
   ```
   tailscale serve --bg 5790
   ```
   El panel queda en `https://<nombre-del-pc>.<tu-tailnet>.ts.net/`, solo accesible desde tus
   dispositivos. Abre esa dirección en el móvil con `#t=<token>` al final (el token está en el
   enlace del QR) e instálala como app.

## 5. Alexa

Alexa necesita llegar al PC desde internet. Se expone **solo** `/api/alexa`, por otro puerto, con
su propio token:

1. Instala Tailscale en el PC (`winget install Tailscale.Tailscale`) e inicia sesión.
2. En el PC:
   ```
   tailscale funnel --bg --https=8443 --set-path /alexa http://127.0.0.1:5790/api/alexa
   ```
   Si Funnel no está activado en la tailnet, el comando da un enlace para activarlo (y con él
   HTTPS y MagicDNS) y sigue solo al aceptarlo. `--bg` lo deja configurado de forma permanente.
   Comprueba con `tailscale funnel status` que la URL pública es
   `https://<nombre-del-pc>.<tu-tailnet>.ts.net:8443/alexa`. La primera petición tarda unos
   segundos mientras Tailscale saca el certificado. Sin token debe responder 401, y cualquier
   otra ruta, 404.
3. **AWS Lambda** (Python 3.13), en Irlanda (`eu-west-1`) para España o en Virginia
   (`us-east-1`) para México (cualquier región funciona; la recomendada solo ahorra latencia):
   crea la función desde cero, sube `dist/lambda-modosofa.zip` (*Código → Actualizar → Archivo
   .zip*) y pon:
   - `MODOSOFA_URL` = la URL pública del paso anterior
   - `MODOSOFA_TOKEN` = bandeja → **Copiar token de Alexa**
   - Tiempo de espera de la función (*Configuración general*): 8 s.
4. **Alexa Developer Console**: *Create Skill* → nombre, idioma **del Echo** (un skill solo
   responde en el idioma del dispositivo: `es-ES` España, `es-MX` México, `es-US` Estados
   Unidos) → *Other* → *Custom* → *Provision your own* → *Start from Scratch*. En *JSON Editor*
   pega `alexa/modelo/<idioma>.json`, *Save* y *Build skill* (confirma el diálogo). Para servir
   los tres españoles: *Language Settings* → *Sync Locales* con los otros dos marcados → *Save*
   → *Build skill*. Para los Echo con pantalla: *Interfaces* → **Alexa Presentation Language**
   activado → *Save* → *Build skill* (la Lambda dibuja el sofá con una insignia según el
   resultado; sin esta interfaz, Alexa rechazaría la respuesta).
5. En la Lambda, *Agregar desencadenador* → *Alexa* → *Kit de habilidades de Alexa* con el ID del
   skill. Después, en el skill, *Endpoint* → *AWS Lambda ARN*: **borra** el ARN de plantilla que
   trae *Default Region*, pega el de la Lambda y *Save*.
6. *Test* → *Development* y en el simulador «abre modo sofá»: si contesta «Modo sofá listo», la
   respuesta viene del PC. Con el Echo: «Alexa, abre modo sofá» o «Alexa, pide a modo sofá que
   cierre el juego».

**Con Alexa+** (la Alexa nueva: «Pídele a Alexa» en la app), Alexa no busca el skill por su
nombre exacto: interpreta la frase y puede mandarla a *Casa inteligente*. Si contesta «el
dispositivo X está fuera de línea», di **«Alexa, abre la skill modo sofá»** y revisa en la
app los dispositivos, grupos y **ambientes** con nombres parecidos: un ambiente «Noche» se quedaba
con la orden. El simulador de la consola usa la Alexa clásica y no tiene este problema.

Apagar, reiniciar y suspender piden confirmación («¿Seguro…?» → «sí»).

## 6. La tele

**No hace falta configurar nada**: con los valores por defecto (`Auto`), ModoSofá averigua solo
qué tele es, dónde está y en qué entrada está el PC, y lo recuerda en
`%APPDATA%\CapicuaSoft\ModoSofa\tele.json`:

| Qué | Cómo lo averigua |
|---|---|
| **Dónde está en la red** (`Tele.LgIp`) | Al arrancar prueba los equipos de la red de casa en los puertos de cada marca y le pregunta su modelo (1-3 s). Si después cambia de IP, la vuelve a buscar. También se apunta su MAC para despertarla |
| **Qué tipo es** (`Tele.LgTipo`) | Lo que contestó al buscarla: `Roku`, `NetCast` o `WebOs` |
| **Qué pantalla es** (`Tele.NombrePantalla`) | La que se llama como la tele de la red (la Hisense dice `QLED-Series-65` por red y `QLEDSeries65` por HDMI) o es de su fabricante (`HEC` = Hisense, `GSM` = LG…). Sin tele en la red, la única que se llama «… TV» |
| **El sonido** (`Audio.DispositivoSofa`) | La salida que se llama como su pantalla (`QLEDSeries65 (NVIDIA…)`) |
| **La entrada del PC** (`Tele.LgEntrada`, Roku) | La primera vez, la entrada a la que llamaste «Computadora», «PC» u «Ordenador» en la tele; después, en la que se vio la imagen del PC |

En el móvil, **Ajustes → Tele** muestra lo que ha averiguado, permite elegir otra pantalla
(«Es la tele») y buscar la tele de nuevo. Lo que escribas a mano en `config.json` manda sobre lo
automático.

ModoSofá sabe controlar por red las teles LG y las Roku (las opciones conservan el prefijo `Lg`
de cuando solo había LG, pero valen para todas):

| Tipo | Teles | Qué hace |
|---|---|---|
| `WebOs` | 2014 en adelante | Encender (Wake-on-LAN), cambiar a la entrada HDMI y apagar |
| `NetCast` | Anteriores, p. ej. la 50LB5830 | Solo apagar: no se pueden encender por red |
| `Roku` | Hisense, TCL… con Roku TV, p. ej. la Hisense 65" QLED-Series-65 | Encender, cambiar a la entrada HDMI y apagar |

Para no controlarla por red: `"Tele": { "ControlarLg": false }`. Para no tocar el audio:
`"Audio": { "DispositivoSofa": "" }`.

### Roku

En la tele (botón Inicio → **Configuración**):

- *Sistema → Configuración avanzada del sistema → Control por aplicaciones móviles →*
  **Acceso a la red: Predeterminado** (o Permisivo).
- *Sistema → Energía →* **Inicio rápido de TV** activado.
- Opcional: ponle a la entrada del PC un nombre como «Computadora» (*Configuración → Entradas de
  TV →* la entrada del PC *→ Cambiar nombre*) para que ModoSofá la sepa desde la primera vez.

No hace falta vincularla. Tras un rato apagada, la Roku apaga también la red: ModoSofá la
despierta con Wake-on-LAN (que además la enciende) antes de mandarle órdenes.

### webOS

1. En la tele: *Configuración → General → Dispositivos → Ajustes TV* → **Encender con
   Wi-Fi/LAN** (o «LG Connect Apps», según el modelo).
2. Con webOS la entrada no se averigua: escríbela, p. ej. `"Tele": { "LgEntrada": "HDMI_1" }`.
3. La primera orden (p. ej. **Encender tele** desde el móvil) hace que la tele pida permiso:
   acéptalo con su mando. La clave se guarda y no vuelve a preguntar.

### NetCast

1. Con la tele encendida (apagada no atiende la red, así que no se puede encender desde el PC),
   en el móvil → tarjeta **Tele** → **Mostrar código en la tele**, escribe el código que aparece y
   pulsa **Vincular**. Se guarda en `secretos.json`.
2. Conviene `"Tele": { "EncenderAlEntrar": false }`.

Al volver a trabajar la tele se apaga unos 8 s después de la orden.

### A mano

Si prefieres fijarlo todo (p. ej. si hay dos teles en casa):

```json
"Tele": {
  "NombrePantalla": "QLEDSeries65",
  "LgTipo": "Roku",
  "LgIp": "192.168.1.50",
  "LgMac": "C4:8A:CE:10:87:7C",
  "LgEntrada": "HDMI_2"
},
"Audio": { "DispositivoSofa": "QLEDSeries65" }
```

## 7. RetroArch

**Combinaciones recomendadas** (en RetroArch: *Ajustes → Entrada → Teclas rápidas*):
*Combinación para mostrar el menú* = **Mantener Start (2 segundos)** y *Combinación para salir* =
**Ninguna**. Las de serie usan Select (= Back), que es el botón del menú de ModoSofá; para salir
de un juego se usa «Cerrar juego» de ModoSofá, que guarda la partida.

ModoSofá cierra y pausa RetroArch con sus comandos de red, para que se guarden la SRAM y el
estado automático. Ya está activado en
`C:\Games\EmulationStation\Emulators\RetroArch-Win64\retroarch.cfg`
(`network_cmd_enable = "true"`, puerto 55355); la copia original es
`retroarch.cfg.antes-de-modosofa.bak`.

Ojo: RetroArch reescribe su configuración al salir (`config_save_on_exit`). Si lo cambias desde
su menú, comprueba que siga activado en *Ajustes → Red → Comandos de red*.
