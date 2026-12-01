"""
Escuadron de mentira que solo termina turno. Sirve para probar el entorno
solo (dados, eclosiones, derribados) sin que los agentes cambien nada:
    python3 main_prueba.py --mentira

Autor: Gerardo Martínez Carbajal
"""

from mesa import Agent

from modelo import MAX_PA, PA_POR_TURNO


class EscuadronDeMentira(Agent):
    """Agente de prueba mientras Nico termina agentes.py: solo termina turno."""

    def __init__(self, model, id_escuadron, fila, col):
        super().__init__(model)
        self.id_escuadron = id_escuadron
        self.fila = fila
        self.col = col
        self.pa = 0  # recibe PA_POR_TURNO al empezar su turno
        self.escoltando = False
        self.derribado = False

    def jugar_turno(self):
        self.pa = min(self.pa + PA_POR_TURNO, MAX_PA)
        self.derribado = False
        self.model.agregar_evento("terminar_turno", self, self.fila, self.col)
