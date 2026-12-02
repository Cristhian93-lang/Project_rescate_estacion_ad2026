# Estrategia Mejorada para los agentes del escuadron.


from agentes import Escuadron # El agente mejorado hereda todo lo de la aleatoria

# Constantes del modelo y costos de la aleatoria para no repetirlos
from modelo import PA_POR_TURNO, MAX_PA, FILAS, COLUMNAS, COSTO_SIN_RUTA
from agentes import LADOS, COSTO_GRATIS, COSTO_COMPUERTA, COSTO_QUITAR_ESPORA
from agentes import COSTO_CRIATURA_A_ESPORA, COSTO_QUITAR_CRIATURA, COSTO_GOLPEAR_MURO


# Valor de cada una de las tareas
# Los aliens valen mas que las señales porque si se controlan las criaturas la estacion aguanta mas turnos

VALOR_EVACUAR = 100 # Llevar al hangar al piloto que esta escoltando
VALOR_PILOTO = 60 # Ir por un piloto que ya esta revelado
VALOR_SENAL = 40 # Ir a revelar una señal oculta
VALOR_CRIATURA_SENAL = 600 # Criatura junto a una señal o piloto
VALOR_ESPORA_CRIATURA = 300 # Espora junto a una criatura
VALOR_ALIEN_MURO = 240 # Criatura o espora junto a un muro dañado
VALOR_CRIATURA = 150 # Cualquier otra criatura
VALOR_ESPORA = 50 # Cualquier otra espora

# Roles de los agentes

NUM_RESCATADORES = 4 # Los ids 0 a 3 son rescatadores y 4 y 5 guardianes
PESO_ROL = 1.5 # Cada rol prefiere un poco sus propias tareas
TAREAS_RESCATE = ["evacuar", "piloto", "senal"] # Tareas del rescatador, las de los aliens son del guardian

MAX_ACCIONES = 40 # Maximo de acciones en un turno por seguridad

