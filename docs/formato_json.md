# Formato JSON entre el servidor y Unity

**Autor:** Cristhian Viery Maida Suarez
**Rama:** `pre-release-0.2.0.1-formato-json`
**Fecha:** 29/11/2026 (actualizado para la 0.3.0 el 01/12/2026)

---

## 1. Para qué sirve

Este documento es el acuerdo entre las tres partes de la versión 0.2.0:

- **Gerardo** (modelo de la estación y servidor HTTP) y **Nicolás** (agentes) arman en Python el diccionario que se describe aquí.
- **Cristhian** (Unity) lo lee y actualiza la escena.

Si alguien necesita un campo nuevo, se agrega primero aquí con un PR y después en el código.

---

## 2. Cómo se comunican

Usamos la plantilla de clase de `tc2008b-main/template-project`: `tc2008B_server.py` (servidor HTTP en el puerto 8585) y `WebClient.cs` (corrutina con `UnityWebRequest`).

1. Unity manda un **POST** a `http://localhost:8585` con un JSON que dice qué quiere.
2. El servidor avanza el modelo de Mesa y responde con el **estado completo** de la partida en JSON.
3. Unity lee la respuesta con `JsonUtility.FromJson` y dibuja ese estado.

Cada respuesta trae el estado completo, no solo lo que cambió. Si se pierde una respuesta, la siguiente arregla la escena.

### 2.1 Lo que manda Unity

```json
{ "accion": "iniciar", "estrategia": "aleatoria" }
```

| Campo | Valores | Qué hace el servidor |
|---|---|---|
| `accion` | `"iniciar"` | Crea una partida nueva desde `final.txt` y responde el estado del turno 0. |
| | `"turno"` | Juega **el turno de un agente** (sus acciones + el fin de turno con los dados) y responde el estado nuevo. |
| `estrategia` | `"aleatoria"` o `"mejorada"` | Solo se lee con `"iniciar"`. En la 0.2.0 solo existe `"aleatoria"`. |

### 2.2 Reglas para que Unity lo pueda leer

`JsonUtility` es muy estricto, así que en Python:

- Responder con `json.dumps(estado)`, **no** con `str(estado)` (la plantilla usa `str`, que pone comillas simples).
- Los nombres de los campos van **exactamente** como aquí: en minúsculas, sin acentos ni ñ (`danio`, no `daño`).
- Nada de `None`: si no hay valor, usar `-1`, `""` o una lista vacía `[]`.
- Las listas siempre son listas de objetos, nunca listas dentro de listas.

---

## 3. Coordenadas

Las mismas de `final.txt` y de `ConstructorEstacion.cs`:

- `fila` 1..6 y `col` 1..8 son el **interior** de la estación.
- La fila 0 y 7 y la columna 0 y 9 son el **hangar** (afuera).
- `lado` de una celda: `0` arriba, `1` izquierda, `2` abajo, `3` derecha (el orden de los 4 bits de `final.txt`).

En Python, el `MultiGrid` de Mesa usa `(x, y)`. Para no confundirnos, **el JSON siempre usa fila y columna**: al armarlo, `fila = y` y `col = x` (o como lo maneje el modelo, pero el JSON sale en fila/col).

---

## 4. El estado que responde el servidor

```json
{
  "turno": 1,
  "agente_turno": 0,
  "estrategia": "aleatoria",
  "estado_partida": "jugando",
  "rescatados": 0,
  "perdidos": 0,
  "danio": 0,
  "agentes": [ ... ],
  "senales": [ ... ],
  "aliens": [ ... ],
  "compuertas": [ ... ],
  "muros_danados": [ ... ],
  "eventos": [ ... ]
}
```

### 4.1 Datos generales

| Campo | Tipo | Significado |
|---|---|---|
| `turno` | int | Número de turno. `0` es el estado inicial; sube 1 cada vez que juega un agente. |
| `agente_turno` | int | `id` del agente que acaba de jugar (`-1` en el turno 0). |
| `estrategia` | string | `"aleatoria"` o `"mejorada"`. |
| `estado_partida` | string | `"jugando"`, `"victoria"` (7 rescatados), `"derrota_perdidos"` (4 perdidos) o `"derrota_casco"` (24 de daño, despresurización). |
| `rescatados` | int | Pilotos llevados al hangar (meta: 7). |
| `perdidos` | int | Pilotos perdidos (límite: 4). |
| `danio` | int | Daño al casco (límite: 24; al llegar a 24 la estación se despresuriza y se pierde). |

