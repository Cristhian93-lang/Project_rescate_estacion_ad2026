"""
Comparación de estrategias con batch_run (datos comparativos de la rúbrica).

Autor: Gerardo Martínez Carbajal
Rama:  pre-release-0.3.0.2-modelo-mejorado

Corre ModeloEstacion con las estrategias "aleatoria" y "mejorada" (100
partidas o más de cada una, como el batch_run de MoneyModel/RobotSweep) y guarda
en docs/datos/:

    comparacion.csv    una fila por partida (salida cruda de batch_run)
    resumen.csv        promedios por estrategia (la tabla de las gráficas)
    resumen.png        las 5 métricas lado a lado
    resultados.png     cómo terminó cada partida (victoria / derrotas)
    victorias.png, rescatados.png, perdidos.png, danio.png, turnos.png

Uso (desde servidor/):
    python3 comparacion.py                       # 100 partidas por estrategia
    python3 comparacion.py --partidas 300        # más partidas
    python3 comparacion.py --estrategias aleatoria   # solo una (p. ej. para probar)
"""

import argparse
import inspect
import os
import textwrap

import matplotlib

matplotlib.use("Agg")  # sin ventana: solo guarda los PNG
import matplotlib.pyplot as plt  # noqa: E402
import pandas as pd  # noqa: E402
from mesa import batch_run  # noqa: E402

from modelo import MAX_DANIO, ModeloEstacion, clase_estrategia  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SALIDA = os.path.join(RAIZ, "docs", "datos")

ESTRATEGIAS = ["aleatoria", "mejorada"]

# Colores (paleta categórica validada para daltonismo): uno por estrategia y
# otros tres para el resultado de la partida.
COLOR_ESTRATEGIA = {"aleatoria": "#257de0", "mejorada": "#f47230"}
COLOR_RESULTADO = {"victoria": "#00b894", "derrota_perdidos": "#f2a600",
                   "derrota_casco": "#ee7fac"}
NOMBRE_RESULTADO = {"victoria": "Victoria", "derrota_perdidos": "Derrota: 4 perdidos",
                    "derrota_casco": "Derrota: casco (24)"}
TEXTO, TEXTO_SUAVE, REJILLA = "#1f1f1f", "#6b6b6b", "#e6e6e6"

# Métrica -> (título, unidad del eje, archivo)
METRICAS = {
    "Victoria": ("Victorias", "% de partidas ganadas", "victorias.png"),
    "Rescatados": ("Pilotos rescatados", "promedio por partida (meta 7)", "rescatados.png"),
    "Perdidos": ("Pilotos perdidos", "promedio por partida (límite 4)", "perdidos.png"),
    "Danio": ("Daño al casco", f"promedio por partida (límite {MAX_DANIO})", "danio.png"),
    "Turnos": ("Duración", "turnos promedio por partida", "turnos.png"),
}


# ---------------------------------------------------------------------------
# Simulación
# ---------------------------------------------------------------------------
def correr(estrategias, partidas, max_pasos, semilla, procesos):
    """batch_run con las estrategias; regresa un DataFrame con una fila por partida."""
    for estrategia in estrategias:
        clase_estrategia(estrategia)  # falla aquí, con mensaje claro, si falta la clase

    opciones = {}
    if "rng" in inspect.signature(batch_run).parameters:
        # Mesa 3.1+: una semilla por iteración -> resultados repetibles, y las dos
        # estrategias juegan con las mismas semillas (comparación justa).
        opciones["rng"] = [semilla + i for i in range(partidas)]
    else:
        opciones["iterations"] = partidas  # Mesa 3.0

    resultados = batch_run(
        ModeloEstacion,
        parameters={"estrategia": estrategias},
        number_processes=procesos,
        data_collection_period=-1,  # solo el final de cada partida
        max_steps=max_pasos,
        display_progress=True,
        **opciones,
    )
    return pd.DataFrame(resultados)


def _wilson(exitos, n, z=1.96):
    """Intervalo de 95 % de Wilson para una proporción (en %).

    Para porcentajes cerca de 0 o 100 la fórmula normal da intervalos
    simétricos que se salen de [0, 100]; Wilson no.
    """
    if n == 0:
        return 0.0, 0.0
    p = exitos / n
    centro = (p + z * z / (2 * n)) / (1 + z * z / n)
    margen = z * ((p * (1 - p) / n + z * z / (4 * n * n)) ** 0.5) / (1 + z * z / n)
    return 100 * max(0.0, centro - margen), 100 * min(1.0, centro + margen)


