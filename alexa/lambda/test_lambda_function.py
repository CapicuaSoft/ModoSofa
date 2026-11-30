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

"""Tests de la Lambda sin red: se sustituye la llamada al PC.

    cd alexa/lambda && python -m unittest -v
"""

import io
import json
import unittest
import urllib.error
from unittest import mock

import lambda_function as l


def evento(tipo="IntentRequest", intent=None, atributos=None, pantalla=False):
    peticion = {"type": tipo}
    if intent:
        peticion["intent"] = {"name": intent}
    interfaces = {"Alexa.Presentation.APL": {"runtime": {"maxVersion": "2024.3"}}} if pantalla else {}
    return {
        "request": peticion,
        "session": {"attributes": atributos or {}},
        "context": {"System": {"device": {"supportedInterfaces": interfaces}}},
    }


def estado_mostrado(respuesta):
    directiva = respuesta["response"]["directives"][0]
    return directiva["datasources"]["datos"]["estado"]


def colores_dibujados(respuesta):
    dibujo = respuesta["response"]["directives"][0]["document"]["graphics"]["sofa"]["items"]
    return [elemento["fill"] for elemento in dibujo]


class RespuestaFalsa(io.BytesIO):
    def __enter__(self):
        return self

    def __exit__(self, *_):
        return False


def pc_responde(datos):
    return mock.patch.object(l.urllib.request, "urlopen", return_value=RespuestaFalsa(json.dumps(datos).encode()))


class LambdaTests(unittest.TestCase):
    def setUp(self):
        parche = mock.patch.object(l, "URL", "https://pc.ejemplo.ts.net:8443/alexa")
        parche.start()
        self.addCleanup(parche.stop)

    def test_sin_url_configurada_no_revienta(self):
        with mock.patch.object(l, "URL", ""):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent"), None)
        self.assertIn("encendido", r["response"]["outputSpeech"]["text"])

    def test_lanzamiento_envia_launchrequest(self):
        with pc_responde({"habla": "Listo", "terminar": False}) as urlopen:
            r = l.lambda_handler(evento("LaunchRequest"), None)
        enviado = json.loads(urlopen.call_args.args[0].data)
        self.assertEqual(enviado, {"intent": "LaunchRequest", "pendiente": None})
        self.assertFalse(r["response"]["shouldEndSession"])
        self.assertIn("reprompt", r["response"])

    def test_envia_el_token_y_la_pendiente(self):
        with mock.patch.object(l, "TOKEN", "secreto"), pc_responde({"habla": "Apagando", "terminar": True}) as urlopen:
            l.lambda_handler(evento(intent="AMAZON.YesIntent", atributos={"pendiente": "equipo.apagar"}), None)
        peticion = urlopen.call_args.args[0]
        self.assertEqual(peticion.get_header("Authorization"), "Bearer secreto")
        self.assertEqual(json.loads(peticion.data)["pendiente"], "equipo.apagar")

    def test_guarda_la_accion_pendiente_en_la_sesion(self):
        with pc_responde({"habla": "¿Seguro?", "terminar": False, "pendiente": "equipo.apagar"}):
            r = l.lambda_handler(evento(intent="ApagarEquipoIntent"), None)
        self.assertEqual(r["sessionAttributes"], {"pendiente": "equipo.apagar"})
        self.assertEqual(r["response"]["outputSpeech"]["text"], "¿Seguro?")

    def test_token_rechazado(self):
        error = urllib.error.HTTPError("u", 401, "no", {}, None)
        with mock.patch.object(l.urllib.request, "urlopen", side_effect=error):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent"), None)
        self.assertIn("rechazado", r["response"]["outputSpeech"]["text"])
        self.assertTrue(r["response"]["shouldEndSession"])

    def test_pc_apagado(self):
        with mock.patch.object(l.urllib.request, "urlopen", side_effect=TimeoutError()):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent"), None)
        self.assertIn("encendido", r["response"]["outputSpeech"]["text"])

    def test_sin_pantalla_no_envia_directivas(self):
        with pc_responde({"habla": "Listo", "terminar": False}):
            r = l.lambda_handler(evento("LaunchRequest"), None)
        self.assertNotIn("directives", r["response"])

    def test_evento_sin_contexto_no_revienta(self):
        with pc_responde({"habla": "Listo", "terminar": False}):
            r = l.lambda_handler({"request": {"type": "LaunchRequest"}}, None)
        self.assertNotIn("directives", r["response"])

    def test_bienvenida_muestra_el_sofa_sin_insignia_y_el_texto(self):
        with pc_responde({"habla": "Modo sofá listo", "terminar": False}):
            r = l.lambda_handler(evento("LaunchRequest", pantalla=True), None)
        directiva = r["response"]["directives"][0]
        self.assertEqual(directiva["type"], "Alexa.Presentation.APL.RenderDocument")
        self.assertEqual(directiva["datasources"]["datos"]["texto"], "Modo sofá listo")
        self.assertEqual(estado_mostrado(r), "inicio")
        self.assertEqual(colores_dibujados(r), [l.VIOLETA])

    def test_orden_hecha_muestra_insignia_verde(self):
        with pc_responde({"habla": "Cerrando el juego", "terminar": True}):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent", pantalla=True), None)
        self.assertEqual(estado_mostrado(r), "hecho")
        self.assertIn("#2fbf8f", colores_dibujados(r))

    def test_pregunta_pendiente_muestra_insignia_de_pregunta(self):
        with pc_responde({"habla": "¿Seguro?", "terminar": False, "pendiente": "equipo.apagar"}):
            r = l.lambda_handler(evento(intent="ApagarEquipoIntent", pantalla=True), None)
        self.assertEqual(estado_mostrado(r), "pregunta")

    def test_pc_apagado_muestra_insignia_de_error(self):
        with mock.patch.object(l.urllib.request, "urlopen", side_effect=TimeoutError()):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent", pantalla=True), None)
        self.assertEqual(estado_mostrado(r), "error")
        self.assertIn("#ef5d6c", colores_dibujados(r))

    def test_la_respuesta_cabe_en_el_limite_de_alexa(self):
        # Alexa rechaza respuestas de más de 120 KB (el documento va dentro de cada respuesta).
        with pc_responde({"habla": "x" * 500, "terminar": True}):
            r = l.lambda_handler(evento(intent="CerrarJuegoIntent", pantalla=True), None)
        self.assertLess(len(json.dumps(r).encode("utf-8")), 24_000)

    def test_fin_de_sesion_no_llama_al_pc(self):
        with mock.patch.object(l.urllib.request, "urlopen") as urlopen:
            r = l.lambda_handler(evento("SessionEndedRequest"), None)
        urlopen.assert_not_called()
        self.assertEqual(r["response"], {})


if __name__ == "__main__":
    unittest.main()
