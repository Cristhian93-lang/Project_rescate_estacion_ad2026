# Interfaz entre el modelo y los agentes (servidor)

**Autor:** Cristhian Viery Maida Suarez
**Rama:** `pre-release-0.2.0.1-formato-json`
**Fecha:** 30/11/2026

---

## 1. Para qué sirve

En el servidor trabajan dos personas al mismo tiempo:

- **Gerardo:** `servidor/modelo.py` (`ModeloEstacion`, el entorno) y `servidor/server.py` (servidor HTTP).
- **Nicolás:** `servidor/agentes.py` (`Escuadron`, el agente con la estrategia aleatoria).

El agente necesita preguntarle al modelo cosas como "¿hay muro aquí?" y pedirle cambios como "quita esta criatura". Este documento fija los **nombres exactos** de esos métodos para que cada quien programe su parte sin esperar al otro. Si alguien necesita otro método, se agrega aquí primero.

**Regla principal:** el estado de la estación (muros, compuertas, aliens, señales, contadores) **solo lo guarda y lo cambia el modelo**. El agente nunca toca esas variables directo: siempre llama a un método del modelo.

---

## 2. Coordenadas y constantes

Igual que `final.txt` y `docs/formato_json.md`:

- Celdas `(fila, col)`: fila 0..7 y col 0..9. Interior: fila 1..6, col 1..8. Lo demás es el hangar.
- `lado`: `ARRIBA = 0`, `IZQUIERDA = 1`, `ABAJO = 2`, `DERECHA = 3`.
- Mesa usa `MultiGrid(10, 8, torus=False)` con `pos = (col, fila)`, o sea `x = col` y `y = fila`. Para mover un agente: `self.model.grid.move_agent(self, (col, fila))`.

Constantes en `modelo.py` (Gerardo), que los agentes importan:

```python
FILAS, COLUMNAS = 6, 8
ARRIBA, IZQUIERDA, ABAJO, DERECHA = 0, 1, 2, 3
DIRECCIONES = {ARRIBA: (-1, 0), IZQUIERDA: (0, -1), ABAJO: (1, 0), DERECHA: (0, 1)}
ENFERMERIA = [(0, 0), (0, 9), (7, 0), (7, 9)]
MAX_DANIO = 24
META_RESCATES = 7
MAX_PERDIDOS = 4
PA_POR_TURNO = 4
MAX_PA = 8
```

---

## 3. Métodos del modelo para **consultar** (Gerardo los programa, Nicolás los usa)

| Método | Regresa | Qué significa |
|---|---|---|
| `es_interior(fila, col)` | `bool` | `True` si la celda está dentro de la estación. |
| `es_valida(fila, col)` | `bool` | `True` si la celda existe en el tablero (interior o hangar). |
| `vecina(fila, col, lado)` | `(fila2, col2)` | La celda de al lado en esa dirección (usa `DIRECCIONES`). |
| `hay_muro(fila, col, lado)` | `bool` | `True` si hay un muro sano o dañado (no destruido) en ese lado. Las compuertas y entradas **no** cuentan como muro. |
| `danio_muro(fila, col, lado)` | `int` | `0` sano, `1` dañado, `2` destruido. |
| `compuerta_en(fila, col, lado)` | `str` | `""` si no hay compuerta; si hay: `"cerrada"`, `"abierta"` o `"destruida"`. |
| `se_puede_pasar(fila, col, lado)` | `bool` | `True` si no hay muro y no hay compuerta cerrada en ese lado (las entradas siempre dejan pasar). |
| `alien_en(fila, col)` | `str` | `""`, `"espora"` o `"criatura"`. |
| `senal_en(fila, col)` | `str` | `""` si no hay nada, `"oculta"` si hay una señal sin revelar, `"piloto"` si hay un piloto ya revelado esperando. |

El modelo regresa `""` en vez de `None` para que el código del agente sea más sencillo (`if self.model.alien_en(f, c) == "criatura":`).

---

## 4. Métodos del modelo para **cambiar** el estado (Gerardo los programa, Nicolás los usa)

Cada uno **solo cambia el estado**. Cobrar los PA y registrar el evento lo hace el agente.

| Método | Qué hace |
|---|---|
| `quitar_alien(fila, col)` | Quita la espora o criatura de la celda. |
| `criatura_a_espora(fila, col)` | Convierte la criatura de la celda en espora. |
| `cambiar_compuerta(fila, col, lado, estado)` | Pone la compuerta en `"abierta"` o `"cerrada"`. |
| `golpear_muro(fila, col, lado)` | Suma 1 al daño de ese muro (2 = destruido) y suma 1 a `self.danio` del casco. |
| `revelar_senal(fila, col)` | Revela la señal oculta y regresa `"piloto"` o `"vacio"`. Si es `"vacio"`, la quita del tablero. |
| `tomar_piloto(fila, col)` | Quita al piloto de la celda porque un agente lo empieza a escoltar. |
| `rescatar_piloto()` | Suma 1 a `self.rescatados`. |
| `agregar_evento(tipo, agente, fila, col, fila2=-1, col2=-1)` | Agrega un evento a `self.eventos` con los nombres de la sección 4.7 de `formato_json.md`. |