def resumir(datos):
    """Promedio, desviación estándar e intervalo de 95 % por estrategia."""
    filas = []
    for estrategia, grupo in datos.groupby("estrategia", sort=False):
        n = len(grupo)
        fila = {"estrategia": estrategia, "partidas": n}
        for metrica in METRICAS:
            valores = grupo[metrica] * (100 if metrica == "Victoria" else 1)
            promedio = valores.mean()
            desv = valores.std(ddof=1) if n > 1 else 0.0
            if metrica == "Victoria":
                inferior, superior = _wilson(int(grupo[metrica].sum()), n)
            else:
                margen = 1.96 * desv / n ** 0.5
                inferior, superior = promedio - margen, promedio + margen
            fila[f"{metrica}_prom"] = promedio
            fila[f"{metrica}_desv"] = desv
            fila[f"{metrica}_ic95_inf"] = inferior
            fila[f"{metrica}_ic95_sup"] = superior
        for resultado in COLOR_RESULTADO:
            fila[f"pct_{resultado}"] = 100 * (grupo["Resultado"] == resultado).mean()
        filas.append(fila)
    return pd.DataFrame(filas)


# ---------------------------------------------------------------------------
# Gráficas
# ---------------------------------------------------------------------------
def _estilo(ax):
    for lado in ("top", "right", "left"):
        ax.spines[lado].set_visible(False)
    ax.spines["bottom"].set_color(TEXTO_SUAVE)
    ax.tick_params(colors=TEXTO_SUAVE, length=0)
    ax.yaxis.grid(True, color=REJILLA, linewidth=0.8)
    ax.set_axisbelow(True)


def _barras(ax, resumen, metrica):
    titulo, unidad, _ = METRICAS[metrica]
    nombres = list(resumen["estrategia"])
    promedios = list(resumen[f"{metrica}_prom"])
    superiores = list(resumen[f"{metrica}_ic95_sup"])
    errores = [[p - i for p, i in zip(promedios, resumen[f"{metrica}_ic95_inf"])],
               [s - p for p, s in zip(promedios, superiores)]]
    colores = [COLOR_ESTRATEGIA.get(n, TEXTO_SUAVE) for n in nombres]
    posiciones = range(len(nombres))
    ax.bar(posiciones, promedios, width=0.55, color=colores,
           yerr=errores, error_kw={"ecolor": TEXTO_SUAVE, "elinewidth": 1.2, "capsize": 4})
    tope = max(superiores) or 1
    for x, p, sup in zip(posiciones, promedios, superiores):
        texto = f"{p:.0f} %" if metrica == "Victoria" else f"{p:.1f}"
        ax.text(x, sup + tope * 0.03, texto, ha="center", va="bottom",
                color=TEXTO, fontsize=11, fontweight="bold")
    ax.set_xticks(list(posiciones), [n.capitalize() for n in nombres], color=TEXTO)
    ax.set_ylim(0, tope * 1.2)
    ax.set_title(titulo, loc="left", color=TEXTO, fontsize=12, fontweight="bold")
    ax.set_ylabel(unidad, color=TEXTO_SUAVE, fontsize=9)
    _estilo(ax)


def _pie(fig, resumen):
    partidas = ", ".join(f"{r.estrategia}: {r.partidas}" for r in resumen.itertuples())
    texto = (f"Partidas por estrategia ({partidas}). "
             "Las líneas son el intervalo de 95 %.")
    ancho = int(fig.get_figwidth() * 15)  # ~caracteres que caben a 8 pt
    fig.text(0.01, 0.01, textwrap.fill(texto, ancho), color=TEXTO_SUAVE,
             fontsize=8, va="bottom")


