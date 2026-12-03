"""
Análisis de sensibilidad de la estrategia mejorada: ¿por qué esos valores y no otros?

Rama:  pre-release-0.3.0.8-utilidad

Cambia UN parámetro a la vez (los demás se quedan en el valor elegido) y juega
las mismas partidas (mismas semillas) con cada valor:

    LAMBDA            peso del riesgo en Dijkstra (modelo.py)
    PESO_ROL          cuánto prefiere cada rol sus propias tareas
    NUM_RESCATADORES  cuántos de los 6 agentes son rescatadores (el resto, guardianes)
    FACTOR_AMENAZAS   multiplica los valores de las tareas de aliens (criaturas y
                      esporas) frente a las de rescate: 1 = los valores elegidos

Guarda en docs/datos/:
    sensibilidad.csv  una fila por (parámetro, valor) con victorias y promedios
    sensibilidad.png  % de victorias contra cada valor (el elegido marcado)

Uso (desde servidor/):
    python3 sensibilidad.py                     # 200 partidas por valor
    python3 sensibilidad.py --partidas 50       # más rápido para probar
"""

import argparse
import os
from multiprocessing import Pool

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import pandas as pd  # noqa: E402

import agentes  # noqa: E402,F401  (primero: agentes importa agentes_mejorados al final)
import agentes_mejorados  # noqa: E402
import modelo  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SALIDA = os.path.join(RAIZ, "docs", "datos")

VALORES_ALIENS = ["VALOR_CRIATURA_SENAL", "VALOR_ESPORA_CRIATURA", "VALOR_ALIEN_MURO",
                  "VALOR_CRIATURA", "VALOR_ESPORA"]
ORIGINAL_ALIENS = {nombre: getattr(agentes_mejorados, nombre) for nombre in VALORES_ALIENS}

# Parámetro -> (valores a probar, valor elegido, descripción para la gráfica)
PARAMETROS = {
    "LAMBDA": ([0, 0.5, 1, 2, 4], modelo.LAMBDA, "Peso del riesgo en Dijkstra (λ)"),
    "PESO_ROL": ([1.0, 1.5, 2.0, 3.0], agentes_mejorados.PESO_ROL, "Preferencia por las tareas del rol"),
    "NUM_RESCATADORES": ([2, 3, 4, 5, 6], agentes_mejorados.NUM_RESCATADORES, "Rescatadores (de 6 agentes)"),
    "FACTOR_AMENAZAS": ([0.25, 0.5, 1, 2, 4], 1, "Valor de los aliens × factor"),
}


def configurar(parametro, valor):
    """Pone los valores elegidos y cambia solo `parametro`."""
    modelo.LAMBDA = PARAMETROS["LAMBDA"][1]
    agentes_mejorados.PESO_ROL = PARAMETROS["PESO_ROL"][1]
    agentes_mejorados.NUM_RESCATADORES = PARAMETROS["NUM_RESCATADORES"][1]
    for nombre, original in ORIGINAL_ALIENS.items():
        setattr(agentes_mejorados, nombre, original)

    if parametro == "LAMBDA":
        modelo.LAMBDA = valor
    elif parametro == "PESO_ROL":
        agentes_mejorados.PESO_ROL = valor
    elif parametro == "NUM_RESCATADORES":
        agentes_mejorados.NUM_RESCATADORES = valor
    elif parametro == "FACTOR_AMENAZAS":
        for nombre, original in ORIGINAL_ALIENS.items():
            setattr(agentes_mejorados, nombre, original * valor)


def jugar(tarea):
    """Juega una partida con un valor del parámetro y regresa el resultado."""
    parametro, valor, semilla, max_pasos = tarea
    configurar(parametro, valor)
    m = modelo.ModeloEstacion(estrategia="mejorada", rng=semilla)
    pasos = 0
    while m.running and pasos < max_pasos:
        m.step()
        pasos += 1
    return {"parametro": parametro, "valor": valor, "semilla": semilla,
            "Victoria": int(m.estado_partida == "victoria"), "Rescatados": m.rescatados,
            "Perdidos": m.perdidos, "Danio": min(m.danio, modelo.MAX_DANIO), "Turnos": m.turno}


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--partidas", type=int, default=200, help="partidas por valor")
    parser.add_argument("--semilla", type=int, default=0, help="semilla de la primera partida")
    parser.add_argument("--max-pasos", type=int, default=500)
    parser.add_argument("--procesos", type=int, default=os.cpu_count() or 1)
    args = parser.parse_args()

    tareas = [(p, v, args.semilla + i, args.max_pasos)
              for p, (valores, _, _) in PARAMETROS.items() for v in valores for i in range(args.partidas)]
    with Pool(args.procesos) as pool:
        filas = pool.map(jugar, tareas, chunksize=20)

    datos = pd.DataFrame(filas)
    resumen = (datos.groupby(["parametro", "valor"], sort=False)
               .agg(partidas=("Victoria", "size"), victorias_pct=("Victoria", lambda s: 100 * s.mean()),
                    rescatados=("Rescatados", "mean"), perdidos=("Perdidos", "mean"),
                    danio=("Danio", "mean"), turnos=("Turnos", "mean"))
               .reset_index())
    resumen["elegido"] = [v == PARAMETROS[p][1] for p, v in zip(resumen["parametro"], resumen["valor"])]
    os.makedirs(SALIDA, exist_ok=True)
    resumen.round(2).to_csv(os.path.join(SALIDA, "sensibilidad.csv"), index=False)
    print(resumen.round(2).to_string(index=False))

    fig, ejes = plt.subplots(1, len(PARAMETROS), figsize=(4 * len(PARAMETROS), 3.6), sharey=True)
    for ax, (p, (valores, elegido, titulo)) in zip(ejes, PARAMETROS.items()):
        parte = resumen[resumen["parametro"] == p]
        etiquetas = [f"{v:g}" for v in parte["valor"]]
        colores = ["#f47230" if v == elegido else "#b8c4d0" for v in parte["valor"]]
        ax.bar(etiquetas, parte["victorias_pct"], color=colores)
        for x, y in enumerate(parte["victorias_pct"]):
            ax.text(x, y + 1, f"{y:.0f}%", ha="center", fontsize=9, color="#1f1f1f")
        ax.set_title(titulo, fontsize=10)
        for lado in ("top", "right"):
            ax.spines[lado].set_visible(False)
    ejes[0].set_ylabel(f"% de victorias ({args.partidas} partidas por valor)")
    fig.suptitle("Sensibilidad de la estrategia mejorada (naranja = valor elegido)", fontsize=12)
    fig.tight_layout()
    fig.savefig(os.path.join(SALIDA, "sensibilidad.png"), dpi=150)
    print("Guardado en", SALIDA)


if __name__ == "__main__":
    main()
