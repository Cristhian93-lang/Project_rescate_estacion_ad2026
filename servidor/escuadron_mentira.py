"""
Escuadron de mentira para probar el modelo y el servidor mientras
agentes.py (Nico) no esté listo. Solo termina turno.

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


def clase_escuadron():
    """Regresa agentes.Escuadron si ya existe; si no, el de mentira."""
    try:
        from agentes import Escuadron
        return Escuadron, "agentes.Escuadron"
    except ModuleNotFoundError as error:
        if error.name != "agentes":
            raise  # el error viene de adentro de agentes.py: que se vea
        return EscuadronDeMentira, "de mentira (no se encontró agentes.py)"