def graficar(resumen, salida):
    archivos = []
    # Una gráfica por métrica (para la presentación)
    for metrica, (_, _, archivo) in METRICAS.items():
        fig, ax = plt.subplots(figsize=(4.2, 3.8), dpi=150)
        _barras(ax, resumen, metrica)
        fig.tight_layout(rect=(0, 0.09, 1, 1))
        _pie(fig, resumen)
        fig.savefig(os.path.join(salida, archivo))
        plt.close(fig)
        archivos.append(archivo)

    # Todas juntas
    fig, ejes = plt.subplots(1, len(METRICAS), figsize=(17, 3.9), dpi=150)
    for ax, metrica in zip(ejes, METRICAS):
        _barras(ax, resumen, metrica)
    fig.suptitle("Estrategia aleatoria vs. mejorada", x=0.01, ha="left",
                 color=TEXTO, fontsize=14, fontweight="bold")
    fig.tight_layout(rect=(0, 0.05, 1, 0.94))
    _pie(fig, resumen)
    fig.savefig(os.path.join(salida, "resumen.png"))
    plt.close(fig)
    archivos.append("resumen.png")

    # Cómo terminaron las partidas: barra 100 % apilada por estrategia
    fig, ax = plt.subplots(figsize=(8, 1.6 + 0.7 * len(resumen)), dpi=150)
    nombres = list(resumen["estrategia"])
    for y, fila in enumerate(resumen.itertuples()):
        izquierda = 0.0
        for resultado, color in COLOR_RESULTADO.items():
            pct = getattr(fila, f"pct_{resultado}")
            if pct <= 0:
                continue
            ax.barh(y, pct, left=izquierda, height=0.55, color=color,
                    edgecolor="white", linewidth=2)
            if pct >= 6:
                ax.text(izquierda + pct / 2, y, f"{pct:.0f} %", ha="center",
                        va="center", color=TEXTO, fontsize=10, fontweight="bold")
            izquierda += pct
    ax.set_yticks(range(len(nombres)), [n.capitalize() for n in nombres], color=TEXTO)
    ax.invert_yaxis()
    ax.set_xlim(0, 100)
    ax.set_xlabel("% de partidas", color=TEXTO_SUAVE, fontsize=9)
    ax.set_title("Cómo terminó cada partida", loc="left", color=TEXTO,
                 fontsize=12, fontweight="bold", pad=26)
    manijas = [plt.Rectangle((0, 0), 1, 1, color=c) for c in COLOR_RESULTADO.values()]
    # Leyenda entre el título y las barras
    ax.legend(manijas, NOMBRE_RESULTADO.values(), ncol=3, frameon=False,
              loc="lower left", bbox_to_anchor=(0, 1.0), borderaxespad=0.2,
              fontsize=9, labelcolor=TEXTO)
    _estilo(ax)
    ax.yaxis.grid(False)
    ax.xaxis.grid(True, color=REJILLA, linewidth=0.8)
    fig.tight_layout()
    fig.savefig(os.path.join(salida, "resultados.png"), bbox_inches="tight")
    plt.close(fig)
    archivos.append("resultados.png")
    return archivos


# ---------------------------------------------------------------------------
def main():
    parser = argparse.ArgumentParser(description="Compara las estrategias con batch_run")
    parser.add_argument("--partidas", type=int, default=100, help="partidas por estrategia")
    parser.add_argument("--max-pasos", type=int, default=500, help="tope de turnos por partida")
    parser.add_argument("--semilla", type=int, default=0, help="semilla de la primera partida")
    parser.add_argument("--procesos", type=int, default=1,
                        help="procesos en paralelo para batch_run (1 = sin paralelo)")
    parser.add_argument("--estrategias", nargs="+", default=ESTRATEGIAS, choices=ESTRATEGIAS)
    parser.add_argument("--salida", default=SALIDA, help="carpeta para el CSV y las gráficas")
    args = parser.parse_args()

    os.makedirs(args.salida, exist_ok=True)
    try:
        for estrategia in args.estrategias:
            clase_estrategia(estrategia)
    except ValueError as error:
        parser.exit(1, f"No se puede comparar: {error}\n"
                       "Prueba con --estrategias aleatoria mientras tanto.\n")
    datos = correr(args.estrategias, args.partidas, args.max_pasos, args.semilla, args.procesos)
    datos.to_csv(os.path.join(args.salida, "comparacion.csv"), index=False)

    resumen = resumir(datos)
    resumen.round(3).to_csv(os.path.join(args.salida, "resumen.csv"), index=False)
    archivos = graficar(resumen, args.salida)

    columnas = ["estrategia", "partidas"] + [f"{m}_prom" for m in METRICAS]
    print("\n" + resumen[columnas].round(2).to_string(index=False))
    print(f"\nGuardado en {os.path.relpath(args.salida, RAIZ)}/: comparacion.csv, "
          f"resumen.csv, {', '.join(archivos)}")


if __name__ == "__main__":
    main()
