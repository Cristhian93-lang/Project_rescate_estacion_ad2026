# Servidor de PRUEBA para el cliente de Unity (no tiene las reglas del juego).
# Basado en tc2008B_server.py de la plantilla de clase (puerto 8585).
# Responde con docs/ejemplo_estado.json y en cada "turno" mueve a un agente una celda al azar
# y pone o quita esporas, criaturas y compuertas al azar, solo para ver que Unity dibuja todo.
# El servidor real lo hace Gerardo en servidor/server.py.

from http.server import BaseHTTPRequestHandler, HTTPServer
import json
import logging
import random
import copy
import os

RUTA_EJEMPLO = os.path.join(os.path.dirname(__file__), "..", "docs", "ejemplo_estado.json")

with open(RUTA_EJEMPLO, encoding="utf-8") as f:
    ESTADO_INICIAL = json.load(f)

estado = copy.deepcopy(ESTADO_INICIAL)


def jugar_turno():
    estado["eventos"] = []
    agente = estado["agentes"][estado["turno"] % 6]
    estado["agente_turno"] = agente["id"]

    # mover al agente una celda (sin revisar muros: solo es prueba)
    df, dc = random.choice([(-1, 0), (1, 0), (0, -1), (0, 1)])
    agente["fila"] = min(7, max(0, agente["fila"] + df))
    agente["col"] = min(9, max(0, agente["col"] + dc))
    estado["eventos"].append({"tipo": "mover", "agente": agente["id"], "fila": agente["fila"],
                              "col": agente["col"], "fila2": -1, "col2": -1})

    # una espora nueva o una espora que se vuelve criatura
    fila, col = random.randint(1, 6), random.randint(1, 8)
    alien = next((a for a in estado["aliens"] if a["fila"] == fila and a["col"] == col), None)
    if alien is None:
        estado["aliens"].append({"fila": fila, "col": col, "tipo": "espora"})
    else:
        alien["tipo"] = "criatura"

    # a veces se quita un alien, se abre o cierra una compuerta o se daña el muro de arriba de la celda 3,5
    if random.random() < 0.3 and estado["aliens"]:
        estado["aliens"].remove(random.choice(estado["aliens"]))
    if random.random() < 0.3:
        compuerta = random.choice(estado["compuertas"])
        compuerta["estado"] = "abierta" if compuerta["estado"] == "cerrada" else "cerrada"
    if estado["turno"] == 5:
        estado["muros_danados"] = [{"fila": 3, "col": 5, "lado": 0, "danio": 1}]
    if estado["turno"] == 10:
        estado["muros_danados"] = [{"fila": 3, "col": 5, "lado": 0, "danio": 2}]

    estado["agentes"][0]["escoltando"] = estado["turno"] >= 3
    estado["turno"] += 1
    estado["danio"] = min(24, estado["turno"] // 2)
    if estado["turno"] >= 40:
        estado["estado_partida"] = "victoria"


class Server(BaseHTTPRequestHandler):

    def _set_response(self):
        self.send_response(200)
        self.send_header('Content-type', 'application/json')
        self.end_headers()

    def do_POST(self):
        global estado
        largo = int(self.headers['Content-Length'])
        peticion = json.loads(self.rfile.read(largo).decode('utf-8'))
        logging.info("Unity pide: %s", peticion)

        if peticion["accion"] == "iniciar":
            estado = copy.deepcopy(ESTADO_INICIAL)
            estado["estrategia"] = peticion.get("estrategia", "aleatoria")
        else:
            jugar_turno()

        self._set_response()
        self.wfile.write(json.dumps(estado).encode('utf-8'))


def run(server_class=HTTPServer, handler_class=Server, port=8585):
    logging.basicConfig(level=logging.INFO)
    httpd = server_class(('', port), handler_class)
    logging.info("Servidor de prueba en el puerto %d (Ctrl+C para salir)\n", port)
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass
    httpd.server_close()


if __name__ == '__main__':
    run()
