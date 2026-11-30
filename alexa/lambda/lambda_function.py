# ModoSofá (CapicuaSoft) - Convierte el PC de trabajo en una consola de salón.
# Copyright (C) 2026  José Luis Bautista Martín
#
# This library is free software; you can redistribute it and/or
# modify it under the terms of the GNU Lesser General Public
# License as published by the Free Software Foundation; either
# version 2.1 of the License, or (at your option) any later version.
#
# This library is distributed in the hope that it will be useful,
# but WITHOUT ANY WARRANTY; without even the implied warranty of
# MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
# Lesser General Public License for more details.
#
# You should have received a copy of the GNU Lesser General Public
# License along with this library; if not, write to the Free Software
# Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA

"""Skill de Alexa de ModoSofá: reenvía el intent al PC y dice lo que el PC responda.

Toda la lógica (qué acción ejecuta cada intent, qué decir, qué pedir confirmar) vive en el agente
(`PuenteAlexa.cs`). Esta función no hay que tocarla para añadir órdenes nuevas.

Variables de entorno:
  MODOSOFA_URL    URL pública del PC por Tailscale Funnel, sin barra final
                  (p. ej. https://mi-pc.tailnet-xxxx.ts.net:8443/alexa)
  MODOSOFA_TOKEN  Token de Alexa (icono de la bandeja → «Copiar token de Alexa»)

En los Echo con pantalla se muestra el sofá de ModoSofá con una insignia según el resultado. Se
dibuja con gráficos vectoriales dentro de la respuesta (APL/AVG): no depende de ninguna web y se ve
también cuando el PC está apagado. El skill necesita la interfaz «Alexa Presentation Language».
"""

import json
import os
import urllib.error
import urllib.request

URL = os.environ.get("MODOSOFA_URL", "").rstrip("/")
TOKEN = os.environ.get("MODOSOFA_TOKEN", "")
TIEMPO_MAXIMO = 6  # Alexa corta a los 8 s

INTERFAZ_APL = "Alexa.Presentation.APL"

# Colores de la web del agente (wwwroot/app.css).
FONDO = "#14161f"
TEXTO = "#eceef6"
VIOLETA = "#7c6cf2"

# El sofá del icono (tools/generar-iconos.ps1), en una rejilla de 32×32.
SOFA = "M9,9h14v8h-14z M5,14h5v9h-5z M22,14h5v9h-5z M9,18h14v5h-14z M7,23h3v3h-3z M22,23h3v3h-3z"
CIRCULO_INSIGNIA = "M20.5,7a5.5,5.5 0 1,0 11,0a5.5,5.5 0 1,0 -11,0z"

# Estado → (color del sofá, color de la insignia, trazo blanco dentro de la insignia).
ESTADOS = {
    "inicio": (VIOLETA, None, None),
    "pregunta": (VIOLETA, "#f0b44c", "M24.4,5.4a1.7,1.7 0 1,1 2.3,1.6c-0.5,0.2 -0.7,0.6 -0.7,1.1 M26,10.1v0.05"),
    "hecho": (VIOLETA, "#2fbf8f", "M23.4,7.1l1.9,1.9l3.4,-3.6"),
    "error": ("#5b5675", "#ef5d6c", "M24,5l4,4 M28,5l-4,4"),
}


def lambda_handler(event, context):
    peticion = event["request"]
    sesion = event.get("session") or {}
    atributos = sesion.get("attributes") or {}
    pantalla = tiene_pantalla(event)

    if peticion["type"] == "SessionEndedRequest":
        return {"version": "1.0", "response": {}}

    intent = "LaunchRequest" if peticion["type"] == "LaunchRequest" else peticion["intent"]["name"]

    try:
        respuesta = consultar_pc(intent, atributos.get("pendiente"))
    except urllib.error.HTTPError as e:
        texto = "El equipo ha rechazado la orden." if e.code == 401 else "El equipo ha dado un error."
        return responder(texto, True, None, pantalla, "error")
    except Exception:
        return responder("No consigo hablar con el equipo. ¿Está encendido?", True, None, pantalla, "error")

    pendiente = respuesta.get("pendiente")
    if pendiente:
        estado = "pregunta"  # «¿Seguro que apago el equipo?»
    elif respuesta["terminar"]:
        estado = "hecho"
    else:
        estado = "inicio"  # bienvenida o ayuda: la conversación sigue
    return responder(respuesta["habla"], respuesta["terminar"], pendiente, pantalla, estado)


