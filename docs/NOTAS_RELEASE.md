**ModoSofá 1.2.0**: teles Roku (Hisense, TCL…).

> Si tienes la 1.1.x en el PC, **se actualiza sola** en modo trabajo (una vez al día, o al
> arrancar). Si Windows tiene **Smart App Control** activado, bloquea el instalador (no está
> firmado) y la actualización no se instala: el error es «Una directiva de Control de
> aplicaciones bloqueó este archivo».

## Añadido

- **Teles Roku** (Hisense, TCL… con Roku TV). ModoSofá las enciende al entrar en modo sofá, las
  pone en la entrada HDMI del PC y las apaga al volver a trabajar. También «Encender tele» y
  «Apagar tele» desde el móvil y Alexa. No hace falta vincularlas. Probado con la Hisense 65"
  QLED-Series-65.

## Si tienes una tele Roku

1. En la tele (botón Inicio → **Configuración**):
   - *Sistema → Configuración avanzada del sistema → Control por aplicaciones móviles →*
     **Acceso a la red: Predeterminado** (o Permisivo).
   - *Sistema → Energía →* **Inicio rápido de TV** activado, para poder encenderla desde el PC.
2. En `config.json`, con la IP de la tele (*Configuración → Red → Acerca de*) y el nombre que
   anuncia por HDMI (el móvil → Ajustes → **Diagnóstico**; la Hisense anuncia `QLEDSeries65`):
   ```json
   "Tele": {
     "NombrePantalla": "QLEDSeries65",
     "ControlarLg": true,
     "LgTipo": "Roku",
     "LgIp": "192.168.1.50",
     "LgEntrada": "HDMI_2"
   },
   "Audio": { "DispositivoSofa": "QLEDSeries65" }
   ```
   Las opciones conservan el prefijo `Lg` de cuando solo había teles LG, pero valen para todas.

Más detalles en
[`docs/INSTALACION.md`](https://github.com/CapicuaSoft/ModoSofa/blob/main/docs/INSTALACION.md#6-la-tele).
Con una LG no hay que cambiar nada.

## Descargas

| Archivo | Qué es | Dónde va |
|---|---|---|
| `ModoSofa-Setup-1.2.0.exe` | **Instalador** (recomendado) | El PC |
| `ModoSofa-1.2.0-win-x64-portable.zip` | La misma aplicación sin instalador | El PC |
| `modosofa-1.2.0.apk` | App Android firmada (panel + encender el PC) | El móvil |
| `lambda-modosofa-1.2.0.zip` | Función de AWS Lambda (Python 3.13); sin cambios desde la 1.1.0 | AWS |
| `modelo-alexa-es-ES-1.2.0.json` | Modelo de interacción del skill (España); sin cambios | Alexa Developer Console |
| `modelo-alexa-es-MX-1.2.0.json` | Modelo de interacción del skill (México); sin cambios | Alexa Developer Console |
| `modelo-alexa-es-US-1.2.0.json` | Modelo de interacción del skill (Estados Unidos); sin cambios | Alexa Developer Console |
| `SHA256SUMS.txt` | Sumas de comprobación (las usa la autoactualización) | — |

ModoSofá es gratuito. Si te resulta útil, puedes [invitarme a un café](https://paypal.me/jbautistamartin).
Es completamente opcional.