### 4.2 `agentes`: el escuadrón (6)

```json
{ "id": 0, "fila": 0, "col": 3, "pa": 4, "escoltando": false, "derribado": false,
  "rol": "rescatador", "objetivo_fila": 2, "objetivo_col": 4,
  "ruta": [ { "fila": 1, "col": 3 }, { "fila": 2, "col": 3 }, { "fila": 2, "col": 4 } ] }
```

| Campo | Tipo | Significado |
|---|---|---|
| `id` | int | 0 a 5. Unity usa el `id` para saber qué modelo mover. |
| `fila`, `col` | int | Celda donde está. Puede haber varios agentes en la misma celda. |
| `pa` | int | Puntos de acción guardados (máximo 8). Empiezan en 0; cada agente recibe 4 al inicio de su turno. |
| `escoltando` | bool | `true` si lleva a un piloto (cargar = escoltar). |
| `derribado` | bool | `true` solo en el turno en que fue derribado y mandado a la enfermería. |
| `rol` | string | **(0.3.0)** `"rescatador"` o `"guardian"` en la estrategia mejorada; `""` en la aleatoria. |
| `objetivo_fila`, `objetivo_col` | int | **(0.3.0)** Celda a la que va el agente (su objetivo de mayor utilidad). `-1` si no tiene (aleatoria o sin objetivo). |
| `ruta` | lista | **(0.3.0)** Celdas que le faltan para llegar al objetivo, en orden y **sin** su celda actual: `[{ "fila": f, "col": c }, ...]`. Lista vacía `[]` si no tiene. Unity la dibuja como una línea. |

### 4.3 `senales`: señales de energía (POI)

```json
{ "fila": 2, "col": 4, "revelada": false, "tipo": "desconocida" }
```

| Campo | Tipo | Significado |
|---|---|---|
| `fila`, `col` | int | Celda de la señal. |
| `revelada` | bool | `false` mientras nadie haya entrado a la celda. |
| `tipo` | string | `"desconocida"` si no está revelada; al revelarla, `"piloto"` (víctima) o `"vacio"` (traje vacío = falsa alarma). |

Las señales con `"vacio"` se quitan al revelarse, así que normalmente solo se verán `"desconocida"` y `"piloto"`. Un piloto que va escoltado **no** aparece aquí; se ve en `agentes[].escoltando`.

### 4.4 `aliens`: esporas y criaturas (humo y fuego)

```json
{ "fila": 1, "col": 7, "tipo": "criatura" }
```

| Campo | Tipo | Significado |
|---|---|---|
| `fila`, `col` | int | Celda. |
| `tipo` | string | `"espora"` (humo) o `"criatura"` (fuego). |

Solo se mandan las celdas que tienen algo. Una celda vacía no aparece.

### 4.5 `compuertas` (puertas)

```json
{ "fila1": 1, "col1": 6, "fila2": 1, "col2": 7, "estado": "cerrada" }
```

| Campo | Tipo | Significado |
|---|---|---|
| `fila1`, `col1`, `fila2`, `col2` | int | Las dos celdas que une, en el mismo orden que `final.txt`. |
| `estado` | string | `"cerrada"`, `"abierta"` o `"destruida"` (la quitó una eclosión). |

Siempre se mandan las 8 compuertas.

### 4.6 `muros_danados`

```json
{ "fila": 3, "col": 5, "lado": 0, "danio": 1 }
```

| Campo | Tipo | Significado |
|---|---|---|
| `fila`, `col`, `lado` | int | El muro, descrito desde una de sus dos celdas (como `ConstructorEstacion`). |
| `danio` | int | `1` dañado (`ParedDanada`), `2` destruido (ya no hay muro). |

Solo se mandan los muros con daño. Un muro sano no aparece.

### 4.7 `eventos`: lo que pasó en este turno, en orden

Unity los usa para animar (mover paso a paso, destello de la eclosión, etc.). Con solo el estado se podría dibujar el resultado, pero sin los eventos todo aparecería de golpe.

```json
{ "tipo": "mover", "agente": 0, "fila": 1, "col": 3, "fila2": -1, "col2": -1 }
```