def tiene_pantalla(event):
    """True si el dispositivo que habla sabe pintar APL (Echo Show, Echo Hub, Fire TV…)."""
    dispositivo = ((event.get("context") or {}).get("System") or {}).get("device") or {}
    return INTERFAZ_APL in (dispositivo.get("supportedInterfaces") or {})


def consultar_pc(intent, pendiente):
    datos = json.dumps({"intent": intent, "pendiente": pendiente}).encode("utf-8")
    req = urllib.request.Request(
        URL,
        data=datos,
        method="POST",
        headers={"Content-Type": "application/json", "Authorization": f"Bearer {TOKEN}"},
    )
    with urllib.request.urlopen(req, timeout=TIEMPO_MAXIMO) as r:
        return json.loads(r.read().decode("utf-8"))


def responder(texto, terminar, pendiente, pantalla=False, estado="inicio"):
    respuesta = {
        "outputSpeech": {"type": "PlainText", "text": texto},
        "shouldEndSession": terminar,
    }
    if not terminar:
        respuesta["reprompt"] = {"outputSpeech": {"type": "PlainText", "text": "¿Sí o no?" if pendiente else "¿Qué hago?"}}
    if pantalla:
        respuesta["directives"] = [directiva_pantalla(texto, estado)]
    return {
        "version": "1.0",
        "sessionAttributes": {"pendiente": pendiente} if pendiente else {},
        "response": respuesta,
    }


def directiva_pantalla(texto, estado):
    """El sofá de ModoSofá con la insignia del estado y, debajo, lo que dice Alexa."""
    color_sofa, color_insignia, trazo = ESTADOS[estado]
    dibujo = [{"type": "path", "pathData": SOFA, "fill": color_sofa}]
    if color_insignia:
        dibujo += [
            {"type": "path", "pathData": CIRCULO_INSIGNIA, "fill": color_insignia, "stroke": FONDO, "strokeWidth": 1.2},
            {
                "type": "path",
                "pathData": trazo,
                "fill": "transparent",
                "stroke": "white",
                "strokeWidth": 1.3,
                "strokeLineCap": "round",
                "strokeLineJoin": "round",
            },
        ]
    documento = {
        "type": "APL",
        "version": "1.8",
        "graphics": {
            "sofa": {
                "type": "AVG",
                "version": "1.2",
                "width": 32,
                "height": 32,
                "items": dibujo,
            }
        },
        "mainTemplate": {
            "parameters": ["payload"],
            "items": [
                {
                    "type": "Frame",
                    "width": "100vw",
                    "height": "100vh",
                    "backgroundColor": FONDO,
                    "item": {
                        "type": "Container",
                        "width": "100%",
                        "height": "100%",
                        "alignItems": "center",
                        "justifyContent": "center",
                        "items": [
                            {"type": "VectorGraphic", "source": "sofa", "width": "45vh", "height": "45vh", "scale": "best-fit"},
                            {
                                "type": "Text",
                                "text": "${payload.datos.texto}",
                                "color": TEXTO,
                                "fontSize": "32dp",
                                "textAlign": "center",
                                "maxLines": 4,
                                "width": "85vw",
                                "paddingTop": "16dp",
                            },
                        ],
                    },
                }
            ],
        },
    }
    return {
        "type": "Alexa.Presentation.APL.RenderDocument",
        "token": "modosofa",
        "document": documento,
        "datasources": {"datos": {"texto": texto, "estado": estado}},
    }
