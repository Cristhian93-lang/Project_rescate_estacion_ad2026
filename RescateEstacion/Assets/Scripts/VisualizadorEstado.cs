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
    [Tooltip("Módulo médico que se pone junto a cada esquina del hangar (enfermería).")]
    public GameObject prefabEnfermeria;
    [Tooltip("Equipo que se reparte en el casco alrededor de la estación (computadoras, tubos, cápsulas).")]
    public GameObject[] prefabsDecoracion;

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
    private readonly Dictionary<int, Vector2Int> celdaAgente = new Dictionary<int, Vector2Int>();   // (fila, col)
    private readonly Dictionary<int, GameObject> escoltas = new Dictionary<int, GameObject>();
    private readonly Dictionary<string, GameObject> aliens = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, string> tipoAlien = new Dictionary<string, string>();
    private readonly Dictionary<string, GameObject> senales = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, string> tipoSenal = new Dictionary<string, string>();
    private readonly Dictionary<string, string> estadoCompuerta = new Dictionary<string, string>();
    private readonly Dictionary<string, int> danioMuro = new Dictionary<string, int>();

    // 0.3.0: rol (aro de color) y ruta (línea) de cada agente.
    private readonly Dictionary<int, GameObject> aros = new Dictionary<int, GameObject>();
    private readonly Dictionary<int, string> roles = new Dictionary<int, string>();
    private readonly Dictionary<int, LineRenderer> lineasRuta = new Dictionary<int, LineRenderer>();
    private static readonly Color ColorRescatador = new Color(0.22f, 0.83f, 0.93f);   // cian
    private static readonly Color ColorGuardian = new Color(0.94f, 0.64f, 0.35f);     // ámbar
    private Material materialLinea;
    private Material materialParticula;   // círculo suave para esporas y eclosiones
    private readonly Dictionary<int, Animator> animadores = new Dictionary<int, Animator>();

    private Transform raizEscuadron, raizAliens, raizSenales;
    private bool primeraVez = true;

    float Velocidad => hud != null ? hud.Velocidad : 1f;

    // Ambientación (espacio, casco, equipo) y sonidos: se crean desde el inicio, antes de la partida.
    void Start()
    {
        gameObject.AddComponent<AmbienteEstacion>().Construir(estacion, prefabsDecoracion);
        CrearEnfermerias();
        StartCoroutine(AjustarAliensIniciales());
        if (FindAnyObjectByType<SonidosEstacion>() == null) gameObject.AddComponent<SonidosEstacion>();
    }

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
        string linea = TextoBitacora(e, estado);
        if (linea != null) hud.AgregarBitacora(linea);
        SonidosEstacion.Reproducir(SonidoDe(e.tipo));

        switch (e.tipo)
        {
            case "mover":
                if (agentes.ContainsKey(e.agente))
                {
                    // Por el centro de las celdas: así cruza las puertas por en medio y no
                    // atraviesa el marco. Si estaba recorrido a un lado (fin de turno), primero
                    // regresa al centro de su celda y luego camina a la siguiente.
                    if (celdaAgente.ContainsKey(e.agente))
                    {
                        Vector2Int c = celdaAgente[e.agente];
                        destinos[e.agente] = estacion.Celda(c.x, c.y);
                        yield return EsperarLlegada();
                    }
                    destinos[e.agente] = estacion.Celda(e.fila, e.col);
                    celdaAgente[e.agente] = new Vector2Int(e.fila, e.col);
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
                    celdaAgente[e.agente] = new Vector2Int(e.fila2, e.col2);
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
                Estallido(estacion.Celda(e.fila, e.col));
                PonerAlien(e.fila, e.col, "criatura");
                break;

            case "golpear_muro":
                string muro = ClaveEntre(e.fila, e.col, e.fila2, e.col2);
                CambiarMuro(muro, DanioDe(muro) + 1);
                break;

            case "revelar":
                // Si era piloto, se queda (o lo escoltan en el siguiente evento); si era traje vacío,
                // se ve un momento apagado (gris) y se desvanece.
                bool esPiloto = EsPiloto(estado, e.fila, e.col);
                PonerSenal(e.fila, e.col, esPiloto ? "piloto" : "");
                if (!esPiloto) StartCoroutine(TrajeVacio(e.fila, e.col));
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
            bool camina = direccion.sqrMagnitude >= 0.0001f;
            Caminar(par.Key, camina);
            if (!camina) continue;

            float paso = velocidadMovimiento * Velocidad * estacion.tamCelda * Time.deltaTime;
            t.position = Vector3.MoveTowards(t.position, destinos[par.Key], paso);
            direccion.y = 0f;
            if (direccion.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(direccion);
        }
        SeguirAgentes();
    }

    // Cambia entre la animación de estar parado y la de caminar (parámetro "caminando" del Animator;
    // se agrega con el menú Rescate > Animación de caminar del escuadrón).
    void Caminar(int id, bool camina)
    {
        if (!animadores.ContainsKey(id))
        {
            Animator a = agentes[id].GetComponentInChildren<Animator>();
            bool tiene = false;
            if (a != null)
                foreach (AnimatorControllerParameter p in a.parameters)
                    if (p.name == "caminando") tiene = true;
            animadores[id] = tiene ? a : null;
        }
        Animator anim = animadores[id];
        if (anim != null) anim.SetBool("caminando", camina);
    }

    // El aro va debajo del agente.
    void SeguirAgentes()
    {
        foreach (KeyValuePair<int, GameObject> par in agentes)
        {
            Vector3 pies = par.Value.transform.position;
            if (aros.ContainsKey(par.Key)) aros[par.Key].transform.position = pies + Vector3.up * 0.02f;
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
            celdaAgente[a.id] = new Vector2Int(a.fila, a.col);
            PonerEscolta(a.id, a.escoltando);
            PonerRol(a.id, a.rol);
            PonerRuta(a);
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
            GameObject nuevo = Crear(prefab, posicion, raizEscuadron, new Color(0.2f, 0.8f, 0.9f), false, true);
            nuevo.name = $"Escuadron_{a.id}";
            agentes[a.id] = nuevo;
            destinos[a.id] = posicion;
            celdaAgente[a.id] = new Vector2Int(a.fila, a.col);
        }
    }

    // El piloto escoltado va pegado al agente, como un hijo suyo.
    void PonerEscolta(int id, bool escoltando)
    {
        if (!agentes.ContainsKey(id)) return;
        bool tiene = escoltas.ContainsKey(id);
        if (escoltando && !tiene)
        {
            GameObject piloto = Crear(ConstructorEstacion.Elegir(estacion.prefabsPrototipo), agentes[id].transform.position,
                                      agentes[id].transform, new Color(0.9f, 0.9f, 0.3f), false, true);
            piloto.transform.localPosition = new Vector3(0f, 0f, -0.3f) * estacion.tamCelda;   // atrás, no al lado (no choca con los marcos)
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
        Vector3 desfase = new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * 0.18f * estacion.tamCelda;
        return estacion.Celda(fila, col) + desfase;
    }

    // ============================================================ enfermerías
    // Las enfermerías son las 4 esquinas del hangar (ahí aparecen los derribados). Para que se vean:
    // una cruz verde en el piso de la esquina y, afuera de la esquina, una plataforma con un módulo
    // médico (la cápsula). No cambia el tablero: las coordenadas del servidor siguen igual.
    void CrearEnfermerias()
    {
        Transform raiz = new GameObject("Enfermerias").transform;
        raiz.SetParent(estacion.transform, false);
        int ultimaFila = ConstructorEstacion.FILAS + 1, ultimaCol = ConstructorEstacion.COLUMNAS + 1;
        int[,] esquinas = { { 0, 0 }, { 0, ultimaCol }, { ultimaFila, 0 }, { ultimaFila, ultimaCol } };
        float t = estacion.tamCelda;
        Color verde = new Color(0.25f, 0.95f, 0.55f);

        for (int i = 0; i < 4; i++)
        {
            int f = esquinas[i, 0], c = esquinas[i, 1];
            Vector3 centro = estacion.Celda(f, c);
            // Hacia afuera de la estación, en diagonal.
            Vector3 afuera = new Vector3(c == 0 ? -1f : 1f, 0f, f == 0 ? 1f : -1f);
            Vector3 lugar = centro + afuera * t;

            // Cruz en el piso de la esquina (dos barras planas que brillan).
            for (int k = 0; k < 2; k++)
            {
                GameObject barra = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(barra.GetComponent<Collider>());
                barra.name = "Cruz";
                barra.transform.SetParent(raiz, false);
                barra.transform.position = centro + Vector3.up * 0.015f;
                barra.transform.localScale = k == 0 ? new Vector3(0.55f * t, 0.01f, 0.16f * t) : new Vector3(0.16f * t, 0.01f, 0.55f * t);
                Pintar(barra, verde, 1.5f);
            }

            // Plataforma afuera de la esquina, con el módulo médico encima.
            GameObject piso = estacion.prefabPisoHangar != null
                ? Instantiate(estacion.prefabPisoHangar, lugar, Quaternion.identity, raiz)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            piso.name = "PlataformaEnfermeria";
            if (estacion.prefabPisoHangar == null)
            {
                piso.transform.SetParent(raiz, false);
                piso.transform.position = lugar + Vector3.down * 0.05f;
                piso.transform.localScale = new Vector3(t, 0.1f, t);
            }

            if (prefabEnfermeria != null)
            {
                GameObject modulo = Crear(prefabEnfermeria, lugar, raiz, verde, false, true);
                modulo.name = "ModuloMedico";
                AjustarTamano(modulo, 0.8f * t);
                // Que mire hacia la esquina, donde aparecen los derribados.
                Vector3 haciaEsquina = -afuera;
                modulo.transform.rotation = Quaternion.LookRotation(haciaEsquina);
            }

            // Luz verde suave para que se distinga desde lejos.
            GameObject luz = new GameObject("LuzEnfermeria");
            luz.transform.SetParent(raiz, false);
            luz.transform.position = (centro + lugar) * 0.5f + Vector3.up * 1.2f * t;
            Light l = luz.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = verde;
            l.range = 2.2f * t;
            l.intensity = 1.5f;
        }
    }

    // Los aliens que pone ConstructorEstacion (los de final.txt, en la pantalla de inicio) también
    // se achican; se espera un cuadro para que ConstructorEstacion ya los haya creado.
    IEnumerator AjustarAliensIniciales()
    {
        yield return null;
        Transform raiz = estacion.transform.Find("Aliens");
        if (raiz == null) yield break;
        foreach (Transform alien in raiz) CaberEnCelda(alien.gameObject, 0.7f);
    }

    // Si el modelo es más ancho que "fraccion" de la celda (visto desde arriba), lo achica.
    // Algunas criaturas miden más de una casilla y, giradas al azar, se salían por los muros.
    void CaberEnCelda(GameObject go, float fraccion)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        float ancho = Mathf.Max(b.size.x, b.size.z);
        float maximo = fraccion * estacion.tamCelda;
        if (ancho > maximo) go.transform.localScale *= maximo / ancho;
    }

    // Escala el modelo para que su lado más grande mida "medida" (los assets traen tamaños distintos).
    static void AjustarTamano(GameObject go, float medida)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        float mayor = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (mayor > 0.0001f) go.transform.localScale *= medida / mayor;
    }

    static void Pintar(GameObject go, Color color, float brillo)
    {
        Renderer r = go.GetComponent<Renderer>();
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (r == null || s == null) return;
        Material m = new Material(s);
        m.SetColor("_BaseColor", color * brillo);
        r.material = m;
    }

