"""
Servidor HTTP entre Mesa y Unity.

Autor: Gerardo Martínez Carbajal
Rama:  pre-release-0.2.0.2-servidor

Unity manda un POST a http://localhost:8585 con:
    { "accion": "iniciar", "estrategia": "aleatoria" }   -> partida nueva (turno 0)
    { "accion": "turno" }                                -> juega el turno de un agente
y el servidor responde json.dumps(model.get_state()) (ver docs/formato_json.md).

Uso:  python3 server.py [puerto]
"""

import json
import logging
from http.server import BaseHTTPRequestHandler, HTTPServer

from escuadron_mentira import clase_escuadron
from modelo import ModeloEstacion

model = None  # partida actual


def atender(peticion):
    """Aplica la acción que pidió Unity y regresa el estado como dict."""
    global model
    accion = peticion.get("accion", "turno")
    if accion == "iniciar" or model is None:
        clase, nombre = clase_escuadron()
        if clase.__name__ != "Escuadron":
            logging.warning("Usando Escuadron %s", nombre)
        model = ModeloEstacion(estrategia=peticion.get("estrategia", "aleatoria"),
                               clase_escuadron=clase)
        if accion == "iniciar":
            return model.get_state()
    if accion == "turno":
        model.step()
        return model.get_state()
    raise ValueError(f"accion desconocida: {accion!r}")


class Server(BaseHTTPRequestHandler):

    def _set_response(self, codigo=200):
        self.send_response(codigo)
        self.send_header("Content-type", "application/json")
        self.end_headers()

    def _responder(self, datos, codigo=200):
        self._set_response(codigo)
        self.wfile.write(json.dumps(datos).encode("utf-8"))

    def do_GET(self):
        # Útil para probar en el navegador: regresa el estado actual sin avanzar.
        if model is None:
            self._responder({"error": "no hay partida; manda un POST con accion=iniciar"}, 404)
        else:
            self._responder(model.get_state())

    def do_POST(self):
        largo = int(self.headers.get("Content-Length", 0))
        cuerpo = self.rfile.read(largo).decode("utf-8") if largo else "{}"
        try:
            peticion = json.loads(cuerpo or "{}")
            estado = atender(peticion)
        except (json.JSONDecodeError, ValueError) as error:
            logging.warning("Petición inválida: %s", error)
            self._responder({"error": str(error)}, 400)
            return
        except Exception as error:  # que Unity reciba algo en vez de una respuesta vacía
            logging.exception("Error en el modelo")
            self._responder({"error": f"{type(error).__name__}: {error}"}, 500)
            return
        logging.info("accion=%s turno=%d estado=%s", peticion.get("accion"),
                     estado["turno"], estado["estado_partida"])
        self._responder(estado)


def run(server_class=HTTPServer, handler_class=Server, port=8585):
    logging.basicConfig(level=logging.INFO)
    server_address = ("", port)
    httpd = server_class(server_address, handler_class)
    logging.info("Starting httpd on port %d...\n", port)
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass
    httpd.server_close()
    logging.info("Stopping httpd...\n")


if __name__ == "__main__":
    from sys import argv

    if len(argv) == 2:
        run(port=int(argv[1]))
    else:
        run()