| Campo | Tipo | Significado |
|---|---|---|
| `tipo` | string | Ver la tabla de abajo. |
| `agente` | int | `id` del agente que lo hizo, o `-1` si lo hizo el entorno (dados, eclosión). |
| `fila`, `col` | int | Celda principal del evento. |
| `fila2`, `col2` | int | Segunda celda (destino de una compuerta, del muro o de la enfermería); `-1` si no aplica. |

| `tipo` | Quién | Cuándo |
|---|---|---|
| `"mover"` | agente | Se movió a (`fila`, `col`). |
| `"abrir_compuerta"` / `"cerrar_compuerta"` | agente | Compuerta entre (`fila`, `col`) y (`fila2`, `col2`). |
| `"quitar_espora"` | agente | Quitó una espora en (`fila`, `col`). |
| `"criatura_a_espora"` | agente | Bajó una criatura a espora. |
| `"quitar_criatura"` | agente | Quitó una criatura. |
| `"golpear_muro"` | agente | Golpeó el muro entre (`fila`, `col`) y (`fila2`, `col2`). |
| `"revelar"` | agente | Reveló la señal de (`fila`, `col`). |
| `"escoltar"` | agente | Empezó a escoltar al piloto de (`fila`, `col`). |
| `"rescatar"` | agente | Llegó al hangar con un piloto. |
| `"derribado"` | agente | Quedó en una criatura; va a la enfermería en (`fila2`, `col2`). |
| `"nueva_espora"` | entorno | Los dados pusieron una espora. |
| `"nueva_criatura"` | entorno | Una espora se volvió criatura (dados o flashover). |
| `"eclosion"` | entorno | Eclosión (explosión) en (`fila`, `col`). |
| `"piloto_perdido"` | entorno | Un piloto o señal quedó bajo una criatura. |
| `"nueva_senal"` | entorno | Se repuso una señal (hasta 3). |
| `"terminar_turno"` | agente | El agente decidió terminar su turno y guardar PA. |
| `"cambiar_rol"` | agente | **(0.3.0)** El agente cambió de rol (por ejemplo, un guardián que toma una señal libre). Unity lee el rol nuevo en `agentes`. |
| `"reclamar"` | agente | **(0.3.0)** El agente reclamó una tarea en (`fila`, `col`) (red de contratos: ganó la adjudicación). Unity lo puede mostrar en la bitácora. |

---

## 5. Ejemplo completo

El archivo `docs/ejemplo_estado.json` tiene el estado del turno 0 armado a mano con nuestro `final.txt`. Sirve para que Unity pruebe el cliente antes de que el servidor esté listo.

---

## 6. Decisiones del equipo

- **Inicio:** los 6 agentes empiezan en el hangar (afuera). En el ejemplo están frente a las 4 entradas: (0, 3), (0, 8), (5, 0) y (7, 3).
- **Enfermería (ambulancia):** las 4 esquinas del hangar: (0, 0), (0, 9), (7, 0) y (7, 9). Un agente derribado va a la esquina más cercana en línea recta: la de menor `abs(fila - fila_esquina) + abs(col - col_esquina)`; si hay empate, se escoge al azar. Desde ahí sigue jugando normal en su siguiente turno.
- **Muros de final.txt que no coinciden:** hay muro si cualquiera de las dos celdas lo marca (así lo dibuja `ConstructorEstacion.HayPared` y así lo toma el servidor). Pasa entre las filas 2 y 3 en las columnas 4 y 5.
- **Eclosión y compuertas** (manual de Flash Point): la onda destruye una compuerta cerrada y se detiene; si pasa por una compuerta abierta, también la destruye y sigue.
- **Traje vacío bajo una criatura:** solo se quita del tablero, sin evento (no cuenta como piloto perdido).
- **Derribado escoltando a un piloto:** primero el evento `"piloto_perdido"` y después `"derribado"`.
- **Daño máximo:** 24, como indicó el profesor. Con 24 de daño se pierde (`"derrota_casco"`). Hay que cambiar `MaxDanio` de 25 a 24 en `HUDController.cs`.

---

## 7. Cambios de la versión 0.3.0 (estrategia mejorada)

- Cada agente agrega `rol`, `objetivo_fila`, `objetivo_col` y `ruta` (sección 4.2). En la estrategia aleatoria se mandan vacíos (`""`, `-1`, `[]`), así Unity funciona igual con las dos.
- Eventos nuevos: `"cambiar_rol"` y `"reclamar"` (sección 4.7).
- Unity ya manda `"estrategia": "mejorada"` cuando se elige en el HUD; el servidor crea la partida con esa estrategia.