#if UNITY_EDITOR
    // Si no se asignó el módulo médico en el Inspector, se usa la cápsula de Prefabs/Decoracion.
    void OnValidate()
    {
        if (prefabEnfermeria == null)
        {
            prefabEnfermeria = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Decoracion/Capsula.prefab");
            UnityEditor.EditorUtility.SetDirty(this);   // para que se guarde en la escena
        }
        if (prefabsDecoracion == null || prefabsDecoracion.Length == 0)
        {
            prefabsDecoracion = new[] {
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Decoracion/Computadora.prefab"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Decoracion/TuboExperimento.prefab"),
                UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Decoracion/Capsula.prefab") };
            UnityEditor.EditorUtility.SetDirty(this);
        }
    }
#endif

    // ============================================================ roles, rutas y bitácora (0.3.0)
    // Aro plano de color debajo del agente: cian rescatador, ámbar guardián; sin aro en la aleatoria.
    void PonerRol(int id, string rol)
    {
        if (rol == null) rol = "";
        string actual = roles.ContainsKey(id) ? roles[id] : "";
        if (actual == rol) return;
        roles[id] = rol;

        if (aros.ContainsKey(id)) { Destroy(aros[id]); aros.Remove(id); }
        if (rol == "") return;

        GameObject aro = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(aro.GetComponent<Collider>());
        aro.name = $"Aro_{id}_{rol}";
        aro.transform.SetParent(raizEscuadron);
        aro.transform.localScale = new Vector3(0.55f, 0.01f, 0.55f) * estacion.tamCelda;
        aro.GetComponent<Renderer>().material.color = rol == "guardian" ? ColorGuardian : ColorRescatador;
        aros[id] = aro;
        SeguirAgentes();
    }

    // Línea desde el agente por las celdas de su ruta hasta su objetivo.
    void PonerRuta(AgenteDatos a)
    {
        if (!lineasRuta.ContainsKey(a.id))
        {
            LineRenderer nueva = new GameObject($"Ruta_{a.id}").AddComponent<LineRenderer>();
            nueva.transform.SetParent(raizEscuadron);
            if (materialLinea == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                materialLinea = new Material(shader);
            }
            nueva.material = materialLinea;
            nueva.useWorldSpace = true;
            nueva.startWidth = nueva.endWidth = 0.06f * estacion.tamCelda;
            lineasRuta[a.id] = nueva;
        }

        LineRenderer linea = lineasRuta[a.id];
        if (a.ruta == null || a.ruta.Length == 0)
        {
            linea.positionCount = 0;
            return;
        }
        Color color = a.rol == "guardian" ? ColorGuardian : ColorRescatador;
        linea.startColor = color;
        linea.endColor = new Color(color.r, color.g, color.b, 0.25f);
        linea.positionCount = a.ruta.Length + 1;
        // Empieza en el centro de la celda del agente (no en sus pies, que están recorridos
        // un poco para que no se encimen): así la línea solo va en horizontal o vertical.
        linea.SetPosition(0, estacion.Celda(a.fila, a.col) + Vector3.up * 0.06f);
        for (int i = 0; i < a.ruta.Length; i++)
            linea.SetPosition(i + 1, estacion.Celda(a.ruta[i].fila, a.ruta[i].col) + Vector3.up * 0.06f);
    }

    // Lo importante del turno en palabras, para la bitácora del HUD. null = no se anota.
    // Qué sonido lleva cada evento (null = ninguno).
    static string SonidoDe(string tipo)
    {
        switch (tipo)
        {
            case "eclosion": return "eclosion";
            case "nueva_espora": return "espora";
            case "nueva_criatura": return "criatura";
            case "abrir_compuerta":
            case "cerrar_compuerta": return "compuerta";
            case "rescatar": return "rescate";
            case "derribado": return "derribado";
            case "piloto_perdido": return "perdido";
            case "revelar": return "revelar";
            default: return null;
        }
    }

    // Última tarea que anunció cada agente: el servidor repite "reclamar" cada turno con la
    // misma celda y la bitácora se llenaba de renglones iguales.
    private readonly Dictionary<int, Vector2Int> ultimoReclamo = new Dictionary<int, Vector2Int>();

    string TextoBitacora(EventoDatos e, EstadoJuego estado)
    {
        string quien = $"Escuadrón {e.agente}";
        if (e.tipo == "reclamar")
        {
            // En un mismo turno el agente puede cambiar de tarea varias veces mientras gasta sus PA;
            // en la bitácora solo se anota la última.
            int i = System.Array.IndexOf(estado.eventos, e);
            for (int k = i + 1; i >= 0 && k < estado.eventos.Length; k++)
                if (estado.eventos[k].tipo == "reclamar" && estado.eventos[k].agente == e.agente) return null;
            Vector2Int celda = new Vector2Int(e.fila, e.col);
            if (ultimoReclamo.TryGetValue(e.agente, out Vector2Int antes) && antes == celda) return null;
            ultimoReclamo[e.agente] = celda;
        }
        switch (e.tipo)
        {
            case "rescatar": return $"<color=#38D3EC>{quien} rescató a un piloto</color>";
            case "escoltar": return $"{quien} escolta a un piloto";
            case "revelar":
                return EsPiloto(estado, e.fila, e.col)
                    ? $"<color=#38D3EC>{quien} encontró a un piloto en ({e.fila}, {e.col})</color>"
                    : $"{quien} revisó la señal: era un traje vacío";
            case "derribado": return $"<color=#FF6B6B>{quien} fue derribado: va a la enfermería</color>";
            case "piloto_perdido": return $"<color=#FF6B6B>Se perdió un piloto en ({e.fila}, {e.col})</color>";
            case "eclosion": return $"<color=#F0A35A>¡Eclosión en ({e.fila}, {e.col})!</color>";
            case "nueva_senal": return $"Nueva señal de energía en ({e.fila}, {e.col})";
            case "reclamar": return $"{quien} toma la tarea en ({e.fila}, {e.col})";
            case "cambiar_rol":
                foreach (AgenteDatos a in estado.agentes)
                    if (a.id == e.agente) return $"{quien} ahora es {(a.rol == "guardian" ? "guardián" : "rescatador")}";
                return null;
            default: return null;
        }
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
        CaberEnCelda(nuevo, 0.7f);                              // que no atraviese los muros de la celda
        if (!esCriatura) NubeDeEsporas(nuevo.transform);       // el "humo" del juego original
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
        GameObject nuevo = Crear(prefab, estacion.Celda(fila, col), raizSenales, new Color(0.12f, 0.56f, 0.84f), false, esPiloto);
        nuevo.name = $"{(esPiloto ? "Piloto" : "Senal")}_{fila}_{col}";
        StartCoroutine(Aparecer(nuevo.transform));
        senales[clave] = nuevo;
        tipoSenal[clave] = tipo;
    }

    // ¿En esta celda hay un piloto? Se revisa el estado final y si alguien lo escolta en este turno.
    static bool EsPiloto(EstadoJuego estado, int fila, int col)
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
    // Destello suave: sube y baja poco a poco, con poca intensidad y siempre dura 0.8 s reales
    // (aunque la simulación vaya en x4), para no hacer parpadeos rápidos en pantalla
    // (pauta de accesibilidad: nada que destelle más de 3 veces por segundo).
    void Destello(Vector3 posicion, Color color, float alcance = 2f)
    {
        if (Time.unscaledTime - ultimoDestello < 0.35f) return;   // como máximo ~3 por segundo
        ultimoDestello = Time.unscaledTime;
        GameObject luz = new GameObject("Destello");
        luz.transform.position = posicion + Vector3.up * 0.6f * estacion.tamCelda;
        Light l = luz.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = alcance * estacion.tamCelda;
        l.intensity = 0f;
        StartCoroutine(Apagar(l));
    }

    private float ultimoDestello = -10f;
    const float IntensidadDestello = 2.5f;

    IEnumerator Apagar(Light l)
    {
        float t = 0f, duracion = 0.8f;
        while (t < duracion)
        {
            t += Time.unscaledDeltaTime;
            l.intensity = IntensidadDestello * Mathf.Sin(Mathf.Clamp01(t / duracion) * Mathf.PI);   // sube y baja suave
            yield return null;
        }
        Destroy(l.gameObject);
    }

    // Nube de esporas: partículas verdes que flotan alrededor de la espora (el humo de Flash Point).
    void NubeDeEsporas(Transform espora)
    {
        ParticleSystem ps = CrearParticulas("NubeEsporas", espora, false);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 2.2f;
        main.startSpeed = 0.08f * estacion.tamCelda;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = new Color(0.48f, 0.83f, 0.42f, 0.8f);
        main.gravityModifier = -0.02f;                        // suben despacio
        main.maxParticles = 40;
        var emision = ps.emission;
        emision.rateOverTime = 9f;
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.3f * estacion.tamCelda;
        ps.transform.localPosition = Vector3.up * 0.3f;
        ps.Play();
    }

    // Eclosión: estallido de esporas y fragmentos morados y naranjas que salen disparados y se apagan.
    void Estallido(Vector3 posicion)
    {
        ParticleSystem ps = CrearParticulas("Eclosion", null, true);
        ps.transform.position = posicion + Vector3.up * 0.35f * estacion.tamCelda;
        var main = ps.main;
        main.loop = false;
        main.duration = 0.6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * estacion.tamCelda, 2.6f * estacion.tamCelda);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.69f, 0.48f, 0.88f), new Color(1f, 0.55f, 0.15f));
        main.gravityModifier = 0.6f;
        main.simulationSpeed = Velocidad;
        main.stopAction = ParticleSystemStopAction.Destroy;  // se borra solo al terminar
        var emision = ps.emission;
        emision.rateOverTime = 0f;
        emision.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.15f * estacion.tamCelda;
        ps.Play();
    }

    // Crea un sistema de partículas con un material de círculo suave, apagado para configurarlo.
    ParticleSystem CrearParticulas(string nombre, Transform padre, bool seApaga)
    {
        GameObject obj = new GameObject(nombre);
        if (padre != null) obj.transform.SetParent(padre, false);
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var color = ps.colorOverLifetime;                     // se desvanecen al final
        color.enabled = true;
        Gradient degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(degradado);

        if (materialParticula == null)
        {
            materialParticula = new Material(Shader.Find("Sprites/Default"));
            materialParticula.mainTexture = CirculoSuave();
        }
        obj.GetComponent<ParticleSystemRenderer>().material = materialParticula;
        return ps;
    }

    // Textura de 32x32 con un círculo que se difumina hacia el borde (para que las partículas no sean cuadros).
    static Texture2D CirculoSuave()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
        tex.Apply();
        return tex;
    }

    // Traje vacío (falsa alarma): un Prototipo gris que se encoge y desaparece.
    IEnumerator TrajeVacio(int fila, int col)
    {
        GameObject traje = Crear(ConstructorEstacion.Elegir(estacion.prefabsPrototipo), estacion.Celda(fila, col),
                                 raizSenales, Color.gray, false, true);
        traje.name = $"TrajeVacio_{fila}_{col}";
        foreach (Renderer r in traje.GetComponentsInChildren<Renderer>())
            r.material.color = new Color(0.35f, 0.38f, 0.42f);
        Vector3 escala = traje.transform.localScale;
        float t = 0f, duracion = 1.2f;
        while (t < duracion && traje != null)
        {
            t += Time.deltaTime * Velocidad;
            traje.transform.localScale = escala * (1f - Mathf.Clamp01((t - 0.6f) / 0.6f));
            yield return null;
        }
        if (traje != null) Destroy(traje);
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

    /// <summary>
    /// Crea el prefab; si falta, una esfera de color (como el graybox).
    /// alPiso: el modelo va dentro de un objeto vacío y se baja hasta que sus pies toquen el piso
    /// (los modelos del Space Kit tenían los pies arriba de una esfera que se quitó).
    /// </summary>
    GameObject Crear(GameObject prefab, Vector3 posicion, Transform padre, Color color, bool girarAlAzar = false, bool alPiso = false)
    {
        Quaternion giro = girarAlAzar ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : Quaternion.identity;
        if (prefab != null && alPiso)
        {
            GameObject contenedor = new GameObject(prefab.name);
            contenedor.transform.SetParent(padre);
            contenedor.transform.SetPositionAndRotation(posicion, giro);
            GameObject modelo = Instantiate(prefab, posicion, giro, contenedor.transform);
            float piso = posicion.y;
            bool hay = false;
            float minimo = 0f;
            foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>())   // solo los activos
            {
                if (!hay || r.bounds.min.y < minimo) minimo = r.bounds.min.y;
                hay = true;
            }
            if (hay) modelo.transform.position += Vector3.up * (piso - minimo);
            return contenedor;
        }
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
