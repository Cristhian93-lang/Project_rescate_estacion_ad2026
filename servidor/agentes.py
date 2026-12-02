# Estrategia Aleatoria para los agentes del escuadron.



from mesa import Agent

#Constantes de los agentes.

# Constantes de los agentes: se importan de modelo.py para que siempre sean iguales.
from modelo import ARRIBA, IZQUIERDA, ABAJO, DERECHA, PA_POR_TURNO, MAX_PA

LADOS = [ARRIBA, IZQUIERDA, ABAJO, DERECHA] # La lista de los 4 lados de las celdas


# Costos para cada uno de los PA 
COSTO_MOVER = 1
COSTO_MOVER_ESCOLTANDO = 2
COSTO_COMPUERTA = 1 
COSTO_QUITAR_ESPORA = 1
COSTO_CRIATURA_A_ESPORA = 1
COSTO_QUITAR_CRIATURA = 2
COSTO_GOLPEAR_MURO = 2
COSTO_GRATIS = 0 # Escoltar y terminar turno no cuestan PA

class Escuadron(Agent):
    #Constructor del agente Escuadron
    def __init__(self, model, id_escuadron, fila, col):
        super().__init__(model)
        self.id_escuadron = id_escuadron
        self.fila = fila # Fila en la que se encuentra el agente
        self.col = col # Columna en la que se encuentra el agente
        self.pa = 0 # Puntos de acción que tiene el agente
        self.escoltando = False # True si lleva el piloto
        self.derribado = False # True solo en el turno que lo derriban


    # Metodos de apoyo del agente Escuadron -----------------------------------------------------------------

    # Regresa cuanto le cuesta moverse

    def costo_mover(self):
        if self.escoltando:
            return COSTO_MOVER_ESCOLTANDO
        else:
            return COSTO_MOVER

    # Regresa las celdas donde el agente puede atacar aliens

    def celdas_alcanzables(self):
        celdas = [(self.fila, self.col)] # Celda donde se encuentra el agente
        for lado in LADOS:
            (fila2, col2) = self.model.vecina(self.fila, self.col, lado) # Celda de alado
            if self.model.es_valida(fila2, col2) and self.model.se_puede_pasar(self.fila, self.col, lado):
                celdas.append((fila2, col2))  # Agregar la celda vecina a la lista de celdas de ataque
        return celdas


    # Preparacion: armar la lista de acciones validas -------------------------------------------------------

    # Regresa una lista de acciones la cual el agente puede hacer y pagar en ese momento 
    # Cada accion viene en una tupla con (nombre, costo, datos) donde datos es el lado o la celda para los alines

    def acciones_validas(self):
        acciones = []

        # Terminar su turno simpre es valida y no cuesta nada
        acciones.append(("terminar_turno", COSTO_GRATIS, None))

        # Escoltar si en la celda ya ahi un piloto revelado y no esta escoltando a nadie 
        if not self.escoltando and self.model.senal_en(self.fila, self.col) == "piloto":
            acciones.append(("escoltar", COSTO_GRATIS, None))

        # Acciones que dependen de cada uno de los lados de su celda

        for lado in LADOS:
            (fila2, col2) = self.model.vecina(self.fila, self.col, lado) 

            # Si la velda no exite es decir se sale del tablero no hay nada que hacer
            if not self.model.es_valida(fila2, col2):
                continue

            # Moverse si se puede pasar o si le alcanzan los PA 
            if self.model.se_puede_pasar(self.fila, self.col, lado) and self.pa >= self.costo_mover():
                # Escoltando no puede moverse a una celda que contenga un creatura
                if not (self.escoltando and self.model.alien_en(fila2, col2) == "criatura"):
                    acciones.append(("mover", self.costo_mover(), lado))

            # Compuertas las que estan cerradas se pueden abrir y las que estan abiertas cerrar
            # Si esta "destruida" ya no ocurre ninguna de estas acciones

            estado = self.model.compuerta_en(self.fila, self.col, lado)
            if estado == "cerrada" and self.pa >= COSTO_COMPUERTA:
                acciones.append(("abrir_compuerta", COSTO_COMPUERTA, lado))
            elif estado == "abierta" and self.pa >= COSTO_COMPUERTA:
                acciones.append(("cerrar_compuerta", COSTO_COMPUERTA, lado))

            # Golpear muro si es que esta dañado o sano en ese lado y le alcanzan los PA

            if self.model.hay_muro(self.fila, self.col, lado) and self.pa >= COSTO_GOLPEAR_MURO:
                acciones.append(("golpear_muro", COSTO_GOLPEAR_MURO, lado))

        # Acciones sobre los alienes en sus celdas

        for (fila2, col2) in self.celdas_alcanzables():
            alien = self.model.alien_en(fila2, col2) # para ver si es una espora o una criatura o simplemente nada

            if alien == "espora" and self.pa >= COSTO_QUITAR_ESPORA:
                acciones.append(("quitar_espora", COSTO_QUITAR_ESPORA, (fila2, col2)))

            if alien == "criatura":
                if self.pa >= COSTO_CRIATURA_A_ESPORA:
                    acciones.append(("criatura_a_espora", COSTO_CRIATURA_A_ESPORA, (fila2, col2)))
                if self.pa >= COSTO_QUITAR_CRIATURA:
                    acciones.append(("quitar_criatura", COSTO_QUITAR_CRIATURA, (fila2, col2)))
    
        return acciones

    # Acciones cada uno de los agentes registra sus PA que tiene y sus eventos --------------------------------------------

    # Que el agente se pueda mover a su celda vecia en la direcion de "lado"

    def mover(self, lado):
        (fila2, col2) = self.model.vecina(self.fila, self.col, lado) # Celda Destino
        self.pa -= self.costo_mover() # Para ver si se cobra 1 o 2 PA
        self.fila = fila2 # Actualiza la fila en la que se encuentra el agente
        self.col = col2 # Actualiza la columan en la que se encuentra el agente

        # (x, y) = (col, fila) por eso van al revez
        self.model.grid.move_agent(self, (self.col, self.fila))
        self.model.agregar_evento("mover", self.id_escuadron, self.fila, self.col)
        # Al entrar a una celda se puede llegar a relevar y recatar de forma automatica
        self.revisar_celda()

    # Acciones automaticas al entrar a una celda  ( PA = 0 )

    def revisar_celda(self):
        # Revelar si es que hay una señal oculta, se revea solo al entrar.
        if self.model.senal_en(self.fila, self.col) == "oculta":
            #El modelo regresa piloto o vacio si es vacio el propio modelo lo quita del tablero 
            self.model.revelar_senal(self.fila, self.col)
            self.model.agregar_evento("revelar", self.id_escuadron, self.fila, self.col)

        # Rescatar si el va escoltado y llega afuera del hangar el piloto queda a salvo
        if self.escoltando and not self.model.es_interior(self.fila, self.col):
            self.model.rescatar_piloto()  # El model suma 1 a recatados
            self.escoltando = False
            self.model.agregar_evento("rescatar", self.id_escuadron, self.fila, self.col)

    # Empieza a escoltar al piloto a su celada ( PA = 0 )

    def escoltar(self):
        self.model.tomar_piloto(self.fila, self.col) # El modelo quita al piloto del tablero
        self.escoltando = True # ahora lo lleva el agente
        self.model.agregar_evento("escoltar", self.id_escuadron, self.fila, self.col)

    # Abrir o cerrar la compuerta dependiendo del lado  ( PA = 1 )

    # Nuevo estado = abierta o cerrada
    # Tipo evento = abrir compuerta o cerrar compuerta

    def cambiar_compuerta(self, lado, estado_nuevo, tipo_evento):
        (fila2, col2) = self.model.vecina(self.fila, self.col, lado) # La otra celda que une la compuerta
        self.pa -= COSTO_COMPUERTA
        self.model.cambiar_compuerta(self.fila, self.col, lado, estado_nuevo)

        # El evento lleva las dos celdas que conforman la compuerta
        self.model.agregar_evento(tipo_evento, self.id_escuadron, self.fila, self.col, fila2, col2)

    # Quitar una espora de una celda ( PA = 1 )

    def quitar_espora(self, fila, col):
        self.pa -= COSTO_QUITAR_ESPORA
        self.model.quitar_alien(fila, col)
        self.model.agregar_evento("quitar_espora", self.id_escuadron, fila, col)

    # Covierte a una criatura en una celda a una espora ( PA = 1 )

    def criatura_a_espora(self, fila, col):
        self.pa -= COSTO_CRIATURA_A_ESPORA
        self.model.criatura_a_espora(fila, col)
        self.model.agregar_evento("criatura_a_espora", self.id_escuadron, fila, col)

    # Quitar una critura por completo de la celda ( PA = 2 )

    def quitar_criatura(self, fila, col):
        self.pa -= COSTO_QUITAR_CRIATURA
        self.model.quitar_alien(fila, col)
        self.model.agregar_evento("quitar_criatura", self.id_escuadron, fila, col)

    # Golpear el muro por el lado indicado. ( PA = 2 ) 

    def golpear_muro(self, lado):
        (fila2, col2) = self.model.vecina(self.fila, self.col, lado)
        self.pa -= COSTO_GOLPEAR_MURO
        self.model.golpear_muro(self.fila, self.col, lado)
        # El evento lleva las dos celdas que separa el muro
        self.model.agregar_evento("golpear_muro", self.id_escuadron, self.fila, self.col, fila2, col2)

    # Terminar turno PA 0

    def terminar_turno(self):
        self.model.agregar_evento("terminar_turno", self.id_escuadron, self.fila, self.col)

    # Ejecuta la accion que elijio 

    def ejecutar(self, accion):
        (nombre, costo, datos) = accion

        if nombre == "mover":
            self.mover(datos) # datos = lado
        elif nombre == "escoltar":
            self.escoltar()
        elif nombre == "abrir_compuerta":
            self.cambiar_compuerta(datos, "abierta", "abrir_compuerta")
        elif nombre == "cerrar_compuerta":
            self.cambiar_compuerta(datos, "cerrada", "cerrar_compuerta")
        elif nombre == "quitar_espora":
            (fila, col) = datos # datos = celda del alien
            self.quitar_espora(fila, col)
        elif nombre == "criatura_a_espora":
            (fila, col) = datos
            self.criatura_a_espora(fila, col)
        elif nombre == "quitar_criatura":
            (fila, col) = datos
            self.quitar_criatura(fila, col)
        elif nombre == "golpear_muro":
            self.golpear_muro(datos) # datos = lado
        elif nombre == "terminar_turno":
            self.terminar_turno()

    # Turno completo ------------------------------------------------------------------------------------------------

    def jugar_turno(self):
        # Al empezar su turno recibe PA por el turno sin pasar del MAX PA
        self.pa = min(self.pa + PA_POR_TURNO, MAX_PA)
        # Cuando derriban a alguien solo dura el turno
        self.derribado = False

        # Mientras tenga PA esoge una accion valida al azar y la ejecuta

        while self.pa > 0:
            acciones = self.acciones_validas()
            accion = self.random.choice(acciones)
            self.ejecutar(accion)

            # si elije terminar el turno, salimos del ciclo y guarda los PA que le sobren
            if accion[0] == "terminar_turno":
                break


# La estrategia mejorada está en agentes_mejorados.py. La importamos aquí al final (cuando Escuadron
# ya existe) porque el modelo busca las dos clases dentro de agentes.py (ESTRATEGIAS en modelo.py).
from agentes_mejorados import EscuadronMejorado