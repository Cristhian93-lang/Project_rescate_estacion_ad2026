# Servidor de PRUEBA para el cliente de Unity (no tiene las reglas del juego).
# Basado en tc2008B_server.py de la plantilla de clase (puerto 8585).
# Responde con docs/ejemplo_estado.json y en cada "turno" inventa eventos (caminar, compuertas,
# esporas, criaturas, eclosión, escoltar, rescatar, derribado...) para ver que Unity los anima.
# A los 30 turnos termina con un final al azar para probar los mensajes.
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


def evento(tipo, agente, fila, col, fila2=-1, col2=-1):
    estado["eventos"].append({"tipo": tipo, "agente": agente, "fila": fila, "col": col,
                              "fila2": fila2, "col2": col2})


def ruta_simple(fila, col, fila_dest, col_dest):
    """Ruta en L (sin revisar muros: solo es prueba), sin la celda de inicio."""
    ruta = []
    while (fila, col) != (fila_dest, col_dest):
        if fila != fila_dest:
            fila += 1 if fila_dest > fila else -1
        else:
            col += 1 if col_dest > col else -1
        ruta.append({"fila": fila, "col": col})
    return ruta


def poner_roles_y_rutas():
    """0.3.0: en "mejorada" cada agente tiene rol, objetivo y ruta; en "aleatoria" van vacíos."""
    for agente in estado["agentes"]:
        if estado["estrategia"] != "mejorada":
            agente.update({"rol": "", "objetivo_fila": -1, "objetivo_col": -1, "ruta": []})
            continue
        agente.setdefault("rol", "rescatador" if agente["id"] < 4 else "guardian")
        if agente.get("objetivo_fila", -1) < 0 or (agente["fila"], agente["col"]) == (agente["objetivo_fila"], agente["objetivo_col"]):
            agente["objetivo_fila"], agente["objetivo_col"] = random.randint(1, 6), random.randint(1, 8)
            evento("reclamar", agente["id"], agente["objetivo_fila"], agente["objetivo_col"])
        agente["ruta"] = ruta_simple(agente["fila"], agente["col"], agente["objetivo_fila"], agente["objetivo_col"])


def alien_en(fila, col):
    return next((a for a in estado["aliens"] if a["fila"] == fila and a["col"] == col), None)


def jugar_turno():
    estado["eventos"] = []
    turno = estado["turno"]
    agente = estado["agentes"][turno % 6]
    estado["agente_turno"] = agente["id"]
    agente["derribado"] = False

    # el agente camina de 1 a 3 celdas (sin revisar muros: solo es prueba), una por evento.
    # En "mejorada" sigue su ruta hacia su objetivo.
    poner_roles_y_rutas()
    for _ in range(random.randint(1, 3)):
        if agente.get("ruta"):
            paso = agente["ruta"].pop(0)
            agente["fila"], agente["col"] = paso["fila"], paso["col"]
        else:
            df, dc = random.choice([(-1, 0), (1, 0), (0, -1), (0, 1)])
            agente["fila"] = min(7, max(0, agente["fila"] + df))
            agente["col"] = min(9, max(0, agente["col"] + dc))
        evento("mover", agente["id"], agente["fila"], agente["col"])
    if estado["estrategia"] == "mejorada" and turno == 7:
        estado["agentes"][4]["rol"] = "rescatador"
        evento("cambiar_rol", 4, estado["agentes"][4]["fila"], estado["agentes"][4]["col"])

    # a veces abre o cierra una compuerta, o quita un alien
    if random.random() < 0.4:
        c = random.choice([c for c in estado["compuertas"] if c["estado"] != "destruida"])
        c["estado"] = "abierta" if c["estado"] == "cerrada" else "cerrada"
        evento("abrir_compuerta" if c["estado"] == "abierta" else "cerrar_compuerta",
               agente["id"], c["fila1"], c["col1"], c["fila2"], c["col2"])
    if random.random() < 0.3 and estado["aliens"]:
        a = random.choice(estado["aliens"])
        estado["aliens"].remove(a)
        evento("quitar_criatura" if a["tipo"] == "criatura" else "quitar_espora", agente["id"], a["fila"], a["col"])

    # escoltar, rescatar, golpear muro, derribado y señal nueva en turnos fijos
    if turno == 3:
        estado["agentes"][3]["escoltando"] = True
        evento("escoltar", 3, estado["agentes"][3]["fila"], estado["agentes"][3]["col"])
    if turno == 9:
        estado["agentes"][3]["escoltando"] = False
        estado["rescatados"] += 1
        evento("rescatar", 3, estado["agentes"][3]["fila"], estado["agentes"][3]["col"])
    if turno in (5, 8):
        danio = 1 if turno == 5 else 2
        estado["muros_danados"] = [{"fila": 3, "col": 5, "lado": 0, "danio": danio}]
        estado["danio"] += 1
        evento("golpear_muro", agente["id"], 3, 5, 2, 5)
    if turno == 12:
        evento("piloto_perdido", -1, 6, 7)
        estado["senales"] = [s for s in estado["senales"] if not (s["fila"] == 6 and s["col"] == 7)]
        estado["perdidos"] += 1
        estado["senales"].append({"fila": 3, "col": 2, "revelada": False, "tipo": "desconocida"})
        evento("nueva_senal", -1, 3, 2)
    if turno == 15:
        derribado = estado["agentes"][2]
        derribado["fila"], derribado["col"], derribado["derribado"] = 7, 0, True
        evento("derribado", 2, 5, 1, 7, 0)

    # fin de turno: dados (espora nueva, espora → criatura o eclosión)
    fila, col = random.randint(1, 6), random.randint(1, 8)
    alien = alien_en(fila, col)
    if alien is None:
        estado["aliens"].append({"fila": fila, "col": col, "tipo": "espora"})
        evento("nueva_espora", -1, fila, col)
    elif alien["tipo"] == "espora":
        alien["tipo"] = "criatura"
        evento("nueva_criatura", -1, fila, col)
    else:
        evento("eclosion", -1, fila, col)
        estado["danio"] += 1

    evento("terminar_turno", agente["id"], agente["fila"], agente["col"])
    poner_roles_y_rutas()
    estado["turno"] += 1

    # a los 30 turnos termina con un final al azar, para probar los tres mensajes
    if estado["turno"] >= 30:
        estado["estado_partida"] = random.choice(["victoria", "derrota_perdidos", "derrota_casco"])
        if estado["estado_partida"] == "victoria":
            estado["rescatados"] = 7
        elif estado["estado_partida"] == "derrota_perdidos":
            estado["perdidos"] = 4
        else:
            estado["danio"] = 24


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
            estado["eventos"] = []
            poner_roles_y_rutas()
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
