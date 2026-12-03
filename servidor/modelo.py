"""
Modelo de la estación (entorno) para la simulación de rescate.

Autor: Gerardo Martínez Carbajal
Rama:  pre-release-0.2.0.2-servidor, pre-release-0.3.0.2-modelo-mejorado

Sigue docs/interfaz_modelo.md (nombres de métodos y constantes) y
docs/formato_json.md (lo que regresa get_state()).

Coordenadas: las celdas siempre se manejan como (fila, col).
Mesa usa MultiGrid(10, 8, torus=False) con pos = (col, fila).
"""

import heapq
import inspect
import os

from mesa import Model
from mesa.datacollection import DataCollector
from mesa.space import MultiGrid

# ---------------------------------------------------------------------------
# Constantes (sección 2 de interfaz_modelo.md). Los agentes las importan.
# ---------------------------------------------------------------------------
FILAS, COLUMNAS = 6, 8
ARRIBA, IZQUIERDA, ABAJO, DERECHA = 0, 1, 2, 3
DIRECCIONES = {ARRIBA: (-1, 0), IZQUIERDA: (0, -1), ABAJO: (1, 0), DERECHA: (0, 1)}
ENFERMERIA = [(0, 0), (0, 9), (7, 0), (7, 9)]
MAX_DANIO = 24
META_RESCATES = 7
MAX_PERDIDOS = 4
PA_POR_TURNO = 4
MAX_PA = 8

# Otras constantes del modelo
TOTAL_PILOTOS = 10
TOTAL_VACIOS = 5
SENALES_EN_TABLERO = 3
NUM_ESCUADRONES = 6
# Posición inicial (fila, col) de cada Escuadron, en orden de id.
INICIO_ESCUADRON = [(0, 3), (0, 8), (5, 0), (7, 3), (0, 3), (7, 3)]

# ---------------------------------------------------------------------------
# Versión 0.3.0: estrategia mejorada (sección 7.1 de interfaz_modelo.md)
# ---------------------------------------------------------------------------
LAMBDA = 1                 # peso del riesgo en Dijkstra (se ajusta con los datos)
COSTO_SIN_RUTA = 10 ** 6   # lo que regresa costo_ruta() si no hay ruta

# Costo en PA de cada paso de Dijkstra (sección 5.3 de diseno_agentes.md)
PA_PASO = 1                # mover a una vecina
PA_PASO_ESCOLTANDO = 2     # mover escoltando a un piloto
PA_ABRIR_COMPUERTA = 1     # pasar por una compuerta cerrada
PA_APAGAR_CRIATURA = 2     # entrar a una criatura (prohibido escoltando)
PA_GOLPE_MURO = 2          # cada golpe; un muro sano necesita 2

# Nombre de la estrategia -> nombre de la clase en agentes.py.
# Van como texto (no la clase) porque agentes.py importa de modelo.py:
# importar agentes aquí arriba haría un import circular. clase_estrategia()
# busca la clase cuando se crea el modelo.
ESTRATEGIAS = {"aleatoria": "Escuadron", "mejorada": "EscuadronMejorado"}


def clase_estrategia(estrategia):
    """Regresa la clase de agentes.py que juega con esa estrategia."""
    if estrategia not in ESTRATEGIAS:
        raise ValueError(f"estrategia desconocida: {estrategia!r} "
                         f"(opciones: {', '.join(ESTRATEGIAS)})")
    import agentes  # aquí y no arriba para evitar el import circular
    nombre = ESTRATEGIAS[estrategia]
    if not hasattr(agentes, nombre):
        raise ValueError(f"agentes.py todavía no tiene la clase {nombre} "
                         f"(estrategia {estrategia!r})")
    return getattr(agentes, nombre)


def _id_agente(agente):
    """Acepta el objeto Escuadron o su id."""
    return int(getattr(agente, "id_escuadron", agente))


# Mesa 3.1+ usa rng= y marca seed= como obsoleto; Mesa 3.0 solo tiene seed=.
_MESA_USA_RNG = "rng" in inspect.signature(Model.__init__).parameters

RUTA_MAPA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "final.txt")


def _arista(f1, c1, f2, c2):
    """Llave única del borde entre dos celdas (no importa el orden)."""
    return tuple(sorted(((f1, c1), (f2, c2))))