class EscuadronMejorado(Escuadron):
    #Constructor del agente EscuadronMejorado
    def __init__(self, model, id_escuadron, fila, col):
        super().__init__(model, id_escuadron, fila, col) # Crea los atributos de la aleatoria
        if id_escuadron < NUM_RESCATADORES:
            self.rol = "rescatador" # ids 0 a 3
        else:
            self.rol = "guardian" # ids 4 y 5
        self.rol_base = self.rol # Rol al que regresa despues de cambiar
        self.objetivo = None # Celda de su tarea
        self.tarea = "" # Tipo de tarea que tiene
        self.ruta = [] # Ruta que le da el modelo hacia su objetivo


    # Metodos de apoyo del agente Escuadron Mejorado -----------------------------------------------------------------

    # Regresa todas las celdas del tablero

    def todas_las_celdas(self):
        celdas = []
        for fila in range(FILAS + 2): # Filas de 0 a 7
            for col in range(COLUMNAS + 2): # Columnas de 0 a 9
                celdas.append((fila, col))
        return celdas

    # Regresa las celdas vecinas a las que se puede pasar

    def vecinas_abiertas(self, fila, col):
        vecinas = []
        for lado in LADOS:
            (fila2, col2) = self.model.vecina(fila, col, lado) # Celda de alado
            if self.model.es_valida(fila2, col2) and self.model.se_puede_pasar(fila, col, lado):
                vecinas.append((fila2, col2))
        return vecinas

    # Regresa el lado que lleva a la celda destino o -1 si no es vecina

    def lado_hacia(self, fila, col, destino):
        for lado in LADOS:
            if self.model.vecina(fila, col, lado) == destino:
                return lado
        return -1

    # Cuenta cuantas criaturas hay alrededor de la celda

    def criaturas_vecinas(self, fila, col):
        total = 0
        for (fila2, col2) in self.vecinas_abiertas(fila, col):
            if self.model.alien_en(fila2, col2) == "criatura":
                total += 1
        return total

    # Regresa True si hay una señal o piloto alrededor de la celda

    def junto_a_senal(self, fila, col):
        for (fila2, col2) in self.vecinas_abiertas(fila, col):
            if self.model.senal_en(fila2, col2) != "":
                return True
        return False

    # Regresa True si la celda tiene un muro dañado

    def junto_a_muro_danado(self, fila, col):
        for lado in LADOS:
            if self.model.danio_muro(fila, col, lado) == 1:
                return True
        return False

    # Regresa True si la ruta hasta la celda pasa por un muro

    def ruta_con_muro(self, fila, col):
        anterior = (self.fila, self.col) # Empieza en la celda del agente
        for siguiente in self.model.ruta(self.fila, self.col, fila, col, self.escoltando):
            lado = self.lado_hacia(anterior[0], anterior[1], siguiente)
            if self.model.hay_muro(anterior[0], anterior[1], lado):
                return True
            anterior = siguiente # Avanza al siguiente paso de la ruta
        return False


    # Percepcion para armar la lista de tareas -------------------------------------------------------

    # Regresa una lista de tareas donde cada una viene en una tupla con (tipo, celda, valor, urgencia)

    def tareas_posibles(self):
        tareas = []

        # Si esta escoltando su unica tarea es llevar al piloto al hangar
        if self.escoltando:
            for (fila, col) in self.todas_las_celdas():
                if not self.model.es_interior(fila, col):
                    tareas.append(("evacuar", (fila, col), VALOR_EVACUAR, 1))
            return tareas

        for (fila, col) in self.todas_las_celdas():
            senal = self.model.senal_en(fila, col) # para ver si hay una señal oculta, un piloto o nada
            alien = self.model.alien_en(fila, col) # para ver si es una espora o una criatura o simplemente nada

            # Señales y pilotos son mas urgentes si hay criaturas cerca
            if senal == "piloto":
                tareas.append(("piloto", (fila, col), VALOR_PILOTO, 1 + self.model.riesgo(fila, col)))
            elif senal == "oculta":
                tareas.append(("senal", (fila, col), VALOR_SENAL, 1 + self.model.riesgo(fila, col)))

            # Criaturas la mas importante es la que esta junto a una señal
            if alien == "criatura":
                if self.junto_a_senal(fila, col):
                    tareas.append(("criatura", (fila, col), VALOR_CRIATURA_SENAL, 1))
                elif self.junto_a_muro_danado(fila, col):
                    tareas.append(("criatura", (fila, col), VALOR_ALIEN_MURO, 1))
                else:
                    tareas.append(("criatura", (fila, col), VALOR_CRIATURA, 1))

            # Esporas son mas urgentes mientras mas criaturas tengan alado
            if alien == "espora":
                vecinas = self.criaturas_vecinas(fila, col)
                if vecinas > 0:
                    tareas.append(("espora", (fila, col), VALOR_ESPORA_CRIATURA, vecinas))
                elif self.junto_a_muro_danado(fila, col):
                    tareas.append(("espora", (fila, col), VALOR_ALIEN_MURO, 1))
                else:
                    tareas.append(("espora", (fila, col), VALOR_ESPORA, 1))

        return tareas


    # Para la toma de decisiones usamos la formula utilidad = valor x urgencia / costo en PA -----------------------------

    # Regresa cuantos PA le cuesta hacer la tarea llegar mas la accion final

    def costo_tarea(self, tipo, fila, col):
        if tipo in ["criatura", "espora"]:
            # A un alien no hay que entrar basta con que este en su celda o alado
            if (fila, col) in self.celdas_alcanzables():
                llegar = 0
            else:
                llegar = self.model.costo_ruta(self.fila, self.col, fila, col, self.escoltando)
            if tipo == "criatura":
                return llegar + COSTO_QUITAR_CRIATURA
            return llegar + COSTO_QUITAR_ESPORA
        # Señales, pilotos y hangar hay que llegar a la celda
        return self.model.costo_ruta(self.fila, self.col, fila, col, self.escoltando)

    # Escoge la tarea con mayor utilidad que no tenga otro agente

    def elegir_tarea(self):
        mejor = None
        mejor_utilidad = 0
        for (tipo, (fila, col), valor, urgencia) in self.tareas_posibles():
            # Si otro agente ya reclamo la tarea no la toma
            dueno = self.model.reclamada_por(fila, col)
            if dueno != -1 and dueno != self.id_escuadron:
                continue

            # Si no hay ruta hasta ahi no se puede hacer
            costo = self.costo_tarea(tipo, fila, col)
            if costo >= COSTO_SIN_RUTA:
                continue

            # Golpear muros suma daño al casco por eso solo lo hace si va escoltando
            if not self.escoltando and self.ruta_con_muro(fila, col):
                continue

            # Cada rol prefiere un poco sus propias tareas
            peso = 1
            if (self.rol == "rescatador") == (tipo in TAREAS_RESCATE):
                peso = PESO_ROL

            # utilidad = valor x urgencia / costo (el costo minimo es 1 para no dividir entre 0)
            utilidad = valor * urgencia * peso / max(costo, 1)
            if utilidad > mejor_utilidad:
                mejor_utilidad = utilidad
                mejor = (tipo, (fila, col))
        return mejor

    # Guarda la tarea que eligio y la reclama si es nueva

    def tomar_tarea(self, tipo, celda):
        if celda == self.objetivo and tipo == self.tarea:
            return # Si ya la tenia no la vuelve a reclamar
        self.tarea = tipo
        self.objetivo = celda
        if tipo == "evacuar":
            self.model.liberar(self) # Llevar al hangar no se reclama
            return
        (fila, col) = celda
        if self.model.reclamar(fila, col, self): # Si nadie la tenia se la queda
            self.model.agregar_evento("reclamar", self.id_escuadron, fila, col)

    # Suelta la tarea cuando la termina o ya no existe

    def soltar_tarea(self):
        self.model.liberar(self)
        self.objetivo = None
        self.tarea = ""
        self.ruta = []

    # Cambia el rol del agente y manda el evento

    def cambiar_rol(self, rol_nuevo):
        if self.rol != rol_nuevo:
            self.rol = rol_nuevo
            self.model.agregar_evento("cambiar_rol", self.id_escuadron, self.fila, self.col)


    # Acciones: percibir, elegir, reclamar, ruta y hacer UNA accion --------------------------------------------

    # Regresa la siguiente accion en una tupla (nombre, costo, datos) igual que en la aleatoria

    def decidir(self):
        # Escoltar si esta en un piloto y no lleva a nadie ( PA = 0 )
        if not self.escoltando and self.model.senal_en(self.fila, self.col) == "piloto":
            self.soltar_tarea() # Ya llego a su tarea
            self.cambiar_rol("rescatador") # Si es guardian se vuelve rescatador
            return ("escoltar", COSTO_GRATIS, None)

        # Elige la tarea con mayor utilidad y la reclama
        eleccion = self.elegir_tarea()
        if eleccion is None:
            self.soltar_tarea()
            return ("terminar_turno", COSTO_GRATIS, None)
        (tipo, celda) = eleccion
        self.tomar_tarea(tipo, celda)
        (fila, col) = celda

        # Si la tarea es un alien que ya alcanza lo ataca
        if tipo in ["criatura", "espora"] and celda in self.celdas_alcanzables():
            self.ruta = []
            return self.atacar(fila, col)

        # Si no le pide la ruta al modelo y da el primer paso
        self.ruta = self.model.ruta(self.fila, self.col, fila, col, self.escoltando)
        if len(self.ruta) == 0:
            return ("terminar_turno", COSTO_GRATIS, None)
        return self.paso_hacia(self.ruta[0])

    # Ataca al alien de la celda dependiendo de los PA que tenga

    def atacar(self, fila, col):
        alien = self.model.alien_en(fila, col)

        # Quitar espora ( PA = 1 )
        if alien == "espora" and self.pa >= COSTO_QUITAR_ESPORA:
            return ("quitar_espora", COSTO_QUITAR_ESPORA, (fila, col))

        if alien == "criatura":
            # Si no tiene criaturas alado la baja a una espora ( PA = 1 )
            if self.criaturas_vecinas(fila, col) == 0 and self.pa >= COSTO_CRIATURA_A_ESPORA:
                return ("criatura_a_espora", COSTO_CRIATURA_A_ESPORA, (fila, col))
            # Si tiene criaturas alado hay que quitarla completa ( PA = 2 )
            if self.pa >= COSTO_QUITAR_CRIATURA:
                return ("quitar_criatura", COSTO_QUITAR_CRIATURA, (fila, col))
            # Si solo le queda 1 PA la baja a espora
            if self.pa >= COSTO_CRIATURA_A_ESPORA:
                return ("criatura_a_espora", COSTO_CRIATURA_A_ESPORA, (fila, col))

        return ("terminar_turno", COSTO_GRATIS, None) # No le alcanzan los PA y los guarda

    # Avanza a la siguiente celda de la ruta haciendo la accion que toque

    def paso_hacia(self, siguiente):
        lado = self.lado_hacia(self.fila, self.col, siguiente)
        (fila2, col2) = siguiente

        # Si hay muro lo golpea, solo pasa cuando va escoltando ( PA = 2 )
        if self.model.hay_muro(self.fila, self.col, lado):
            if self.pa >= COSTO_GOLPEAR_MURO:
                return ("golpear_muro", COSTO_GOLPEAR_MURO, lado)
            return ("terminar_turno", COSTO_GRATIS, None)

        # Si hay compuerta cerrada la abre ( PA = 1 )
        if self.model.compuerta_en(self.fila, self.col, lado) == "cerrada":
            if self.pa >= COSTO_COMPUERTA:
                return ("abrir_compuerta", COSTO_COMPUERTA, lado)
            return ("terminar_turno", COSTO_GRATIS, None)

        # Si hay criatura en la siguiente celda la apaga antes de entrar para que no lo derriben
        if self.model.alien_en(fila2, col2) == "criatura":
            return self.atacar(fila2, col2)

        # Si el camino esta libre se mueve ( PA = 1 o 2 escoltando )
        if self.pa >= self.costo_mover():
            # Parada segura si con este paso se queda sin PA junto a criaturas y donde esta es seguro
            # mejor termina aqui su turno y guarda sus PA
            pa_despues = self.pa - self.costo_mover() # PA que le quedarian
            se_queda_sin_pa = pa_despues < self.costo_mover() # Ya no podria dar otro paso
            destino_peligroso = self.model.riesgo(fila2, col2) > 0 # Hay criaturas en el destino o alado
            aqui_seguro = self.model.riesgo(self.fila, self.col) == 0 # No hay criaturas cerca de donde esta
            if se_queda_sin_pa and destino_peligroso and aqui_seguro:
                return ("terminar_turno", COSTO_GRATIS, None)
            return ("mover", self.costo_mover(), lado)
        return ("terminar_turno", COSTO_GRATIS, None)

    # Suelta la tarea si ya la termino o si ya no existe

    def revisar_tarea(self):
        if not self.escoltando:
            self.cambiar_rol(self.rol_base) # Si ya no escolta regresa a su rol
        if self.objetivo is None:
            return
        (fila, col) = self.objetivo
        if self.tarea == "evacuar" and not self.escoltando:
            self.soltar_tarea() # Ya rescato al piloto o lo perdio
        elif self.tarea in ["criatura", "espora"] and self.model.alien_en(fila, col) != self.tarea:
            self.soltar_tarea() # El alien ya no esta o cambio
        elif self.tarea in ["senal", "piloto"] and self.model.senal_en(fila, col) == "":
            self.soltar_tarea() # La señal ya no esta


    # Turno completo ------------------------------------------------------------------------------------------------

    def jugar_turno(self):
        # Al empezar su turno recibe PA por el turno sin pasar del MAX PA
        self.pa = min(self.pa + PA_POR_TURNO, MAX_PA)
        # Cuando derriban a alguien solo dura el turno
        self.derribado = False

        # Si su tarea ya no existe la suelta
        self.revisar_tarea()

        # Decide y hace UNA accion a la vez y vuelve a calcular hasta terminar el turno
        for _ in range(MAX_ACCIONES):
            accion = self.decidir()
            self.ejecutar(accion) # El mismo ejecutar de la aleatoria
            self.revisar_tarea()

            # si elije terminar el turno, salimos del ciclo y guarda los PA que le sobren
            if accion[0] == "terminar_turno":
                break

        # Al final del turno guarda la ruta que le falta para que Unity la dibuje
        if self.objetivo is not None:
            (fila, col) = self.objetivo
            self.ruta = self.model.ruta(self.fila, self.col, fila, col, self.escoltando)