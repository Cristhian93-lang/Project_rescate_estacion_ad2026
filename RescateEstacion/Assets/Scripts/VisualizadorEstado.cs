using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dibuja en la escena el estado que manda el servidor: escuadrón, pilotos escoltados,
/// esporas, criaturas, señales, compuertas, muros dañados y el HUD.
/// Usa los prefabs y las coordenadas de ConstructorEstacion (fila, col).
/// </summary>
public class VisualizadorEstado : MonoBehaviour
{
    public ConstructorEstacion estacion;
    public HUDController hud;

    [Header("Prefabs que no tiene ConstructorEstacion")]
    public GameObject prefabCompuertaAbierta;
    public GameObject prefabParedDanada;

    [Tooltip("Celdas por segundo al caminar de una celda a otra.")]
    public float velocidadMovimiento = 3f;

    // Lo que hay en la escena, guardado por id o por celda ("fila,col").
    private readonly Dictionary<int, GameObject> agentes = new Dictionary<int, GameObject>();
    private readonly Dictionary<int, Vector3> destinos = new Dictionary<int, Vector3>();
    private readonly Dictionary<int, GameObject> escoltas = new Dictionary<int, GameObject>();
    private readonly Dictionary<string, GameObject> aliens = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, string> tipoAlien = new Dictionary<string, string>();
    private readonly Dictionary<string, GameObject> senales = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, string> tipoSenal = new Dictionary<string, string>();
    private readonly Dictionary<string, string> estadoCompuerta = new Dictionary<string, string>();
    private readonly Dictionary<string, int> danioMuro = new Dictionary<string, int>();

    private Transform raizEscuadron, raizAliens, raizSenales;
    private bool primeraVez = true;

    public void Aplicar(EstadoJuego estado)
    {
        if (primeraVez)
        {
            // ConstructorEstacion dibuja los aliens y señales de final.txt;
            // desde ahora el servidor manda cuáles hay, así que se borran esos.
            raizAliens = Vaciar("Aliens");
            raizSenales = Vaciar("SenalesDeVida");
            raizEscuadron = new GameObject("Escuadron").transform;
            raizEscuadron.SetParent(estacion.transform, false);
            primeraVez = false;
        }

        hud.SetTurno(estado.turno);
        hud.SetRescatados(estado.rescatados);
        hud.SetPerdidos(estado.perdidos);
        hud.SetDanio(estado.danio);

        ActualizarAgentes(estado.agentes);
        ActualizarAliens(estado.aliens);
        ActualizarSenales(estado.senales);
        ActualizarCompuertas(estado.compuertas);
        ActualizarMuros(estado.muros_danados);

        foreach (EventoDatos e in estado.eventos)
            Debug.Log($"[Turno {estado.turno}] {e.tipo} agente {e.agente} en ({e.fila}, {e.col})");
    }