def leer_mapa(ruta=RUTA_MAPA):
    """Lee final.txt y regresa un diccionario con sus secciones.

    Formato: 6 renglones de muros (8 celdas de 4 bits: arriba, izquierda,
    abajo, derecha), señales "fila col v|f", criaturas "fila col",
    compuertas "f1 c1 f2 c2" y entradas "fila col".
    """
    with open(ruta, encoding="utf-8") as archivo:
        renglones = [r.split() for r in archivo if r.strip()]

    muros = [r for r in renglones[:FILAS]]
    senales, criaturas, compuertas, entradas = [], [], [], []
    seccion = "senales"
    for partes in renglones[FILAS:]:
        if not partes[0].isdigit():
            continue  # renglón de comentario: "(arriba, izquierda, abajo, derecha)"
        if len(partes) == 3:
            senales.append((int(partes[0]), int(partes[1]), partes[2]))
            seccion = "criaturas"
        elif len(partes) == 4:
            compuertas.append(tuple(int(p) for p in partes))
            seccion = "entradas"
        elif len(partes) == 2:
            celda = (int(partes[0]), int(partes[1]))
            (entradas if seccion == "entradas" else criaturas).append(celda)

    return {"muros": muros, "senales": senales, "criaturas": criaturas,
            "compuertas": compuertas, "entradas": entradas}


