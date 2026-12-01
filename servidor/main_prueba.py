"""
Juega una partida completa sin Unity e imprime cómo va.

Autor: Gerardo Martínez Carbajal
Rama:  pre-release-0.2.0.2-servidor

Uso:
    python3 main_prueba.py                          # estrategia aleatoria
    python3 main_prueba.py --estrategia mejorada    # estrategia mejorada
    python3 main_prueba.py --mentira                # escuadrón que solo termina turno
    python3 main_prueba.py --seed 7 --mapa # semilla fija y dibuja el tablero
    python3 main_prueba.py --partidas 100  # solo el resumen de muchas partidas
"""

import argparse
import json
from collections import Counter

from escuadron_mentira import EscuadronDeMentira
from modelo import ARRIBA, COLUMNAS, DERECHA, FILAS, IZQUIERDA, ModeloEstacion


def revisar_json(estado):
    """Que Unity lo pueda leer: json válido y sin None."""
    texto = json.dumps(estado)
    assert "null" not in texto, "get_state() trae None"
    return texto


def dibujar(modelo):
    """Tablero en texto: C criatura, e espora, ? señal oculta, P piloto, números = agentes."""
    lineas = []
    for fila in range(FILAS + 2):
        arriba, centro = "", ""
        for col in range(COLUMNAS + 2):
            muro_arriba = modelo.hay_muro(fila, col, ARRIBA)
            comp = modelo.compuerta_en(fila, col, ARRIBA)
            arriba += "+" + ("---" if muro_arriba else {"cerrada": "=D=", "abierta": " d ",
                                                       "destruida": " x "}.get(comp, "   "))
            izq = modelo.hay_muro(fila, col, IZQUIERDA)
            comp = modelo.compuerta_en(fila, col, IZQUIERDA)
            borde = "|" if izq else {"cerrada": "D", "abierta": "d", "destruida": "x"}.get(comp, " ")
            ids = "".join(str(a.id_escuadron) for a in modelo.agentes_en(fila, col))
            marca = {"criatura": "C", "espora": "e"}.get(modelo.alien_en(fila, col), "")
            marca += {"oculta": "?", "piloto": "P"}.get(modelo.senal_en(fila, col), "")
            centro += borde + (ids + marca)[:3].center(3)
        lineas += [arriba + "+", centro + ("|" if modelo.hay_muro(fila, COLUMNAS + 1, DERECHA) else " ")]
    return "\n".join(lineas)


def jugar(seed, estrategia, usar_mentira, mostrar_mapa, max_turnos, verbose=True):
    clase = EscuadronDeMentira if usar_mentira else None  # None: la elige el modelo
    modelo = ModeloEstacion(estrategia=estrategia, rng=seed, clase_escuadron=clase)
    revisar_json(modelo.get_state())
    if verbose:
        nombre = "de mentira" if usar_mentira else estrategia
        print(f"Partida con estrategia {nombre}, seed={seed}")
        if mostrar_mapa:
            print(dibujar(modelo))

    while modelo.estado_partida == "jugando" and modelo.turno < max_turnos:
        modelo.step()
        estado = modelo.get_state()
        revisar_json(estado)
        if verbose:
            tipos = Counter(e["tipo"] for e in estado["eventos"])
            resumen = ", ".join(f"{t} x{n}" if n > 1 else t for t, n in tipos.items())
            print(f"T{estado['turno']:>3} ag{estado['agente_turno']} | "
                  f"resc {estado['rescatados']} perd {estado['perdidos']} "
                  f"danio {estado['danio']:>2} | aliens {len(estado['aliens']):>2} "
                  f"senales {len(estado['senales'])} | {resumen}")
            if mostrar_mapa:
                print(dibujar(modelo))

    if verbose:
        print(f"\nResultado: {modelo.estado_partida} en {modelo.turno} turnos "
              f"(rescatados {modelo.rescatados}, perdidos {modelo.perdidos}, danio {modelo.danio})")
    return modelo


def main():
    parser = argparse.ArgumentParser(description="Partida de prueba sin Unity")
    parser.add_argument("--seed", type=int, default=None)
    parser.add_argument("--estrategia", default="aleatoria", choices=["aleatoria", "mejorada"])
    parser.add_argument("--mentira", action="store_true", help="usar el Escuadron de mentira")
    parser.add_argument("--mapa", action="store_true", help="dibujar el tablero cada turno")
    parser.add_argument("--max-turnos", type=int, default=1000)
    parser.add_argument("--partidas", type=int, default=1, help="jugar varias y solo dar el resumen")
    args = parser.parse_args()

    if args.partidas == 1:
        jugar(args.seed, args.estrategia, args.mentira, args.mapa, args.max_turnos)
        return

    resultados = Counter()
    turnos = []
    for i in range(args.partidas):
        seed = None if args.seed is None else args.seed + i
        modelo = jugar(seed, args.estrategia, args.mentira, False, args.max_turnos,
                       verbose=False)
        resultados[modelo.estado_partida] += 1
        turnos.append(modelo.turno)
    print(f"{args.partidas} partidas: {dict(resultados)}; "
          f"turnos promedio {sum(turnos) / len(turnos):.1f}")


if __name__ == "__main__":
    main()