    // Los agentes caminan suavemente hacia su celda nueva.
    void Update()
    {
        foreach (KeyValuePair<int, GameObject> par in agentes)
        {
            Transform t = par.Value.transform;
            Vector3 destino = destinos[par.Key];
            Vector3 direccion = destino - t.position;
            if (direccion.sqrMagnitude < 0.0001f) continue;

            t.position = Vector3.MoveTowards(t.position, destino, velocidadMovimiento * estacion.tamCelda * Time.deltaTime);
            direccion.y = 0f;
            if (direccion.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(direccion);
        }
    }

    // ------------------------------------------------------------ escuadrón
    void ActualizarAgentes(AgenteDatos[] lista)
    {
        foreach (AgenteDatos a in lista)
        {
            Vector3 destino = PosicionAgente(a);

            if (!agentes.ContainsKey(a.id))
            {
                GameObject prefab = estacion.prefabsEscuadron.Length > 0
                    ? estacion.prefabsEscuadron[a.id % estacion.prefabsEscuadron.Length] : null;
                GameObject nuevo = Crear(prefab, destino, raizEscuadron, new Color(0.2f, 0.8f, 0.9f));
                nuevo.name = $"Escuadron_{a.id}";
                agentes[a.id] = nuevo;
            }

            // Un derribado aparece directo en la enfermería, sin caminar.
            if (a.derribado) agentes[a.id].transform.position = destino;
            destinos[a.id] = destino;

            ActualizarEscolta(a);
        }
    }

    // El piloto escoltado va pegado al agente, como un hijo suyo.
    void ActualizarEscolta(AgenteDatos a)
    {
        bool tiene = escoltas.ContainsKey(a.id);
        if (a.escoltando && !tiene)
        {
            GameObject piloto = Crear(ConstructorEstacion.Elegir(estacion.prefabsPrototipo), Vector3.zero,
                                      agentes[a.id].transform, new Color(0.9f, 0.9f, 0.3f));
            piloto.transform.localPosition = new Vector3(0.25f, 0f, -0.25f) * estacion.tamCelda;
            piloto.transform.localScale *= 0.7f;
            piloto.name = "PilotoEscoltado";
            escoltas[a.id] = piloto;
        }
        else if (!a.escoltando && tiene)
        {
            Destroy(escoltas[a.id]);
            escoltas.Remove(a.id);
        }
    }

    // Varios agentes pueden compartir celda: cada uno se recorre un poco según su id.
    Vector3 PosicionAgente(AgenteDatos a)
    {
        float angulo = a.id * 60f * Mathf.Deg2Rad;
        Vector3 desfase = new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * 0.22f * estacion.tamCelda;
        return estacion.Celda(a.fila, a.col) + desfase;
    }

    // ------------------------------------------------------------ esporas y criaturas
    void ActualizarAliens(AlienDatos[] lista)
    {
        HashSet<string> presentes = new HashSet<string>();
        foreach (AlienDatos a in lista)
        {
            string clave = $"{a.fila},{a.col}";
            presentes.Add(clave);

            // Si ya está y es del mismo tipo, se deja igual.
            if (tipoAlien.ContainsKey(clave) && tipoAlien[clave] == a.tipo) continue;
            if (aliens.ContainsKey(clave)) Destroy(aliens[clave]);

            bool esCriatura = a.tipo == "criatura";
            GameObject prefab = ConstructorEstacion.Elegir(esCriatura ? estacion.prefabsAlien : estacion.prefabsEsporas);
            GameObject nuevo = Crear(prefab, estacion.Celda(a.fila, a.col), raizAliens,
                                     esCriatura ? new Color(0.48f, 0.25f, 0.72f) : new Color(0.45f, 0.8f, 0.3f), true);
            nuevo.name = $"{(esCriatura ? "Criatura" : "Espora")}_{a.fila}_{a.col}";
            aliens[clave] = nuevo;
            tipoAlien[clave] = a.tipo;
        }
        QuitarAusentes(aliens, tipoAlien, presentes);
    }

    // ------------------------------------------------------------ señales y pilotos
    void ActualizarSenales(SenalDatos[] lista)
    {
        HashSet<string> presentes = new HashSet<string>();
        foreach (SenalDatos s in lista)
        {
            string clave = $"{s.fila},{s.col}";
            presentes.Add(clave);

            if (tipoSenal.ContainsKey(clave) && tipoSenal[clave] == s.tipo) continue;
            if (senales.ContainsKey(clave)) Destroy(senales[clave]);

            bool esPiloto = s.tipo == "piloto";
            GameObject prefab = esPiloto ? ConstructorEstacion.Elegir(estacion.prefabsPrototipo) : estacion.prefabSenal;
            GameObject nuevo = Crear(prefab, estacion.Celda(s.fila, s.col), raizSenales, new Color(0.12f, 0.56f, 0.84f));
            nuevo.name = $"{(esPiloto ? "Piloto" : "Senal")}_{s.fila}_{s.col}";
            senales[clave] = nuevo;
            tipoSenal[clave] = s.tipo;
        }
        QuitarAusentes(senales, tipoSenal, presentes);
    }

    // ------------------------------------------------------------ compuertas
    void ActualizarCompuertas(CompuertaDatos[] lista)
    {
        foreach (CompuertaDatos c in lista)
        {
            int lado = c.fila1 == c.fila2
                ? (c.col2 > c.col1 ? ConstructorEstacion.DERECHA : ConstructorEstacion.IZQUIERDA)
                : (c.fila2 > c.fila1 ? ConstructorEstacion.ABAJO : ConstructorEstacion.ARRIBA);
            string clave = ConstructorEstacion.Clave(c.fila1, c.col1, lado);

            string anterior = estadoCompuerta.ContainsKey(clave) ? estadoCompuerta[clave] : "cerrada";
            if (anterior == c.estado) continue;
            estadoCompuerta[clave] = c.estado;

            GameObject nuevo = null;
            if (c.estado == "abierta") nuevo = prefabCompuertaAbierta;
            else if (c.estado == "cerrada") nuevo = estacion.prefabCompuerta;
            CambiarBorde(clave, nuevo, $"Compuerta_{c.estado}_{c.fila1}_{c.col1}");   // destruida = sin modelo
        }
    }

    // ------------------------------------------------------------ muros
    void ActualizarMuros(MuroDatos[] lista)
    {
        foreach (MuroDatos m in lista)
        {
            string clave = ConstructorEstacion.Clave(m.fila, m.col, m.lado);
            int anterior = danioMuro.ContainsKey(clave) ? danioMuro[clave] : 0;
            if (anterior == m.danio) continue;
            danioMuro[clave] = m.danio;

            if (m.danio == 1) CambiarBorde(clave, prefabParedDanada, $"ParedDanada_{m.fila}_{m.col}");
            else CambiarBorde(clave, null, "");   // 2 = destruido, se quita
        }
    }

    /// <summary>Cambia el modelo de un borde (pared o compuerta) por otro en la misma posición y giro.</summary>
    void CambiarBorde(string clave, GameObject prefab, string nombre)
    {
        if (!estacion.bordes.TryGetValue(clave, out GameObject viejo) || viejo == null) return;

        Vector3 posicion = viejo.transform.position;
        Quaternion giro = viejo.transform.rotation;
        Transform padre = viejo.transform.parent;
        Destroy(viejo);

        if (prefab == null)
        {
            estacion.bordes.Remove(clave);
            return;
        }
        GameObject nuevo = Instantiate(prefab, posicion, giro, padre);
        nuevo.name = nombre;
        estacion.bordes[clave] = nuevo;
    }

    // ------------------------------------------------------------ utilidades
    void QuitarAusentes(Dictionary<string, GameObject> objetos, Dictionary<string, string> tipos, HashSet<string> presentes)
    {
        List<string> quitar = new List<string>();
        foreach (string clave in objetos.Keys)
            if (!presentes.Contains(clave)) quitar.Add(clave);

        foreach (string clave in quitar)
        {
            Destroy(objetos[clave]);
            objetos.Remove(clave);
            tipos.Remove(clave);
        }
    }

    /// <summary>Crea el prefab; si falta, una esfera de color (como el graybox).</summary>
    GameObject Crear(GameObject prefab, Vector3 posicion, Transform padre, Color color, bool girarAlAzar = false)
    {
        Quaternion giro = girarAlAzar ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : Quaternion.identity;
        if (prefab != null) return Instantiate(prefab, posicion, giro, padre);

        GameObject esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.transform.SetParent(padre);
        esfera.transform.position = posicion + Vector3.up * 0.3f * estacion.tamCelda;
        esfera.transform.localScale = Vector3.one * 0.4f * estacion.tamCelda;
        esfera.GetComponent<Renderer>().material.color = color;
        return esfera;
    }

    /// <summary>Borra los hijos de una raíz de ConstructorEstacion y la regresa.</summary>
    Transform Vaciar(string nombre)
    {
        Transform raiz = estacion.transform.Find(nombre);
        if (raiz == null)
        {
            raiz = new GameObject(nombre).transform;
            raiz.SetParent(estacion.transform, false);
        }
        foreach (Transform hijo in raiz) Destroy(hijo.gameObject);
        return raiz;
    }
}