class ModeloEstacion(Model):
    """Entorno: guarda y cambia todo el estado de la estación."""

    def __init__(self, estrategia="aleatoria", rng=None, seed=None,
                 clase_escuadron=None, ruta_mapa=RUTA_MAPA):
        """
        estrategia:      "aleatoria" o "mejorada" (elige la clase con ESTRATEGIAS).
        rng:             semilla de la partida (lo que manda batch_run).
        seed:            nombre viejo de rng; se sigue aceptando.
        clase_escuadron: solo para pruebas (p. ej. el escuadrón de mentira);
                         si se pasa, se usa en vez de la de ESTRATEGIAS.
        """
        semilla = rng if rng is not None else seed
        if _MESA_USA_RNG:
            super().__init__(rng=semilla)   # Mesa 3.1+ (seed= está obsoleto)
        else:
            super().__init__(seed=semilla)  # Mesa 3.0
        if clase_escuadron is None:
            clase_escuadron = clase_estrategia(estrategia)
        self.estrategia = estrategia
        self.grid = MultiGrid(COLUMNAS + 2, FILAS + 2, torus=False)

        # Contadores de la partida
        self.turno = 0
        self.agente_turno = -1
        self.siguiente = 0
        self.estado_partida = "jugando"
        self.rescatados = 0
        self.perdidos = 0
        self.danio = 0
        self.eventos = []

        # Estado del tablero
        self.muros = {}            # arista -> 0 sano, 1 dañado, 2 destruido
        self.compuertas = []       # dicts con fila1, col1, fila2, col2, estado
        self._compuerta = {}       # arista -> índice en self.compuertas
        self.entradas = set()      # aristas que siempre dejan pasar
        self.aliens = {}           # (fila, col) -> "espora" | "criatura"
        self.senales = {}          # (fila, col) -> {"tipo": "piloto"|"vacio", "revelada": bool}
        self.bolsa_senales = []    # señales que faltan por salir

        # Memoria compartida / red de contratos (0.3.0)
        self.reclamos = {}         # (fila, col) -> id_escuadron que tiene esa tarea
        self._huella_cache = None  # caché de Dijkstra (ver _arbol)
        self._cache_rutas = {}
        self._riesgos = {}

        self._cargar_mapa(leer_mapa(ruta_mapa))
        self._crear_escuadron(clase_escuadron)

        # Datos para batch_run (0.3.0). Se recolecta una vez al inicio y una
        # vez por step, así el último renglón es el final de la partida.
        self.running = True
        self.datacollector = DataCollector(model_reporters={
            "Rescatados": lambda m: m.rescatados,
            "Perdidos": lambda m: m.perdidos,
            "Danio": lambda m: min(m.danio, MAX_DANIO),
            "Turnos": lambda m: m.turno,
            "Victoria": lambda m: int(m.estado_partida == "victoria"),
            "Resultado": lambda m: m.estado_partida,
        })
        self.datacollector.collect(self)

    # ------------------------------------------------------------------
    # Carga inicial
    # ------------------------------------------------------------------
    def _lado_entrada(self, fila, col):
        """Lado por el que una celda de entrada da al hangar."""
        if fila == 1:
            return ARRIBA
        if fila == FILAS:
            return ABAJO
        if col == 1:
            return IZQUIERDA
        return DERECHA

    def _cargar_mapa(self, mapa):
        # Compuertas y entradas primero: en final.txt también tienen el bit
        # de muro prendido, pero no cuentan como muro.
        for f1, c1, f2, c2 in mapa["compuertas"]:
            self._compuerta[_arista(f1, c1, f2, c2)] = len(self.compuertas)
            self.compuertas.append({"fila1": f1, "col1": c1, "fila2": f2,
                                    "col2": c2, "estado": "cerrada"})

        for fila, col in mapa["entradas"]:
            f2, c2 = self.vecina(fila, col, self._lado_entrada(fila, col))
            self.entradas.add(_arista(fila, col, f2, c2))

        for i, renglon in enumerate(mapa["muros"]):
            fila = i + 1
            for j, bits in enumerate(renglon):
                col = j + 1
                for lado in (ARRIBA, IZQUIERDA, ABAJO, DERECHA):
                    if bits[lado] != "1":
                        continue
                    arista = _arista(fila, col, *self.vecina(fila, col, lado))
                    if arista in self._compuerta or arista in self.entradas:
                        continue
                    self.muros[arista] = 0

        for fila, col in mapa["criaturas"]:
            self.aliens[(fila, col)] = "criatura"

        pilotos, vacios = 0, 0
        for fila, col, letra in mapa["senales"]:
            tipo = "piloto" if letra == "v" else "vacio"
            pilotos += tipo == "piloto"
            vacios += tipo == "vacio"
            self.senales[(fila, col)] = {"tipo": tipo, "revelada": False}

        self.bolsa_senales = (["piloto"] * (TOTAL_PILOTOS - pilotos)
                              + ["vacio"] * (TOTAL_VACIOS - vacios))
        self.random.shuffle(self.bolsa_senales)

    def _crear_escuadron(self, clase_escuadron):
        self.escuadron = []
        for id_escuadron, (fila, col) in enumerate(INICIO_ESCUADRON[:NUM_ESCUADRONES]):
            agente = clase_escuadron(self, id_escuadron, fila, col)
            self.grid.place_agent(agente, (col, fila))
            self.escuadron.append(agente)

    # ------------------------------------------------------------------
    # Consultas (sección 3 de interfaz_modelo.md)
    # ------------------------------------------------------------------
    def es_interior(self, fila, col):
        return 1 <= fila <= FILAS and 1 <= col <= COLUMNAS

    def es_valida(self, fila, col):
        return 0 <= fila <= FILAS + 1 and 0 <= col <= COLUMNAS + 1

    def vecina(self, fila, col, lado):
        df, dc = DIRECCIONES[lado]
        return fila + df, col + dc

    def _arista_lado(self, fila, col, lado):
        return _arista(fila, col, *self.vecina(fila, col, lado))

    def hay_muro(self, fila, col, lado):
        return self.muros.get(self._arista_lado(fila, col, lado), 2) < 2

    def danio_muro(self, fila, col, lado):
        return self.muros.get(self._arista_lado(fila, col, lado), 0)

    def compuerta_en(self, fila, col, lado):
        indice = self._compuerta.get(self._arista_lado(fila, col, lado))
        return "" if indice is None else self.compuertas[indice]["estado"]

    def se_puede_pasar(self, fila, col, lado):
        if not self.es_valida(*self.vecina(fila, col, lado)):
            return False
        if self._arista_lado(fila, col, lado) in self.entradas:
            return True
        return (not self.hay_muro(fila, col, lado)
                and self.compuerta_en(fila, col, lado) != "cerrada")

    def alien_en(self, fila, col):
        return self.aliens.get((fila, col), "")

    def senal_en(self, fila, col):
        senal = self.senales.get((fila, col))
        if senal is None:
            return ""
        return "piloto" if senal["revelada"] else "oculta"

    # Extra: útil para los agentes y para fin_de_turno.
    def agentes_en(self, fila, col):
        return [a for a in self.escuadron if (a.fila, a.col) == (fila, col)]

    # ------------------------------------------------------------------
    # Estrategia mejorada: riesgo y rutas (sección 7.1 de interfaz_modelo.md)
    # ------------------------------------------------------------------
    def riesgo(self, fila, col):
        """Criaturas en la celda y en sus vecinas a las que se puede pasar."""
        total = int(self.alien_en(fila, col) == "criatura")
        for lado in (ARRIBA, IZQUIERDA, ABAJO, DERECHA):
            if (self.se_puede_pasar(fila, col, lado)
                    and self.alien_en(*self.vecina(fila, col, lado)) == "criatura"):
                total += 1
        return total

    def _costo_paso(self, fila, col, lado, escoltando, riesgos):
        """Costo de pasar de (fila, col) a su vecina por ese lado.

        Regresa (pa_reales, extra) o None si no se puede. pa_reales es lo que
        de verdad gastaría el agente; extra (penalización del muro + riesgo)
        solo sirve para elegir la ruta.
        """
        f2, c2 = self.vecina(fila, col, lado)
        if not self.es_valida(f2, c2):
            return None
        pa = PA_PASO_ESCOLTANDO if escoltando else PA_PASO
        extra = 0.0

        if self._arista_lado(fila, col, lado) not in self.entradas:
            if self.hay_muro(fila, col, lado):
                golpes = 2 - self.danio_muro(fila, col, lado)
                restante = MAX_DANIO - self.danio
                if golpes >= restante:
                    return None  # romper este muro haría perder la partida
                pa += golpes * PA_GOLPE_MURO
                # Penalización: vale 1 por golpe con el casco sano y crece
                # conforme el daño se acerca a 24 (con 20 de daño, 6 por golpe).
                extra += golpes * MAX_DANIO / restante
            elif self.compuerta_en(fila, col, lado) == "cerrada":
                pa += PA_ABRIR_COMPUERTA

        if self.alien_en(f2, c2) == "criatura":
            if escoltando:
                return None
            pa += PA_APAGAR_CRIATURA

        extra += LAMBDA * riesgos[(f2, c2)]
        return pa, extra

    def _huella(self):
        """Lo que cambia los costos de Dijkstra: aliens, compuertas, muros y daño.

        La posición de los agentes no importa, así que mientras el agente solo
        camina las rutas ya calculadas siguen sirviendo.
        """
        return (frozenset(self.aliens.items()),
                tuple(c["estado"] for c in self.compuertas),
                tuple(self.muros.values()),
                self.danio)

    def _arbol(self, fila, col, escoltando):
        """Dijkstra desde (fila, col) hacia TODAS las celdas, con caché.

        Una sola corrida sirve para ruta() y costo_ruta() a cualquier destino
        (el agente compara varios objetivos desde la misma celda). La caché se
        borra en cuanto cambia la huella del tablero.
        """
        huella = self._huella()
        if huella != self._huella_cache:
            self._huella_cache = huella
            self._cache_rutas = {}
            celdas = [(f, c) for f in range(FILAS + 2) for c in range(COLUMNAS + 2)]
            self._riesgos = {celda: self.riesgo(*celda) for celda in celdas}
        llave = (fila, col, bool(escoltando))
        if llave not in self._cache_rutas:
            self._cache_rutas[llave] = self._dijkstra((fila, col), bool(escoltando))
        return self._cache_rutas[llave]

    def _dijkstra(self, inicio, escoltando):
        """Dijkstra con fila de prioridades (heapq), como el notebook de Path Planning.

        Regresa (pa_reales, anterior): PA reales hasta cada celda por la ruta
        de menor costo, y la celda anterior en esa ruta.
        """
        distancia = {inicio: 0.0}   # costo para elegir (PA + extra)
        pa_reales = {inicio: 0}     # PA reales por la mejor ruta encontrada
        anterior = {}
        fila_prioridad = [(0.0, 0, inicio)]
        contador = 1                # desempata en orden de llegada
        while fila_prioridad:
            costo, _, celda = heapq.heappop(fila_prioridad)
            if costo > distancia[celda]:
                continue  # entrada vieja de la fila
            for lado in (ARRIBA, IZQUIERDA, ABAJO, DERECHA):
                paso = self._costo_paso(celda[0], celda[1], lado, escoltando, self._riesgos)
                if paso is None:
                    continue
                vecina = self.vecina(celda[0], celda[1], lado)
                nuevo = costo + paso[0] + paso[1]
                if nuevo < distancia.get(vecina, float("inf")):
                    distancia[vecina] = nuevo
                    pa_reales[vecina] = pa_reales[celda] + paso[0]
                    anterior[vecina] = celda
                    heapq.heappush(fila_prioridad, (nuevo, contador, vecina))
                    contador += 1
        return pa_reales, anterior

    def ruta(self, fila, col, fila_dest, col_dest, escoltando=False):
        """Ruta de menor costo hasta el destino, sin la celda de inicio.

        Lista de (fila, col); [] si ya está ahí o si no hay ruta.
        """
        inicio, destino = (fila, col), (fila_dest, col_dest)
        if inicio == destino or not self.es_valida(*inicio):
            return []
        _, anterior = self._arbol(fila, col, escoltando)
        if destino not in anterior:
            return []
        ruta = [destino]
        while anterior[ruta[-1]] != inicio:
            ruta.append(anterior[ruta[-1]])
        ruta.reverse()
        return ruta

    def costo_ruta(self, fila, col, fila_dest, col_dest, escoltando=False):
        """PA reales de la ruta que regresa ruta() (sin el riesgo ni la
        penalización). COSTO_SIN_RUTA si no hay ruta; 0 si ya está ahí."""
        if (fila, col) == (fila_dest, col_dest):
            return 0
        if not self.es_valida(fila, col):
            return COSTO_SIN_RUTA
        pa_reales, _ = self._arbol(fila, col, escoltando)
        return pa_reales.get((fila_dest, col_dest), COSTO_SIN_RUTA)

    # ------------------------------------------------------------------
    # Red de contratos / memoria compartida (sección 7.1)
    # ------------------------------------------------------------------
    def reclamar(self, fila, col, agente):
        """El agente toma la tarea de esa celda. False si ya es de otro.

        Cada agente tiene una sola tarea: reclamar otra suelta la anterior.
        """
        id_agente = _id_agente(agente)
        dueno = self.reclamos.get((fila, col))
        if dueno is not None and dueno != id_agente:
            return False
        self.liberar(id_agente)
        self.reclamos[(fila, col)] = id_agente
        return True

    def liberar(self, agente):
        """Suelta la tarea que tenía reclamada el agente (si tenía)."""
        id_agente = _id_agente(agente)
        for celda, dueno in list(self.reclamos.items()):
            if dueno == id_agente:
                del self.reclamos[celda]

    def reclamada_por(self, fila, col):
        """id_escuadron del agente que tiene esa tarea, o -1."""
        return self.reclamos.get((fila, col), -1)

    # ------------------------------------------------------------------
    # Cambios de estado (sección 4 de interfaz_modelo.md)
    # ------------------------------------------------------------------
    def quitar_alien(self, fila, col):
        self.aliens.pop((fila, col), None)

    def criatura_a_espora(self, fila, col):
        if self.aliens.get((fila, col)) == "criatura":
            self.aliens[(fila, col)] = "espora"

    def cambiar_compuerta(self, fila, col, lado, estado):
        indice = self._compuerta.get(self._arista_lado(fila, col, lado))
        if indice is None or estado not in ("abierta", "cerrada"):
            return
        if self.compuertas[indice]["estado"] != "destruida":
            self.compuertas[indice]["estado"] = estado

    def golpear_muro(self, fila, col, lado):
        self._danar_muro(self._arista_lado(fila, col, lado))

    def _danar_muro(self, arista):
        if self.muros.get(arista, 2) < 2:
            self.muros[arista] += 1
            self.danio += 1

    def revelar_senal(self, fila, col):
        senal = self.senales.get((fila, col))
        if senal is None:
            return ""
        senal["revelada"] = True
        if senal["tipo"] == "vacio":
            del self.senales[(fila, col)]
        return senal["tipo"]

    def tomar_piloto(self, fila, col):
        senal = self.senales.get((fila, col))
        if senal is not None and senal["revelada"] and senal["tipo"] == "piloto":
            del self.senales[(fila, col)]

    def rescatar_piloto(self):
        self.rescatados += 1

    def agregar_evento(self, tipo, agente, fila, col, fila2=-1, col2=-1):
        # Se acepta el id (int) o el objeto Escuadron.
        self.eventos.append({"tipo": tipo, "agente": _id_agente(agente),
                             "fila": int(fila), "col": int(col),
                             "fila2": int(fila2), "col2": int(col2)})

    # ------------------------------------------------------------------
    # Turno (sección 6 de interfaz_modelo.md)
    # ------------------------------------------------------------------
    def step(self):
        if self.estado_partida != "jugando":
            return
        self.eventos = []
        for agente in self.escuadron:
            agente.derribado = False
        agente = self.escuadron[self.siguiente]
        agente.jugar_turno()
        self.fin_de_turno()
        self.revisar_fin()
        self.agente_turno = agente.id_escuadron
        self.turno += 1
        self.siguiente = (self.siguiente + 1) % len(self.escuadron)
        self.datacollector.collect(self)

    def fin_de_turno(self):
        self._avanzar_aliens()
        self._flashover()
        self._derribar()
        self._pilotos_perdidos()
        self._reponer_senales()

    def revisar_fin(self):
        if self.rescatados >= META_RESCATES:
            self.estado_partida = "victoria"
        elif self.perdidos >= MAX_PERDIDOS:
            self.estado_partida = "derrota_perdidos"
        elif self.danio >= MAX_DANIO:
            self.estado_partida = "derrota_casco"
        if self.estado_partida != "jugando":
            self.running = False

    # --- Pasos de fin_de_turno ----------------------------------------
    def _avanzar_aliens(self):
        """Dados: vacía -> espora, espora -> criatura, criatura -> eclosión."""
        fila = self.random.randint(1, FILAS)
        col = self.random.randint(1, COLUMNAS)
        actual = self.alien_en(fila, col)
        if actual == "":
            self.aliens[(fila, col)] = "espora"
            self.agregar_evento("nueva_espora", -1, fila, col)
        elif actual == "espora":
            self.aliens[(fila, col)] = "criatura"
            self.agregar_evento("nueva_criatura", -1, fila, col)
        else:
            self._eclosion(fila, col)

    def _eclosion(self, fila, col):
        """Eclosión: una onda en cada una de las 4 direcciones."""
        self.agregar_evento("eclosion", -1, fila, col)
        for lado in (ARRIBA, IZQUIERDA, ABAJO, DERECHA):
            self._onda(fila, col, lado)

    def _onda(self, fila, col, lado):
        """Avanza en una dirección hasta pegar con algo.

        - Muro: le hace 1 de daño (y 1 al casco) y se detiene.
        - Compuerta cerrada: la destruye y se detiene.
        - Compuerta abierta: la destruye y sigue.
        - Celda con criatura: sigue a la siguiente.
        - Celda vacía o con espora: pone una criatura y se detiene.
        - Hangar: se detiene.
        """
        while True:
            arista = self._arista_lado(fila, col, lado)
            if self.muros.get(arista, 2) < 2:
                self._danar_muro(arista)
                return
            indice = self._compuerta.get(arista)
            if indice is not None:
                compuerta = self.compuertas[indice]
                if compuerta["estado"] == "cerrada":
                    compuerta["estado"] = "destruida"
                    return
                compuerta["estado"] = "destruida"
            fila, col = self.vecina(fila, col, lado)
            if not self.es_interior(fila, col):
                return
            if self.alien_en(fila, col) != "criatura":
                self.aliens[(fila, col)] = "criatura"
                self.agregar_evento("nueva_criatura", -1, fila, col)
                return

    def _flashover(self):
        """Toda espora conectada (sin muro ni compuerta cerrada) a una criatura se vuelve criatura."""
        hubo_cambio = True
        while hubo_cambio:
            hubo_cambio = False
            for (fila, col), tipo in list(self.aliens.items()):
                if tipo != "espora":
                    continue
                for lado in (ARRIBA, IZQUIERDA, ABAJO, DERECHA):
                    if (self.se_puede_pasar(fila, col, lado)
                            and self.alien_en(*self.vecina(fila, col, lado)) == "criatura"):
                        self.aliens[(fila, col)] = "criatura"
                        self.agregar_evento("nueva_criatura", -1, fila, col)
                        hubo_cambio = True
                        break

    def _enfermeria_cercana(self, fila, col):
        distancias = [abs(fila - f) + abs(col - c) for f, c in ENFERMERIA]
        minima = min(distancias)
        opciones = [e for e, d in zip(ENFERMERIA, distancias) if d == minima]
        return self.random.choice(opciones)

    def _derribar(self):
        """Agentes que quedaron en una criatura van a la enfermería más cercana."""
        for agente in self.escuadron:
            if self.alien_en(agente.fila, agente.col) != "criatura":
                continue
            fila, col = agente.fila, agente.col
            if agente.escoltando:
                self.perdidos += 1
                self.agregar_evento("piloto_perdido", -1, fila, col)
            f2, c2 = self._enfermeria_cercana(fila, col)
            self.liberar(agente)  # desde la enfermería ya no le conviene esa tarea
            if hasattr(agente, "ruta"):
                agente.ruta = []  # su ruta vieja ya no sirve desde la enfermería (Unity la dibujaría chueca)
            agente.escoltando = False
            agente.derribado = True
            agente.fila, agente.col = f2, c2
            self.grid.move_agent(agente, (c2, f2))
            self.agregar_evento("derribado", agente, fila, col, f2, c2)

    def _pilotos_perdidos(self):
        """Señales que quedaron bajo una criatura se pierden.

        Si era piloto (revelado u oculto) cuenta como perdido; si era un
        traje vacío solo se quita del tablero.
        """
        for (fila, col), senal in list(self.senales.items()):
            if self.alien_en(fila, col) != "criatura":
                continue
            del self.senales[(fila, col)]
            if senal["tipo"] == "piloto":
                self.perdidos += 1
                self.agregar_evento("piloto_perdido", -1, fila, col)

    def _reponer_senales(self):
        """Pone señales nuevas hasta tener 3 en el tablero (mientras haya en la bolsa).

        Como en Flash Point: si cae en una celda con espora/criatura, ésta se
        quita; si cae donde hay un agente, se revela de inmediato.
        """
        while len(self.senales) < SENALES_EN_TABLERO and self.bolsa_senales:
            fila = self.random.randint(1, FILAS)
            col = self.random.randint(1, COLUMNAS)
            if (fila, col) in self.senales:
                continue
            self.quitar_alien(fila, col)
            self.senales[(fila, col)] = {"tipo": self.bolsa_senales.pop(),
                                         "revelada": False}
            self.agregar_evento("nueva_senal", -1, fila, col)
            presentes = self.agentes_en(fila, col)
            if presentes:
                self.revelar_senal(fila, col)
                self.agregar_evento("revelar", presentes[0], fila, col)

    # ------------------------------------------------------------------
    # Estado para Unity (formato_json.md, sección 4)
    # ------------------------------------------------------------------
    def _muro_desde_interior(self, arista):
        """Describe un muro como (fila, col, lado) desde su celda interior."""
        (f1, c1), (f2, c2) = arista
        if not self.es_interior(f1, c1):
            f1, c1, f2, c2 = f2, c2, f1, c1
        for lado, (df, dc) in DIRECCIONES.items():
            if (f1 + df, c1 + dc) == (f2, c2):
                return f1, c1, lado

    def _estado_agente(self, a):
        # rol, objetivo y ruta solo existen en la estrategia mejorada:
        # con getattr la aleatoria manda "", -1 y [] (formato_json.md, 4.2).
        objetivo = getattr(a, "objetivo", None)
        ruta = getattr(a, "ruta", None) or []
        return {"id": a.id_escuadron, "fila": a.fila, "col": a.col,
                "pa": a.pa, "escoltando": bool(a.escoltando),
                "derribado": bool(a.derribado),
                "rol": getattr(a, "rol", "") or "",
                "objetivo_fila": int(objetivo[0]) if objetivo else -1,
                "objetivo_col": int(objetivo[1]) if objetivo else -1,
                "ruta": [{"fila": int(f), "col": int(c)} for f, c in ruta]}

    def get_state(self):
        agentes = [self._estado_agente(a) for a in self.escuadron]

        senales = [{"fila": f, "col": c, "revelada": s["revelada"],
                    "tipo": s["tipo"] if s["revelada"] else "desconocida"}
                   for (f, c), s in sorted(self.senales.items())]

        aliens = [{"fila": f, "col": c, "tipo": t}
                  for (f, c), t in sorted(self.aliens.items())]

        muros_danados = []
        for arista, danio in sorted(self.muros.items()):
            if danio > 0:
                fila, col, lado = self._muro_desde_interior(arista)
                muros_danados.append({"fila": fila, "col": col,
                                      "lado": lado, "danio": danio})

        return {
            "turno": self.turno,
            "agente_turno": self.agente_turno,
            "estrategia": self.estrategia,
            "estado_partida": self.estado_partida,
            "rescatados": self.rescatados,
            "perdidos": self.perdidos,
            "danio": min(self.danio, MAX_DANIO),  # una eclosión puede pasarse de 24
            "agentes": agentes,
            "senales": senales,
            "aliens": aliens,
            "compuertas": [dict(c) for c in self.compuertas],
            "muros_danados": muros_danados,
            "eventos": list(self.eventos),
        }