---

## 5. Lo que tiene el agente (Nicolás lo programa, Gerardo lo usa)

```python
class Escuadron(Agent):
    def __init__(self, model, id_escuadron, fila, col):
        super().__init__(model)
        self.id_escuadron = id_escuadron   # 0..5, es el "id" del JSON
        self.fila = fila
        self.col = col
        self.pa = 0                        # recibe PA_POR_TURNO al empezar su turno
        self.escoltando = False
        self.derribado = False

    def jugar_turno(self):
        ...
```

| Atributo / método | Qué es |
|---|---|
| `id_escuadron` | 0 a 5. Es el `id` que va en el JSON. |
| `fila`, `col` | Celda actual. Al moverse, el agente actualiza estos dos y llama a `grid.move_agent`. |
| `pa` | PA guardados (máximo `MAX_PA`). Empieza en 0, así que en su primer turno tiene 4. |
| `escoltando` | `True` si lleva a un piloto. |
| `derribado` | `True` solo en el turno en que lo derribaron. |
| `jugar_turno()` | Suma `PA_POR_TURNO` (sin pasar de `MAX_PA`), quita `derribado` y hace acciones al azar hasta terminar el turno. Cada acción cobra sus PA y llama a `agregar_evento`. |

### 5.1 Acciones del agente (reglas Family)

| Acción | Costo | Cuándo es válida | Método del modelo | Evento |
|---|---|---|---|---|
| Mover a una vecina | 1 (2 escoltando) | `se_puede_pasar` y la celda existe. Escoltando no puede entrar a una criatura. | — | `"mover"` |
| Revelar señal | 0 | Automática al entrar a una celda con `senal_en == "oculta"`. | `revelar_senal` | `"revelar"` |
| Escoltar piloto | 0 | Está en una celda con `senal_en == "piloto"` y no escolta a nadie. | `tomar_piloto` | `"escoltar"` |
| Rescatar | 0 | Automática al llegar al hangar escoltando. | `rescatar_piloto` | `"rescatar"` |
| Abrir / cerrar compuerta | 1 | `compuerta_en(...)` es `"abierta"` o `"cerrada"` (una `"destruida"` ya no se abre ni se cierra). | `cambiar_compuerta` | `"abrir_compuerta"` / `"cerrar_compuerta"` |
| Quitar espora | 1 | `alien_en` de su celda o de una vecina sin muro es `"espora"`. | `quitar_alien` | `"quitar_espora"` |
| Criatura a espora | 1 | Hay criatura en su celda o en una vecina sin muro. | `criatura_a_espora` | `"criatura_a_espora"` |
| Quitar criatura | 2 | Igual que la anterior. | `quitar_alien` | `"quitar_criatura"` |
| Golpear muro | 2 | `hay_muro` en ese lado. | `golpear_muro` | `"golpear_muro"` |
| Terminar turno | 0 | Siempre. Guarda los PA que le sobren. | — | `"terminar_turno"` |

**Estrategia aleatoria:** mientras tenga PA, arma la lista de acciones válidas que puede pagar (incluida "terminar turno"), escoge una con `self.random.choice` y la ejecuta. Si sale "terminar turno", se acaba su turno. Es un agente reactivo simple, como RobotSweep Step 1.

---

## 6. Lo que hace el modelo en cada `step` (Gerardo)

```python
def step(self):
    self.eventos = []
    agente = self.escuadron[self.siguiente]   # lista con los 6 agentes en orden de id
    agente.jugar_turno()                       # Nicolás
    self.fin_de_turno()                        # Gerardo: dados, eclosión, flashover, derribados, perdidos, reponer señales
    self.revisar_fin()                         # Gerardo: victoria / derrota_perdidos / derrota_casco
    self.turno += 1
    self.siguiente = (self.siguiente + 1) % 6
```

- **Derribados** (en `fin_de_turno`): cualquier agente que quede en una criatura va a la esquina de `ENFERMERIA` más cercana (menor `abs(fila - f) + abs(col - c)`, empate al azar). Si escoltaba, el piloto se pierde (`perdidos += 1`). El modelo pone `derribado = True`, `escoltando = False` y agrega el evento `"derribado"`.
- `get_state()` arma el diccionario de `formato_json.md` leyendo `fila`, `col`, `pa`, `escoltando` y `derribado` de cada agente.
