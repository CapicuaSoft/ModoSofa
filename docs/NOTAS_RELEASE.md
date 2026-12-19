**ModoSofá 1.2.2**: la tele se reconoce sola, y teles Roku (Hisense, TCL…).

> Si tienes una versión anterior en el PC, **se actualiza sola** en modo trabajo (una vez al
> día, o al arrancar). Si Windows tiene **Smart App Control** activado, bloquea el instalador (no está
> firmado) y la actualización no se instala: el error es «Una directiva de Control de
> aplicaciones bloqueó este archivo».

## Añadido

- **La tele se reconoce sola.** Ya no hace falta escribir en `config.json` el nombre de la tele,
  su IP ni su entrada HDMI: ModoSofá la busca en la red de casa, reconoce cuál de las pantallas
  conectadas es, saca el sonido por ella y, en las Roku, aprende en qué entrada está el PC. Si
  la tele cambia de IP, la vuelve a encontrar.
- **Tarjeta «Tele» en el móvil** (Ajustes): muestra lo reconocido y permite elegir otra pantalla
  («Es la tele») o buscar la tele de nuevo.
- **Teles Roku** (Hisense, TCL… con Roku TV). ModoSofá las enciende al entrar en modo sofá, las
  pone en la entrada del PC y las apaga al volver a trabajar. También «Encender tele» y «Apagar
  tele» desde el móvil y Alexa. No hace falta vincularlas. Si lleva rato apagada (entonces la
  Roku apaga también la red), se despierta con Wake-on-LAN. Probado con la Hisense 65"
  QLED-Series-65.

## Corregido

- «Apagar tele» con la tele ya apagada (al volver al trabajo tras apagarla con su mando) ya no
  da error.
- El log ya no se llena de avisos cuando Windows no deja consultar las pantallas un momento
  (sesión bloqueada, escritorio remoto, pantallas apagándose).

## Si actualizas

Tu configuración se respeta: lo que tengas escrito (p. ej. `"NombrePantalla": "LG TV"`) sigue
mandando. Para pasar a lo automático, pon `"Auto"` en `Tele.NombrePantalla`, `Tele.LgIp`,
`Tele.LgEntrada` y `Audio.DispositivoSofa` (o, para la pantalla, el botón «Reconocer la pantalla
sola» del móvil).

## Si tienes una tele Roku

En la tele (botón Inicio → **Configuración**):

- *Sistema → Configuración avanzada del sistema → Control por aplicaciones móviles →*
  **Acceso a la red: Predeterminado** (o Permisivo).
- *Sistema → Energía →* **Inicio rápido de TV** activado.
- Opcional: llama «Computadora» a la entrada del PC (*Configuración → Entradas de TV*) para que
  ModoSofá la sepa desde la primera vez.

Más detalles en
[`docs/INSTALACION.md`](https://github.com/CapicuaSoft/ModoSofa/blob/main/docs/INSTALACION.md#6-la-tele).
Con una LG no hay que cambiar nada.

## Si usas Alexa

La Lambda y los modelos del skill no cambian desde la 1.1.0. Si vienes de la 1.0.x, sube
`lambda-modosofa-1.2.2.zip` y pega el modelo de tu idioma en el *JSON Editor* (pasos en
[`docs/INSTALACION.md`](https://github.com/CapicuaSoft/ModoSofa/blob/main/docs/INSTALACION.md)).

## Descargas

| Archivo | Qué es | Dónde va |
|---|---|---|
| `ModoSofa-Setup-1.2.2.exe` | **Instalador** (recomendado) | El PC |
| `ModoSofa-1.2.2-win-x64-portable.zip` | La misma aplicación sin instalador | El PC |
| `modosofa-1.2.2.apk` | App Android firmada (panel + encender el PC) | El móvil |
| `lambda-modosofa-1.2.2.zip` | Función de AWS Lambda (Python 3.13) | AWS |
| `modelo-alexa-es-ES-1.2.2.json` | Modelo de interacción del skill (España) | Alexa Developer Console |
| `modelo-alexa-es-MX-1.2.2.json` | Modelo de interacción del skill (México) | Alexa Developer Console |
| `modelo-alexa-es-US-1.2.2.json` | Modelo de interacción del skill (Estados Unidos) | Alexa Developer Console |
| `SHA256SUMS.txt` | Sumas de comprobación (las usa la autoactualización) | — |

ModoSofá es gratuito. Si te resulta útil, puedes [invitarme a un café](https://paypal.me/jbautistamartin).
Es completamente opcional.
