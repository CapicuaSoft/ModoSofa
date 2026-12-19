# Registro de cambios

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versionado según
[SemVer](https://semver.org/lang/es/).

Las notas largas de cada release (artefactos e instalación) están en
[`docs/NOTAS_RELEASE.md`](docs/NOTAS_RELEASE.md), que es lo que `release.ps1` publica en GitHub.

## [No publicado]

## [1.2.2] - 2026-12-18

### Corregido

- **«Apagar tele» con la tele ya apagada** (sin red) ya no es un error: se anota que ya estaba
  apagada. Pasaba al volver al trabajo tras apagar la tele con su mando.
- **Consultas de pantallas pasajeras** (sesión bloqueada, escritorio remoto, pantallas
  cambiando o apagándose) ya no llenan el log de avisos con su traza: se anota una vez y se
  reintenta.

## [1.2.1] - 2026-12-18

### Añadido

- **La tele se reconoce sola**, sin tocar la configuración. Con `Auto` (el valor por defecto en
  `Tele.NombrePantalla`, `Tele.LgIp`, `Tele.LgEntrada` y `Audio.DispositivoSofa`), ModoSofá busca
  la tele en la red (puertos de Roku, LG NetCast y LG webOS, confirmando con su API), se apunta
  su IP, tipo y MAC, reconoce cuál de las pantallas es (por su modelo, su fabricante o por
  llamarse «… TV»), saca el sonido por la salida del mismo nombre y, en Roku, aprende en qué
  entrada está el PC. Lo recuerda en `tele.json` y, si la tele cambia de IP, la vuelve a buscar.
- **Tarjeta «Tele» en el móvil** (Ajustes): lo que se ha reconocido, las pantallas conectadas con
  un botón «Es la tele» para elegir otra, «Buscar la tele en la red» y «Reconocer la pantalla
  sola».

### Cambiado

- Valores por defecto de una instalación nueva: todo en `Auto` y `Tele.ControlarLg` activado.
  Las configuraciones existentes conservan lo que tengan escrito.

### Corregido

- **Encender una Roku que lleva rato apagada:** tras un tiempo en reposo apaga también la red y
  no atendía la orden. Ahora se despierta antes con Wake-on-LAN (la MAC se apunta al encontrarla;
  `Tele.LgMac` ya no hace falta).

## [1.2.0] - 2026-12-18

### Añadido

- **Teles Roku** (Hisense, TCL…): `Tele.LgTipo = "Roku"` enciende la tele, cambia a la entrada
  del PC (`LgEntrada`, p. ej. `HDMI_2`) y la apaga al volver a trabajar, por ECP (puerto 8060),
  sin vincular. `Auto` también las reconoce. La tarjeta «Tele» del móvil muestra el modelo y si
  está encendida. Probado con la Hisense 65" QLED-Series-65.

### Cambiado

- `TeleLg` pasa a llamarse `ControlTele`. Las opciones `Tele.Lg*` conservan el nombre.

## [1.1.0] - 2026-11-30

### Añadido

- **Playnite como lanzador** (`Lanzadores.Principal`: `Steam`, `Playnite` o `EsDe`). Con Playnite,
  al entrar se arranca Steam minimizado en la bandeja (para que los juegos de Steam que lance
  Playnite no esperen a Steam) y Playnite a pantalla completa (la pantalla de espera aguanta
  hasta 3 minutos: en frío tarda casi dos). Si Playnite estaba abierto en escritorio, se cierra
  y se abre a pantalla completa, y al volver a trabajar se vuelve a abrir en escritorio; si no,
  se cierra con su cierre ordenado. «Cerrar juego» vuelve a Playnite, el
  guardián no lo aparta y no se toma por un juego aunque esté en `C:\Games`. Orden de Alexa
  «abre Playnite» (hay que subir el modelo nuevo al skill y compilarlo).
- **Pestañas en el menú de la tele** (LB / RB): la de siempre, una con los botones del mando
  (los de ModoSofá, los atajos configurados y los de los juegos, que se escriben en
  `Mando.AyudaJuegos`) y otra con las órdenes de Alexa.
- **Pantalla en los Echo con pantalla** (Show, Hub, Spot, Fire TV): el sofá de ModoSofá con una
  insignia según la respuesta (sin insignia al abrir, «?» ámbar al pedir confirmación, ✓ verde
  al hacer la orden, ✕ roja si el PC no contesta) y el texto de Alexa debajo. Se dibuja con
  gráficos vectoriales dentro de la respuesta: no depende de ninguna web y funciona con el PC
  apagado. Hay que activar la interfaz «Alexa Presentation Language» en el skill.
- **Modelos de Alexa en español de México y de Estados Unidos** (`alexa/modelo/es-MX.json` y
  `es-US.json`): el de España con frases de allí («apaga la computadora», «la compu»). Un skill
  solo responde en el idioma del Echo; con *Sync Locales* el skill sirve los tres a la vez.

## [1.0.1] - 2026-11-23

### Cambiado

- **OpenBOR se trata como RetroArch:** ES-DE lo lanza a través de `LanzarOpenBor.exe`, y antes,
  por estar bajo `C:\Games`, contaba como juego de Steam: «Cerrar juego» pedía confirmación y
  volvía a Steam. Ahora no se minimiza, se cierra sin preguntar y vuelve a ES-DE. Otros
  emuladores se añaden en `Lanzadores.EmuladoresEsDe` (por defecto `OpenBOR` y `LanzarOpenBor`).

## [1.0.0] - 2026-11-23

Primera versión estable, probada en el equipo real con la tele LG. Incluye lo de la 0.2.0, que no
llegó a publicarse. **Desde la 0.1.0 hay que instalarla a mano una vez** (la 0.1.0 solo sabía
avisar); a partir de aquí se actualiza sola.

### Añadido

- **Tele LG NetCast** (anteriores a webOS, p. ej. la 50LB5830): vinculación con el código que
  muestra la tele (tarjeta «Tele» en el móvil) y apagado al volver a trabajar. Estas teles no se
  pueden encender por red. `Tele.LgTipo`: `Auto`, `WebOs` o `NetCast`.
- **Espera a la entrada HDMI:** si enchufas el cable y después enciendes la tele, ModoSofá
  reintenta pasar la imagen durante `Tele.EsperaImagenS` (90 s) mientras buscas su entrada.
- **Escanear QR en la app Android** para vincularla (con el escáner de Google Play Services, sin
  permiso de cámara).
- **Pantalla de espera al entrar en modo sofá:** mientras se cambia a la tele y arranca Steam
  (que tarda), la pantalla muestra «Entrando en modo sofá» con el paso en curso y los segundos
  que lleva. Se cierra sola cuando aparece Big Picture (o ES-DE). No le quita el foco a nada, y
  un clic la cierra. Se desactiva con `"Lanzadores": { "PantallaEspera": false }`.

### Cambiado

- **Marca CapicuaSoft:** los datos pasan a `%APPDATA%\CapicuaSoft\ModoSofa` y
  `%LOCALAPPDATA%\CapicuaSoft\ModoSofa`; se mueven solos al arrancar, conservando configuración,
  vinculaciones y logs. El ejecutable sigue siendo `ModoSofa.exe`.
- **App Android:** ahora es `com.capicuasoft.modosofa`, firmada con la clave de CapicuaSoft. Si
  tenías instalada una versión anterior, desinstálala antes.
- `tools/permitir-firewall.ps1` quita también las reglas que crea Windows para `modosofa.exe` y RetroArch.
- Iconos en el menú de la bandeja.

### Corregido

- **Al volver a trabajar siempre se recuperan las pantallas**, aunque la entrada fallara antes de
  guardarlas (la tele no aceptaba la imagen): ya no queda un monitor apagado.
- **Teams ya no abre su ventana al volver a trabajar** si al entrar estaba solo en el área de
  notificaciones: se relanza en segundo plano, como al iniciar Windows. Para otros programas
  que estaban en la bandeja, se minimiza su ventana cuando aparece.
- **Sin la tele conectada, el paso del audio ya no espera 20 s** a una salida HDMI que no va a
  aparecer.

## [0.2.0] - 2026-11-22 (no publicada; incluida en la 1.0.0)

### Añadido

- **Autoactualización del PC:** si hay un release nuevo, ModoSofá descarga el instalador, comprueba
  su SHA-256 y lo instala en silencio, solo en modo trabajo (si estás jugando, espera a que
  vuelvas). Conserva la configuración y las vinculaciones. Con
  `"Actualizaciones": { "InstalarSolo": false }` solo avisa.
- **Autoactualización de la app Android:** avisa de la versión nueva, descarga el APK, lo
  verifica con SHA-256 y Android pide confirmar la instalación.
- **«Acerca de»** en el PC (menú de la bandeja), en Ajustes del móvil y en la app Android:
  versión, estado de la actualización con «Buscar ahora» y «Actualizar ahora», enlace al
  proyecto, licencia e **«Invitar a un café»**, que también está en el menú de la bandeja.

### Cambiado

- **Mando:** el menú se abre **manteniendo `Back` 2 segundos** (`Back + Start` lo usa Steam) y ya
  no hay atajos directos: todo está en el menú.
- **El menú toma el foco** y lo devuelve al cerrarse: queda por encima de ES-DE y el juego no
  recibe las pulsaciones mientras está abierto.
- **«Cerrar juego» cierra lo que tienes delante:** RetroArch (vuelve a ES-DE), ES-DE (vuelve a
  Steam) o un juego de Steam, este último con confirmación.
- Cabecera de licencia LGPL-2.1 en todos los ficheros de código, y secciones de licencia y
  donaciones en el README.
- El instalador, en una actualización silenciosa, no repite las tareas que piden administrador
  (firewall, RetroArch, inicio de sesión automático).

### Corregido

- El sonido no pasaba a la tele: su salida de audio aparece unos segundos después que la imagen.
- Al volver al trabajo quedaba apagado el monitor que se quitó para enchufar la tele.
- Con Steam abierto, el menú del mando se abría y se cerraba a la vez (Steam duplica el mando).
- El guardián de foco apartaba ventanas mientras se volvía al modo trabajo.
- El editor de configuración del móvil mostraba `[object Object]`.

### Nota

- La 0.1.0 solo **avisa** de la versión nueva: hay que instalar la 0.2.0 a mano una vez. A partir
  de ahí, las actualizaciones son automáticas.

## [0.1.0] - 2026-11-22

Primera versión. Sucede a [AlexaController](https://github.com/jbautistamartin/AlexaController).

### Añadido

- **Modo sofá automático:** al enchufar la tele, pantalla única, audio por la tele, programas de
  trabajo cerrados (y reabiertos al salir), el resto de ventanas minimizadas, sin suspensión y
  Steam en Big Picture. Al desenchufarla, todo vuelve a su sitio. Si el PC se cuelga a mitad, se
  deshace al arrancar.
- **Mando:** `Back + Start` mantenido abre un menú en la tele; `Back + Start + botón` son atajos
  (cerrar juego, enfocar, volumen).
- **Guardián de foco:** aparta las ventanas de trabajo que se pongan delante del juego.
- **RetroArch:** se cierra y se pausa por sus comandos de red, sin perder partidas.
- **Móvil:** panel web instalable con estado y log en vivo, vinculado por QR; app Android con
  encendido del PC por Wake-on-LAN.
- **Alexa:** Lambda genérica y modelo de interacción en español; apagar, reiniciar y suspender
  piden confirmación. Pensado para Tailscale Funnel en lugar de ngrok.
- **Tele LG webOS:** encender, cambiar de entrada y apagar.
- **Instalador** sin permisos de administrador, con inicio con Windows, regla de firewall,
  activación de RetroArch e inicio de sesión automático opcionales.
- **Aviso de versión nueva** en la bandeja y en el móvil.
