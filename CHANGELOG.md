# Changelog

Todos los cambios importantes del proyecto se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/en/1.0.0/)
y el proyecto sigue [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 02/12/2026

### Added
- Video de la simulación en el README (02/12/2026).
- Paquete Unity Recorder para grabar el video desde el editor (02/12/2026).

### Changed
- Declaración del uso de inteligencia artificial del equipo en el README y se quita de los créditos un pack de assets que no se usó (02/12/2026).

## [0.3.0] - 02/12/2026

### Added
- Formato JSON y interfaz del modelo para la versión 0.3.0: rol, objetivo y ruta de cada agente, eventos de rol y reclamo, ruta con Dijkstra y riesgo, tareas reclamadas y comparación con batch_run (01/12/2026).
- Modelo con rutas de menor costo (Dijkstra con costo en PA y riesgo), reclamo de tareas, DataCollector y comparación de estrategias con batch_run en `servidor/comparacion.py` (01/12/2026).
- Agente EscuadronMejorado en `servidor/agentes_mejorados.py`: utilidad (valor × urgencia / costo en PA), reclamo de tareas, rutas con Dijkstra, roles de rescatador y guardián, y parada segura; gana 43.5% de 200 partidas contra 0% de la aleatoria (01/12/2026).
- Unity muestra la estrategia mejorada: aro de color por rol (cian rescatador, ámbar guardián), línea con la ruta de cada agente, bitácora de eventos, pantalla de inicio tipo transmisión con la cámara orbitando la estación y panel de resultados con las estadísticas de la partida; el servidor de prueba manda roles, rutas y los eventos reclamar y cambiar_rol (02/12/2026).
- Integración de la estrategia mejorada: la ruta de un agente derribado se limpia (ya no se dibuja desde la enfermería), resultados de la comparación de 200 partidas por estrategia en `docs/datos/` y sección de estrategias y resultados en el README (02/12/2026).
- Texturas del escuadrón y de los Prototipos M (paletas del Space Kit que se perdieron al convertir a FBX, menú Rescate > Aplicar texturas del Space Kit), nube de partículas en las esporas y estallido de partículas en cada eclosión (02/12/2026).
- HUD rediseñado: tipografía Chakra Petch, barra superior oscura con línea cian, indicadores con etiqueta y valor, barra de daño que cambia de color y botones biselados (esquinas cortadas, Iniciar relleno de cian) y lista de estrategias sin encimarse (02/12/2026).
- El escuadrón camina con su animación (menú Rescate > Animación de caminar del escuadrón), se apaga la esfera blanca que se coló en los modelos al convertirlos a FBX, el traje vacío se ve un momento y se desvanece al revelar una falsa alarma, la bitácora dice si se encontró un piloto o un traje vacío y ocupa menos espacio (02/12/2026).
- Los personajes se colocan con los pies en el piso (ya no flotan sin la esfera) y los controles del HUD pasan a una columna a la derecha para no tapar el hangar (02/12/2026).
- Enfermerías visibles en las 4 esquinas del hangar (cruz verde en el piso, plataforma con módulo médico y luz verde), los agentes caminan por el centro de las celdas para cruzar las puertas sin atravesar el marco, el piloto escoltado va detrás del agente, la bitácora ya no repite la misma tarea y los destellos son suaves y como máximo 3 por segundo para no causar molestias a personas fotosensibles (02/12/2026).
- Ambientación alrededor de la estación: casco con borde de luz, paneles solares, antenas, equipo acomodado (computadoras, tubos y cápsulas), estrellas, nebulosa y un planeta; música de fondo desde Assets/Resources/Musica y efectos de sonido sintetizados por código (eclosión, compuertas, rescate, derribado, etc.), sin archivos de audio; tecla M para silenciar (02/12/2026).
- Análisis de sensibilidad de la estrategia mejorada en `servidor/sensibilidad.py` (un parámetro a la vez, 200 partidas por valor) con resultados en `docs/datos/sensibilidad.csv` y `.png`, y sección 5.5 de `docs/diseno_agentes.md`: por qué se eligieron los valores de utilidad y por qué salen los resultados de la comparación (02/12/2026).
- Revisión final en Unity: las criaturas y esporas grandes se achican para caber en su casilla (ya no atraviesan los muros), la bitácora anota solo la última tarea que toma cada agente en su turno y los títulos del panel final caben en un renglón (02/12/2026).

## [0.2.0] - 30/11/2026

### Added
- Formato JSON entre el servidor y Unity en `docs/formato_json.md` y estado de ejemplo del turno 0 en `docs/ejemplo_estado.json` (29/11/2026).
- Interfaz entre el modelo de la estación y los agentes del servidor en `docs/interfaz_modelo.md` (30/11/2026).
- Cliente de Unity que pide turnos al servidor (basado en WebClient.cs de clase), clases del estado en JSON y visualizador que mueve al escuadrón y actualiza aliens, señales, compuertas, muros dañados y HUD; servidor de prueba `servidor/prueba_cliente.py`; daño máximo del HUD a 24 (30/11/2026).
- Unity reproduce los eventos de cada turno en orden (el escuadrón camina celda por celda, compuertas, esporas, criaturas, eclosión con destello, escoltar, rescatar, derribado) y muestra un mensaje de fin de partida en el HUD; servidor de prueba con eventos (30/11/2026).
- Cámara inclinada en perspectiva (55°) que gira alrededor de la estación con Q y E, para ver los muros de frente, los pasillos, los daños y los efectos (30/11/2026).
- Servidor real en servidor/server.py (basado en tc2008B_server.py de clase, puerto 8585) con el modelo de la estación en servidor/modelo.py, que lee final.txt, crea al escuadrón en el hangar y aplica el fin de turno (dados, eclosión, flashover, derribados a la enfermería, pilotos perdidos y reposición de señales) hasta victoria o derrota; partida de prueba sin Unity servidor/main_prueba.py y escuadrón de mentira mientras se terminan los agentes (30/11/2026).
- Agente Escuadron con la estrategia aleatoria en `servidor/agentes.py` (30/11/2026).
- Integración del servidor real con Unity; README con cómo correr la simulación y la declaración de uso de IA; `.Rhistory` fuera del repositorio y en el `.gitignore` (30/11/2026).

### Changed
- Docs: nombres del reparto corregidos, PA iniciales en 0, compuertas destruidas sin abrir/cerrar, reglas de eclosión, trajes vacíos y derribados, y daño máximo 24 en el diseño de agentes (30/11/2026).

## [0.1.0] - 18/11/2026

### Added
- Estructura inicial del repositorio, .gitignore para Unity y Python, plantilla de PR (17/11/2026).
- Configuración inicial del tablero `servidor/final.txt` y plano de referencia `docs/mapa_estacion.png` (17/11/2026).
- Proyecto de Unity (URP) y graybox de la estación generado desde final.txt (17/11/2026).
- Convenciones del equipo para ramas, commits, PR, CHANGELOG y revisiones en el README (18/11/2026).
- Prefabs de la estación con muros Ultimate Modular Sci-Fi de acento cian y cables, criaturas y esporas con variantes al azar, escuadrón y Prototipos M animados, cámara con movimiento y zoom (18/11/2026).
- Historia de la Estación Orión-7 y créditos de assets en el README (18/11/2026).
- HUD de la simulación con turno, rescatados x/7, perdidos x/4, daño al casco x/25 con barra y colores de alerta, controles de iniciar, pausar y velocidad, y selector de estrategia; prefab en `Prefabs/UI` y tag `HUD` (18/11/2026).
- Documentación del diseño de agentes en `docs/diseno_agentes.md` (18/11/2026).
- HUD integrado en la escena Estacion con EventSystem para los controles (18/11/2026).
