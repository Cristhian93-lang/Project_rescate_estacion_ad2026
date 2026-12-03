# Rescate en la Estación Orión-7

Proyecto de Multiagentes del equipo 7.

Simulación multiagente basada en *Flash Point: Fire Rescue* (reglas de la versión familiar),
con temática de ciencia ficción: un escuadrón de rescate entra a una estación espacial
infestada por una especie parásita para sacar a los pilotos de los Prototipos M
antes de que el casco se despresurice.

## Historia
**Orión-7** es el laboratorio de la Alianza, una coalición de especies alienígenas que desarrolla
los **Prototipos M**: trajes de combate que solo sus pilotos pueden manejar, diseñados para defender la galaxia.

Durante una prueba, una muestra de una **especie parásita** escapa de su contenedor. Sus **esporas**
se esparcen por los ductos y eclosionan en **criaturas** que destrozan los mamparos. Los Prototipos
se apagan por seguridad, con sus pilotos atrapados adentro.

El **Escuadrón de Rescate** de la Alianza entra desde el hangar para reactivar a los pilotos y
escoltarlos a la salida antes de que la estación se despresurice. Si se pierden 4 pilotos, la Alianza
pierde su proyecto; si se rescatan 7, la misión es un éxito.

**Materia:** Modelación de sistemas multiagentes con gráficas computacionales (TC2008B)

## Integrantes
- Cristhian Viery Maida Suarez · A01668790
- Gerardo Martinez Carbajal · A01713474
- Nicolás Bravo Miguel · A01713660

## Estructura
| Carpeta | Contenido |
|---|---|
| `RescateEstacion/` | Cliente en Unity (URP) con la visualización 3D |
| `servidor/` | Simulación en Python con Mesa |
| `servidor/final.txt` | Configuración inicial del tablero (paredes, señales, aliens, compuertas, entradas) |
| `docs/` | Material de apoyo: plano de la estación, diagramas, presentación |

## Cómo correr la simulación
1. **Servidor (Python 3 con Mesa 3.5):**
   ```
   cd servidor
   pip install mesa pandas matplotlib
   python3 server.py
   ```
   Queda escuchando en `http://localhost:8585`. Se detiene con `Ctrl + C`.
   - `python3 main_prueba.py --partidas 100` juega partidas sin Unity y muestra el resumen.
   - `python3 comparacion.py --partidas 200` compara las dos estrategias con `batch_run` (necesita `pandas` y `matplotlib`) y guarda las tablas y gráficas en `docs/datos/`.
   - `python3 sensibilidad.py` prueba otros valores de la estrategia mejorada (200 partidas por valor) y guarda `sensibilidad.csv` y `sensibilidad.png` en `docs/datos/`.
   - `python3 prueba_cliente.py` es un servidor de prueba sin reglas, solo para revisar la visualización.
2. **Unity:** abrir `RescateEstacion/` con la misma versión de Unity del equipo, abrir la escena `Assets/Scenes/Estacion` y darle **Play**.
3. En el HUD elegir la estrategia y presionar **Iniciar**. **Pausar** detiene los turnos y **x1 / x2 / x4** cambia la velocidad.
4. Cámara: **WASD** o flechas (o clic derecho y arrastrar) para mover, **rueda** o **+ / −** para acercar, **Q / E** para girar alrededor de la estación y **R** para regresar a la vista inicial.

La comunicación entre el servidor y Unity está descrita en `docs/formato_json.md` y la interfaz entre el modelo y los agentes en `docs/interfaz_modelo.md`.

