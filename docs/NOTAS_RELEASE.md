**ModoSofá 1.1.0**: Playnite como lanzador, ayuda en el menú de la tele y Alexa con pantalla.

> Si tienes la 1.0.x en el PC, **se actualiza sola** en modo trabajo (una vez al día, o al
> arrancar). Si Windows tiene **Smart App Control** activado, bloquea el instalador (no está
> firmado) y la actualización no se instala: el error es «Una directiva de Control de
> aplicaciones bloqueó este archivo».

## Añadido

- **Playnite como lanzador.** En la configuración, `"Lanzadores": { "Principal": "Playnite" }`
  (también `Steam`, el de siempre, o `EsDe`). Al entrar en modo sofá se abre Playnite a pantalla
  completa y, a la vez, Steam minimizado en la bandeja, para que los juegos de Steam que lances
  desde Playnite no esperen a que arranque Steam. Si Playnite estaba abierto en escritorio, se
  cierra y se abre a pantalla completa; al volver a trabajar se cierra (con su cierre ordenado)
  y, si estaba en escritorio, se vuelve a abrir así. «Cerrar juego» vuelve a Playnite, y
  Playnite no cuenta como juego aunque esté en `C:\Games`.
- **Pestañas en el menú de la tele.** Con **LB / RB**: la de siempre, una con la ayuda del mando
  (abrir el menú, los atajos configurados y los botones de cada juego o emulador, que se
  escriben en `"Mando": { "AyudaJuegos": [...] }`) y otra con las órdenes de Alexa.
- **Alexa en los Echo con pantalla** (Show, Hub, Spot, Fire TV): el sofá de ModoSofá con una
  insignia según la respuesta (al abrir, al pedir confirmación, orden hecha o PC sin respuesta)
  y el texto debajo. Se dibuja dentro de la respuesta, sin depender de ninguna web.
- **Alexa en español de México y de Estados Unidos**, además del de España, y la orden
  «abre Playnite».

## Si usas Alexa

Hay que actualizar dos cosas (pasos en
[`docs/INSTALACION.md`](https://github.com/CapicuaSoft/ModoSofa/blob/main/docs/INSTALACION.md)):

1. **La Lambda:** sube `lambda-modosofa-1.1.0.zip` (trae las pantallas).
2. **El skill:** pega el modelo de tu idioma en el *JSON Editor* (trae «abre Playnite»), activa
   la interfaz *Alexa Presentation Language* y vuelve a compilar.

Con la Alexa nueva (Alexa+), si contesta que «el dispositivo… está fuera de línea», di
«Alexa, abre **la skill** modo sofá».

## Descargas

| Archivo | Qué es | Dónde va |
|---|---|---|
| `ModoSofa-Setup-1.1.0.exe` | **Instalador** (recomendado) | El PC |
| `ModoSofa-1.1.0-win-x64-portable.zip` | La misma aplicación sin instalador | El PC |
| `modosofa-1.1.0.apk` | App Android firmada (panel + encender el PC) | El móvil |
| `lambda-modosofa-1.1.0.zip` | Función de AWS Lambda (Python 3.13) | AWS |
| `modelo-alexa-es-ES-1.1.0.json` | Modelo de interacción del skill (España) | Alexa Developer Console |
| `modelo-alexa-es-MX-1.1.0.json` | Modelo de interacción del skill (México) | Alexa Developer Console |
| `modelo-alexa-es-US-1.1.0.json` | Modelo de interacción del skill (Estados Unidos) | Alexa Developer Console |
| `SHA256SUMS.txt` | Sumas de comprobación (las usa la autoactualización) | — |

La instalación paso a paso está en
[`docs/INSTALACION.md`](https://github.com/CapicuaSoft/ModoSofa/blob/main/docs/INSTALACION.md).

ModoSofá es gratuito. Si te resulta útil, puedes [invitarme a un café](https://paypal.me/jbautistamartin).
Es completamente opcional.
