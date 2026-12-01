using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dibuja en la escena lo que manda el servidor en cada turno.
/// Primero reproduce los eventos en orden (el agente camina celda por celda, abre compuertas,
/// quita criaturas, eclosiones...) y al final sincroniza todo con el estado completo,
/// por si algo no venía en los eventos (por ejemplo, muros dañados por una eclosión).
/// Usa los prefabs y las coordenadas de ConstructorEstacion (fila, col).
/// </summary>
public class VisualizadorEstado : MonoBehaviour
{
    public ConstructorEstacion estacion;
    public HUDController hud;

    [Header("Prefabs que no tiene ConstructorEstacion")]
    public GameObject prefabCompuertaAbierta;
    public GameObject prefabParedDanada;

    [Header("Tiempos (a velocidad x1)")]
    [Tooltip("Celdas por segundo al caminar.")]
    public float velocidadMovimiento = 3f;
    [Tooltip("Segundos de pausa después de cada evento que no es caminar.")]
    public float pausaEvento = 0.25f;

    /// <summary>True mientras se reproduce un turno. ClienteServidor espera a que termine.</summary>
    public bool Ocupado { get; private set; }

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

    float Velocidad => hud != null ? hud.Velocidad : 1f;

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
        StartCoroutine(Reproducir(estado));
    }

    // ============================================================ reproducción del turno
    IEnumerator Reproducir(EstadoJuego estado)
    {
        Ocupado = true;

        // Los agentes que aún no existen (turno 0) se crean antes de los eventos.
        CrearAgentesFaltantes(estado.agentes);

        if (estado.eventos != null)
            foreach (EventoDatos e in estado.eventos)
                yield return ReproducirEvento(e, estado);

        Sincronizar(estado);
        yield return EsperarLlegada();
        Ocupado = false;
    }

    IEnumerator ReproducirEvento(EventoDatos e, EstadoJuego estado)
    {
        Debug.Log($"[Turno {estado.turno}] {e.tipo} agente {e.agente} en ({e.fila}, {e.col})");

        switch (e.tipo)
        {
            case "mover":
                if (agentes.ContainsKey(e.agente))
                {
                    destinos[e.agente] = PosicionAgente(e.agente, e.fila, e.col);
                    yield return EsperarLlegada();
                }
                yield break;                         // caminar no lleva pausa extra

            case "terminar_turno":
                yield break;

            case "derribado":
                if (agentes.ContainsKey(e.agente))
                {
                    Destello(agentes[e.agente].transform.position, new Color(1f, 0.2f, 0.2f));
                    Vector3 enfermeria = PosicionAgente(e.agente, e.fila2, e.col2);
                    agentes[e.agente].transform.position = enfermeria;   // aparece en la enfermería
                    destinos[e.agente] = enfermeria;
                    PonerEscolta(e.agente, false);
                }
                break;

            case "abrir_compuerta":
                CambiarCompuerta(ClaveEntre(e.fila, e.col, e.fila2, e.col2), "abierta");
                break;

            case "cerrar_compuerta":
                CambiarCompuerta(ClaveEntre(e.fila, e.col, e.fila2, e.col2), "cerrada");
                break;

            case "quitar_espora":
            case "quitar_criatura":
                PonerAlien(e.fila, e.col, "");
                break;

            case "criatura_a_espora":
            case "nueva_espora":
                PonerAlien(e.fila, e.col, "espora");
                break;

            case "nueva_criatura":
                PonerAlien(e.fila, e.col, "criatura");
                break;

            case "eclosion":
                Destello(estacion.Celda(e.fila, e.col), new Color(1f, 0.5f, 0.1f), 3f);
                PonerAlien(e.fila, e.col, "criatura");
                break;

            case "golpear_muro":
                string muro = ClaveEntre(e.fila, e.col, e.fila2, e.col2);
                CambiarMuro(muro, DanioDe(muro) + 1);
                break;

            case "revelar":
                // Si era piloto, se queda (o lo escoltan en el siguiente evento); si era traje vacío, se quita.
                PonerSenal(e.fila, e.col, EsPiloto(estado, e.fila, e.col) ? "piloto" : "");
                break;

            case "escoltar":
                PonerSenal(e.fila, e.col, "");
                PonerEscolta(e.agente, true);
                break;

            case "rescatar":
                PonerEscolta(e.agente, false);
                if (agentes.ContainsKey(e.agente))
                    Destello(agentes[e.agente].transform.position, new Color(0.3f, 1f, 0.5f));
                break;

            case "piloto_perdido":
                PonerSenal(e.fila, e.col, "");
                Destello(estacion.Celda(e.fila, e.col), new Color(1f, 0.2f, 0.2f));
                break;

            case "nueva_senal":
                PonerSenal(e.fila, e.col, "desconocida");
                break;
        }

        yield return new WaitForSeconds(pausaEvento / Velocidad);
    }

    // Espera a que todos los agentes lleguen a su destino (con tiempo máximo por si acaso).
    IEnumerator EsperarLlegada()
    {
        float limite = 5f;
        while (limite > 0f && AlguienCaminando())
        {
            limite -= Time.deltaTime;
            yield return null;
        }
    }

    bool AlguienCaminando()
    {
        foreach (KeyValuePair<int, GameObject> par in agentes)
            if ((destinos[par.Key] - par.Value.transform.position).sqrMagnitude > 0.0001f) return true;
        return false;
    }

    // Los agentes caminan hacia su destino y miran hacia donde van.
    void Update()
    {
        foreach (KeyValuePair<int, GameObject> par in agentes)
        {
            Transform t = par.Value.transform;
            Vector3 direccion = destinos[par.Key] - t.position;
            if (direccion.sqrMagnitude < 0.0001f) continue;

            float paso = velocidadMovimiento * Velocidad * estacion.tamCelda * Time.deltaTime;
            t.position = Vector3.MoveTowards(t.position, destinos[par.Key], paso);
            direccion.y = 0f;
            if (direccion.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(direccion);
        }
    }

    // ============================================================ sincronizar con el estado completo
    void Sincronizar(EstadoJuego estado)
    {
        hud.SetTurno(estado.turno);
        hud.SetRescatados(estado.rescatados);
        hud.SetPerdidos(estado.perdidos);
        hud.SetDanio(estado.danio);

        foreach (AgenteDatos a in estado.agentes)
        {
            destinos[a.id] = PosicionAgente(a.id, a.fila, a.col);
            PonerEscolta(a.id, a.escoltando);
        }

        // Aliens: los que vienen se ponen; los que no vienen se quitan.
        HashSet<string> presentes = new HashSet<string>();
        foreach (AlienDatos a in estado.aliens)
        {
            presentes.Add(Clave(a.fila, a.col));
            PonerAlien(a.fila, a.col, a.tipo);
        }
        foreach (string clave in Ausentes(tipoAlien, presentes))
            PonerAlien(Fila(clave), Col(clave), "");

        presentes.Clear();
        foreach (SenalDatos s in estado.senales)
        {
            presentes.Add(Clave(s.fila, s.col));
            PonerSenal(s.fila, s.col, s.tipo);
        }
        foreach (string clave in Ausentes(tipoSenal, presentes))
            PonerSenal(Fila(clave), Col(clave), "");

        foreach (CompuertaDatos c in estado.compuertas)
            CambiarCompuerta(ClaveEntre(c.fila1, c.col1, c.fila2, c.col2), c.estado);

        foreach (MuroDatos m in estado.muros_danados)
            CambiarMuro(ConstructorEstacion.Clave(m.fila, m.col, m.lado), m.danio);
    }

    // ============================================================ escuadrón
    void CrearAgentesFaltantes(AgenteDatos[] lista)
    {
        foreach (AgenteDatos a in lista)
        {
            if (agentes.ContainsKey(a.id)) continue;
            Vector3 posicion = PosicionAgente(a.id, a.fila, a.col);
            GameObject prefab = estacion.prefabsEscuadron.Length > 0
                ? estacion.prefabsEscuadron[a.id % estacion.prefabsEscuadron.Length] : null;
            GameObject nuevo = Crear(prefab, posicion, raizEscuadron, new Color(0.2f, 0.8f, 0.9f));
            nuevo.name = $"Escuadron_{a.id}";
            agentes[a.id] = nuevo;
            destinos[a.id] = posicion;
        }
    }

    // El piloto escoltado va pegado al agente, como un hijo suyo.
    void PonerEscolta(int id, bool escoltando)
    {
        if (!agentes.ContainsKey(id)) return;
        bool tiene = escoltas.ContainsKey(id);
        if (escoltando && !tiene)
        {
            GameObject piloto = Crear(ConstructorEstacion.Elegir(estacion.prefabsPrototipo), Vector3.zero,
                                      agentes[id].transform, new Color(0.9f, 0.9f, 0.3f));
            piloto.transform.localPosition = new Vector3(0.25f, 0f, -0.25f) * estacion.tamCelda;
            piloto.transform.localScale *= 0.7f;
            piloto.name = "PilotoEscoltado";
            escoltas[id] = piloto;
        }
        else if (!escoltando && tiene)
        {
            Destroy(escoltas[id]);
            escoltas.Remove(id);
        }
    }

    // Varios agentes pueden compartir celda: cada uno se recorre un poco según su id.
    Vector3 PosicionAgente(int id, int fila, int col)
    {
        float angulo = id * 60f * Mathf.Deg2Rad;
        Vector3 desfase = new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * 0.22f * estacion.tamCelda;
        return estacion.Celda(fila, col) + desfase;
    }

    // ============================================================ aliens y señales
    /// <summary>tipo: "espora", "criatura" o "" para quitar.</summary>
    void PonerAlien(int fila, int col, string tipo)
    {
        string clave = Clave(fila, col);
        string actual = tipoAlien.ContainsKey(clave) ? tipoAlien[clave] : "";
        if (actual == tipo) return;

        if (aliens.ContainsKey(clave)) Destroy(aliens[clave]);
        aliens.Remove(clave);
        tipoAlien.Remove(clave);
        if (tipo == "") return;

        bool esCriatura = tipo == "criatura";
        GameObject prefab = ConstructorEstacion.Elegir(esCriatura ? estacion.prefabsAlien : estacion.prefabsEsporas);
        GameObject nuevo = Crear(prefab, estacion.Celda(fila, col), raizAliens,
                                 esCriatura ? new Color(0.48f, 0.25f, 0.72f) : new Color(0.45f, 0.8f, 0.3f), true);
        nuevo.name = $"{(esCriatura ? "Criatura" : "Espora")}_{fila}_{col}";
        StartCoroutine(Aparecer(nuevo.transform));
        aliens[clave] = nuevo;
        tipoAlien[clave] = tipo;
    }

    /// <summary>tipo: "desconocida", "piloto" o "" para quitar.</summary>
    void PonerSenal(int fila, int col, string tipo)
    {
        string clave = Clave(fila, col);
        string actual = tipoSenal.ContainsKey(clave) ? tipoSenal[clave] : "";
        if (actual == tipo) return;

        if (senales.ContainsKey(clave)) Destroy(senales[clave]);
        senales.Remove(clave);
        tipoSenal.Remove(clave);
        if (tipo == "") return;

        bool esPiloto = tipo == "piloto";
        GameObject prefab = esPiloto ? ConstructorEstacion.Elegir(estacion.prefabsPrototipo) : estacion.prefabSenal;
        GameObject nuevo = Crear(prefab, estacion.Celda(fila, col), raizSenales, new Color(0.12f, 0.56f, 0.84f));
        nuevo.name = $"{(esPiloto ? "Piloto" : "Senal")}_{fila}_{col}";
        StartCoroutine(Aparecer(nuevo.transform));
        senales[clave] = nuevo;
        tipoSenal[clave] = tipo;
    }

    // ¿En esta celda hay un piloto? Se revisa el estado final y si alguien lo escolta en este turno.
    bool EsPiloto(EstadoJuego estado, int fila, int col)
    {
        foreach (SenalDatos s in estado.senales)
            if (s.fila == fila && s.col == col && s.tipo == "piloto") return true;
        foreach (EventoDatos e in estado.eventos)
            if (e.tipo == "escoltar" && e.fila == fila && e.col == col) return true;
        return false;
    }

    // ============================================================ compuertas y muros
    void CambiarCompuerta(string clave, string estado)
    {
        string anterior = estadoCompuerta.ContainsKey(clave) ? estadoCompuerta[clave] : "cerrada";
        if (anterior == estado || anterior == "destruida") return;
        estadoCompuerta[clave] = estado;

        GameObject prefab = null;                                   // destruida = sin modelo
        if (estado == "abierta") prefab = prefabCompuertaAbierta;
        else if (estado == "cerrada") prefab = estacion.prefabCompuerta;
        CambiarBorde(clave, prefab, $"Compuerta_{estado}_{clave}");
    }

    void CambiarMuro(string clave, int danio)
    {
        int anterior = DanioDe(clave);
        if (danio <= anterior) return;                              // los muros no se reparan
        danioMuro[clave] = danio;

        if (danio == 1) CambiarBorde(clave, prefabParedDanada, $"ParedDanada_{clave}");
        else CambiarBorde(clave, null, "");                         // 2 = destruido, se quita
    }

    int DanioDe(string clave) => danioMuro.ContainsKey(clave) ? danioMuro[clave] : 0;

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

    /// <summary>Clave del borde entre dos celdas vecinas, igual que ConstructorEstacion.</summary>
    static string ClaveEntre(int f1, int c1, int f2, int c2)
    {
        int lado = f1 == f2
            ? (c2 > c1 ? ConstructorEstacion.DERECHA : ConstructorEstacion.IZQUIERDA)
            : (f2 > f1 ? ConstructorEstacion.ABAJO : ConstructorEstacion.ARRIBA);
        return ConstructorEstacion.Clave(f1, c1, lado);
    }

    // ============================================================ efectos
    // Destello de luz que se apaga solo (eclosión naranja, derribado rojo, rescate verde).
    void Destello(Vector3 posicion, Color color, float alcance = 2f)
    {
        GameObject luz = new GameObject("Destello");
        luz.transform.position = posicion + Vector3.up * 0.6f * estacion.tamCelda;
        Light l = luz.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = alcance * estacion.tamCelda;
        l.intensity = 6f;
        StartCoroutine(Apagar(l));
    }

    IEnumerator Apagar(Light l)
    {
        float t = 0f, duracion = 0.6f;
        while (t < duracion)
        {
            t += Time.deltaTime * Velocidad;
            l.intensity = Mathf.Lerp(6f, 0f, t / duracion);
            yield return null;
        }
        Destroy(l.gameObject);
    }

    // Lo nuevo aparece creciendo desde cero.
    IEnumerator Aparecer(Transform t)
    {
        Vector3 escala = t.localScale;
        float tiempo = 0f, duracion = 0.25f;
        while (tiempo < duracion && t != null)
        {
            tiempo += Time.deltaTime * Velocidad;
            t.localScale = escala * Mathf.Clamp01(tiempo / duracion);
            yield return null;
        }
        if (t != null) t.localScale = escala;
    }

    // ============================================================ utilidades
    static string Clave(int fila, int col) => $"{fila},{col}";
    static int Fila(string clave) => int.Parse(clave.Split(',')[0]);
    static int Col(string clave) => int.Parse(clave.Split(',')[1]);

    static List<string> Ausentes(Dictionary<string, string> tipos, HashSet<string> presentes)
    {
        List<string> lista = new List<string>();
        foreach (string clave in tipos.Keys)
            if (!presentes.Contains(clave)) lista.Add(clave);
        return lista;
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