## Video
[Video de la simulación en YouTube](https://youtu.be/CdxhP0-VZR4): una partida con la estrategia aleatoria y otra con la mejorada.

## Estrategias y resultados
- **Aleatoria** (`servidor/agentes.py`): agente reactivo simple; en cada acción escoge al azar una acción válida que pueda pagar.
- **Mejorada** (`servidor/agentes_mejorados.py`): agente basado en utilidad. Elige su tarea con **utilidad = valor × urgencia / costo en PA**, la **reclama** para que dos agentes no vayan a lo mismo (red de contratos / memoria compartida), llega con la **ruta de menor costo** (Dijkstra con costo en PA más el riesgo de las criaturas cercanas), se reparte en **roles** (4 rescatadores y 2 guardianes) y no termina su turno junto a criaturas si puede evitarlo. Detalle en `docs/diseno_agentes.md`.

Comparación con `batch_run`, 200 partidas por estrategia (`servidor/comparacion.py`):

| | Aleatoria | Mejorada |
|---|---|---|
| Victorias | 0 % | **43.5 %** |
| Pilotos rescatados (promedio) | 0.0 | **5.0** |
| Pilotos perdidos (promedio) | 1.0 | 2.4 |
| Daño al casco (promedio) | 23.9 | **17.9** |
| Turnos (promedio) | 24.2 | 60.1 |

![Comparación de estrategias](docs/datos/resumen.png)

La aleatoria casi siempre pierde por despresurización en unos 24 turnos; la mejorada controla el daño, dura más del doble y gana casi la mitad de las partidas. Tablas completas en `docs/datos/resumen.csv` y `docs/datos/comparacion.csv`.

**¿Por qué esos valores y no otros?** Con `servidor/sensibilidad.py` cambiamos un parámetro a la vez (valor de los aliens frente a los rescates, preferencia por el rol, número de rescatadores y λ) y jugamos 200 partidas por valor. Los valores elegidos dan el mayor porcentaje de victorias (o empatan con el mejor); el que más influye es el equilibrio entre contener aliens y rescatar. Detalle y explicación de los resultados en `docs/diseno_agentes.md` (sección 5.5).

![Sensibilidad](docs/datos/sensibilidad.png)

## Equivalencias con el juego original
| Flash Point | Estación |
|---|---|
| Edificio | Estación espacial |
| Exterior | Hangar |
| Bomberos | Escuadrón de rescate |
| Humo | Esporas de la especie parásita |
| Fuego | Criaturas parásitas |
| Explosión | Eclosión |
| Puertas | Compuertas |
| Víctimas | Pilotos de los Prototipos M |
| Falsas alarmas | Trajes vacíos (Prototipo sin piloto) |
| Puntos de interés | Señales de energía |
| Cargar a una víctima | Escoltar al Prototipo reactivado |
| Ambulancia | Enfermería del hangar |
| Colapso del edificio | Despresurización |

## Convenciones del equipo
Todo el repositorio se escribe en español: commits, títulos de PR, comentarios de revisión, CHANGELOG y código propio.

### Ramas (GitFlow del Lab 4)
- `main` solo recibe versiones terminadas, por Pull Request. Nadie hace commits directos a `main`.
- Cada iteración tiene su rama `pre-release-x.x.x` (por ejemplo `pre-release-0.1.0`).
- Cada funcionalidad tiene su rama `pre-release-x.x.x.n-nombre`, creada desde `pre-release-x.x.x`.
  - `n` es el número de la funcionalidad dentro de la iteración (1, 2, 3...).
  - `nombre` es una descripción corta en minúsculas con guiones: `pre-release-0.1.0.3-prefabs-estacion`.
- Las funcionalidades se unen a `pre-release-x.x.x` por Pull Request. Cuando la iteración está completa,
  `pre-release-x.x.x` se une a `main` con un PR titulado `Release x.x.x` y se crea el tag `vx.x.x`.

```bash
git checkout pre-release-0.1.0
git pull
git checkout -b pre-release-0.1.0.3-nombre
# ... cambios y commits ...
git push --set-upstream origin pre-release-0.1.0.3-nombre   # solo la primera vez
```

### Commits y títulos de PR (Conventional Commits)
Formato: `tipo: descripción en minúsculas`. El tipo va en inglés porque es el estándar; la descripción va en español.

| Tipo | Cuándo se usa | Ejemplo |
|---|---|---|
| `feat` | Funcionalidad nueva | `feat: graybox de la estación desde final.txt` |
| `fix` | Corrección de un error | `fix: paredes duplicadas en los bordes del tablero` |
| `refactor` | Reorganizar código sin cambiar lo que hace | `refactor: separa la lectura del tablero de la construcción` |
| `docs` | README, CHANGELOG, documentación | `docs: agrega convenciones del equipo` |
| `chore` | Configuración del proyecto, .gitignore, ajustes de Unity | `chore: cambia active input handling a both` |

El título del PR usa el mismo formato que los commits.

### CHANGELOG
- Se agrega **una línea por funcionalidad terminada**, no una por commit, con la fecha al final: `(18/11/2026)`.
- La línea se agrega en la misma rama de la funcionalidad, antes de abrir el PR.
- La sección depende del tipo: `feat` va en **Added**, `refactor` en **Changed**, `fix` en **Fixed**.
- Antes de abrir el PR, hacer `git pull origin pre-release-x.x.x` para traer los cambios del equipo y evitar conflictos.
- Al unir la iteración a `main`, se cambia `UNRELEASED` por la fecha de lanzamiento.

### Unity
- Solo una persona modifica la escena principal (`Assets/Scenes/Estacion`). Los demás trabajan en **prefabs** y los entregan para integrarlos.
- Los assets externos van en `Assets/ThirdParty/` y se registran en **Créditos de assets**.
- Todos usan la misma versión de Unity.

### Revisión de PR
- Cada PR necesita la aprobación de otro integrante antes de hacer merge.
- Los comentarios de revisión usan [Conventional Comments](https://conventionalcomments.org/), en español:
  - `issue:` un problema que hay que corregir.
  - `suggestion:` una propuesta de cambio.
  - `question:` una duda sobre el código.
  - `nitpick:` un detalle menor (formato, typo).
  - `praise:` algo que quedó bien.
- Ejemplo: `issue: si el final.txt tiene una línea vacía al inicio, la lectura falla.`
- Después del merge, borrar la rama.

## Uso de inteligencia artificial
Declaración del uso de inteligencia artificial en el proyecto, como pide el curso.

El equipo usó **Claude (de Anthropic)** como apoyo en los documentos del formato JSON y de la interfaz entre el modelo y los agentes, en algunos scripts de Unity, en el servidor de prueba y en el análisis de sensibilidad.

## Créditos de assets
Todos los modelos son de [Quaternius](https://quaternius.com/) y se usan bajo licencia CC0.

| Pack | Uso en el proyecto |
|---|---|
| [Modular Sci-Fi MegaKit](https://quaternius.com/packs/modularscifimegakit.html) | Pisos, cables colgantes y las criaturas Scolitex y Cyclop |
| [Ultimate Modular Sci-Fi](https://quaternius.com/packs/ultimatemodularscifi.html) | Muros, ventanas, compuertas, columnas y decoración del laboratorio |
| [Ultimate Monsters](https://sketchfab.com/3d-models/ultimate-monsters-pack-fd72e114d119488da71fe3a16f216c4f) | Criaturas Fish, Glub Evolved y Squidle; espora GreenSpikyBlob |
| [Ultimate Space Kit](https://opengameart.org/content/ultimate-space-kit-by-quaternius) | Escuadrón (Astronaut) y Prototipos M (Mech). Convertidos de .glb a FBX con Blender |

Tipografía del HUD: [Chakra Petch](https://fonts.google.com/specimen/Chakra+Petch) de Google Fonts, licencia SIL Open Font License (`Assets/Resources/Fuentes/OFL.txt`).

Música de fondo: "Ambient Music" de mfcc en [Pixabay](https://pixabay.com/music/) (pieza 632952), bajo la [licencia de contenido de Pixabay](https://pixabay.com/service/license-summary/) (`Assets/Resources/Musica/`). Los efectos de sonido se generan por código en `SonidosEstacion.cs`.
