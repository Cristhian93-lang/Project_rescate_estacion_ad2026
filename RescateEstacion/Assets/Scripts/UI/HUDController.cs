using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// HUD de la simulación.
/// Muestra turno, rescatados, perdidos y daño al casco, y expone los
/// controles de simulación. VisualizadorEstado llama a los métodos Set...
/// con los datos del servidor y ClienteServidor lee Corriendo, Velocidad y Estrategia.
/// </summary>
public class HUDController : MonoBehaviour
{
    // Límites del reto (condiciones de victoria / derrota)
    public const int MaxRescatados = 7;
    public const int MaxPerdidos = 4;
    public const int MaxDanio = 24;   // el profesor indicó 24

    [Header("Indicadores")]
    [SerializeField] private TMP_Text turnoText;
    [SerializeField] private TMP_Text rescatadosText;
    [SerializeField] private TMP_Text perdidosText;
    [SerializeField] private TMP_Text danioText;
    [SerializeField] private Slider danioBar;          // barra de daño al casco

    [Header("Controles")]
    [SerializeField] private Button iniciarButton;
    [SerializeField] private Button pausarButton;
    [SerializeField] private Button velocidadButton;
    [SerializeField] private TMP_Text velocidadLabel;  // texto dentro del botón de velocidad
    [SerializeField] private TMP_Dropdown estrategiaDropdown;

    [Header("Colores de alerta")]
    [SerializeField] private Color colorNormal = Color.white;
    [SerializeField] private Color colorAlerta = new Color(1f, 0.75f, 0.2f);   // ámbar
    [SerializeField] private Color colorPeligro = new Color(1f, 0.3f, 0.3f);   // rojo

    private readonly float[] velocidades = { 1f, 2f, 4f };
    private int indiceVelocidad = 0;
    private bool corriendo = false;
    private GameObject panelMensaje, panelInicio;
    private TMP_Text textoMensaje, textoBitacora, textoBriefing, textoAviso;
    private float tiempoInicio;
    private readonly System.Collections.Generic.List<string> bitacora = new System.Collections.Generic.List<string>();
    private const int LineasBitacora = 7;

    // Recuerda la estrategia elegida aunque la escena se recargue al terminar una partida.
    private static int estrategiaGuardada = 0;

    // Lo que lee ClienteServidor para saber si pedir turnos, qué tan rápido y con qué estrategia.
    public bool Corriendo => corriendo;
    public float Velocidad => velocidades[indiceVelocidad];
    public string Estrategia => estrategiaDropdown.value == 0 ? "aleatoria" : "mejorada";
    /// <summary>True mientras se ve la pantalla de inicio (la cámara orbita la estación).</summary>
    public bool EnInicio => panelInicio != null && panelInicio.activeSelf;

    private void Start()
    {
        // Tipografía y estilo sci-fi (EstiloHUD.cs), sin tocar el prefab.
        if (GetComponent<EstiloHUD>() == null) gameObject.AddComponent<EstiloHUD>();

        // Opciones del selector de estrategia
        estrategiaDropdown.ClearOptions();
        estrategiaDropdown.AddOptions(new System.Collections.Generic.List<string> { "Aleatoria", "Mejorada" });
        estrategiaDropdown.value = estrategiaGuardada;

        // Eventos de los botones
        iniciarButton.onClick.AddListener(OnIniciar);
        pausarButton.onClick.AddListener(OnPausar);
        velocidadButton.onClick.AddListener(OnCambiarVelocidad);
        estrategiaDropdown.onValueChanged.AddListener(OnCambiarEstrategia);

        if (danioBar != null)
        {
            danioBar.minValue = 0;
            danioBar.maxValue = MaxDanio;
            danioBar.interactable = false;
        }

        // Estado inicial
        SetTurno(0);
        SetRescatados(0);
        SetPerdidos(0);
        SetDanio(0);
        ActualizarVelocidadLabel();
        ActualizarBotones();
        MostrarInicio();
    }

    // ---------- Métodos que llenará el servidor más adelante ----------

    public void SetTurno(int turno)
    {
        turnoText.text = Indicador("TURNO", $"{turno}");
    }

    public void SetRescatados(int n)
    {
        rescatadosText.text = Indicador("RESCATADOS", $"{n}<color=#8FA3B3>/{MaxRescatados}</color>");
        rescatadosText.color = colorNormal;
    }

    public void SetPerdidos(int n)
    {
        perdidosText.text = Indicador("PERDIDOS", $"{n}<color=#8FA3B3>/{MaxPerdidos}</color>");
        perdidosText.color = n >= MaxPerdidos - 1 ? colorPeligro : (n > 0 ? colorAlerta : colorNormal);
    }

    public void SetDanio(int n)
    {
        danioText.text = Indicador("CASCO", $"{n}<color=#8FA3B3>/{MaxDanio}</color>");
        float pct = (float)n / MaxDanio;
        danioText.color = pct >= 0.75f ? colorPeligro : (pct >= 0.5f ? colorAlerta : colorNormal);
        if (danioBar != null) danioBar.value = n;
        EstiloHUD.ColorBarra(danioBar, pct >= 0.75f ? colorPeligro : (pct >= 0.5f ? colorAlerta : EstiloHUD.Cian));
    }

    // Etiqueta chica gris y valor grande: "TURNO  12".
    private static string Indicador(string etiqueta, string valor)
    {
        return $"<size=62%><color=#8FA3B3>{etiqueta}</color></size>  <b>{valor}</b>";
    }

    // ---------- Paneles creados desde código (no se modifica el prefab del HUD) ----------

    /// <summary>
    /// Pantalla de inicio estilo "transmisión entrante": sin recuadro, alineada a la izquierda,
    /// con una barra cian, el mensaje escribiéndose letra por letra y la cámara orbitando la estación.
    /// Se oculta al presionar Iniciar.
    /// </summary>
    public void MostrarInicio()
    {
        if (panelInicio == null)
        {
            // Velo oscuro de toda la pantalla: deja ver la estación detrás.
            panelInicio = new GameObject("PantallaInicio", typeof(RectTransform), typeof(Image));
            panelInicio.transform.SetParent(transform, false);
            RectTransform velo = panelInicio.GetComponent<RectTransform>();
            velo.anchorMin = Vector2.zero;
            velo.anchorMax = Vector2.one;
            velo.offsetMin = velo.offsetMax = Vector2.zero;
            Image fondo = panelInicio.GetComponent<Image>();
            fondo.color = new Color(0.01f, 0.03f, 0.05f, 0.6f);
            fondo.raycastTarget = false;

            // Barra cian vertical a la izquierda, como en una consola.
            GameObject barra = new GameObject("Barra", typeof(RectTransform), typeof(Image));
            barra.transform.SetParent(panelInicio.transform, false);
            RectTransform rb = barra.GetComponent<RectTransform>();
            rb.anchorMin = rb.anchorMax = new Vector2(0f, 0.5f);
            rb.pivot = new Vector2(0f, 0.5f);
            rb.anchoredPosition = new Vector2(150f, 20f);
            rb.sizeDelta = new Vector2(6f, 560f);
            Image ib = barra.GetComponent<Image>();
            ib.color = new Color(0.22f, 0.83f, 0.93f, 0.9f);
            ib.raycastTarget = false;

            textoBriefing = CrearTexto("Briefing", panelInicio.transform, new Vector2(0f, 0.5f),
                                       new Vector2(185f, 20f), new Vector2(1150f, 600f), new Vector2(0f, 0.5f));
            textoBriefing.alignment = TextAlignmentOptions.MidlineLeft;
            textoBriefing.fontSize = 27;
            textoBriefing.color = new Color(0.88f, 0.93f, 0.96f);
            textoBriefing.text =
                "<size=62%><color=#38D3EC><cspace=0.3em>TRANSMISIÓN ENTRANTE  //  ALIANZA  //  ESTACIÓN ORIÓN-7</cspace></color></size>\n" +
                "<size=230%><b>CÓDIGO ROJO</b></size>\n" +
                "<size=120%><color=#F0A35A>Fuga de una especie parásita en el laboratorio</color></size>\n\n" +
                "Sus <color=#7BD36A>esporas</color> eclosionan en <color=#B07BE0>criaturas</color> que destrozan los mamparos. " +
                "Los Prototipos M se apagaron con sus pilotos dentro.\n" +
                "El escuadrón de rescate entra desde el hangar.\n\n" +
                "<color=#38D3EC>»</color> <b>OBJETIVO</b>   rescatar 7 pilotos\n" +
                "<color=#FF6B6B>»</color> <b>FALLA</b>   4 pilotos perdidos o 24 de daño al casco\n" +
                "<color=#38D3EC>»</color> <b>ESCUADRÓN</b>   <color=#38D3EC>aro cian</color> rescatador  ·  " +
                "<color=#F0A35A>aro ámbar</color> guardián  ·  la línea es su ruta";
            textoBriefing.maxVisibleCharacters = 0;      // se escribe letra por letra
            EstiloHUD.Fuente(textoBriefing, true);

            textoAviso = CrearTexto("Aviso", panelInicio.transform, new Vector2(0.5f, 0f),
                                    new Vector2(0f, 175f), new Vector2(1200f, 50f), new Vector2(0.5f, 0f));
            textoAviso.alignment = TextAlignmentOptions.Center;
            textoAviso.fontSize = 26;
            textoAviso.color = new Color(0.22f, 0.83f, 0.93f);
            textoAviso.text = "<cspace=0.25em>[ ELIGE LA ESTRATEGIA Y PRESIONA INICIAR ]</cspace>\n" +
                              "<size=70%><color=#8FA3B3>Cámara: WASD · rueda · Q/E girar · R volver</color></size>";
            ((RectTransform)textoAviso.transform).sizeDelta = new Vector2(1200f, 90f);
        }
        tiempoInicio = 0f;
        panelInicio.SetActive(true);
    }

    // Efecto de máquina de escribir en la pantalla de inicio y aviso que parpadea.
    private void Update()
    {
        if (!EnInicio) return;
        tiempoInicio += Time.unscaledDeltaTime;
        textoBriefing.maxVisibleCharacters = (int)(tiempoInicio * 70f);
        float brillo = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(tiempoInicio * 2.2f));
        Color c = textoAviso.color;
        textoAviso.color = new Color(c.r, c.g, c.b, brillo);
    }

    private TMP_Text CrearTexto(string nombre, Transform padre, Vector2 ancla, Vector2 posicion, Vector2 tamano, Vector2 pivote)
    {
        GameObject obj = new GameObject(nombre, typeof(RectTransform));
        obj.transform.SetParent(padre, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = ancla;
        rt.pivot = pivote;
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamano;
        TextMeshProUGUI texto = obj.AddComponent<TextMeshProUGUI>();
        texto.raycastTarget = false;
        EstiloHUD.Fuente(texto);
        return texto;
    }

    /// <summary>Agrega una línea a la bitácora (esquina superior izquierda); se quedan las últimas.</summary>
    public void AgregarBitacora(string linea)
    {
        if (textoBitacora == null)
        {
            // Angosta y pegada a la orilla para no tapar la estación.
            textoBitacora = CrearPanel("Bitacora", new Vector2(0f, 1f), new Vector2(12f, -125f),
                                       new Vector2(430f, 250f), 0.55f, out _, new Vector2(0f, 1f));
            textoBitacora.fontSize = 18;
            EstiloHUD.Fuente(textoBitacora, true);
            textoBitacora.alignment = TextAlignmentOptions.TopLeft;
            textoBitacora.color = Color.white;
        }
        bitacora.Add(linea);
        if (bitacora.Count > LineasBitacora) bitacora.RemoveAt(0);
        textoBitacora.text = "<color=#38D3EC><b>BITÁCORA</b></color>\n" + string.Join("\n", bitacora);
    }

    /// <summary>
    /// Panel de resultados al centro (fin de partida): título y datos de la partida.
    /// </summary>
    public void MostrarMensaje(string texto, bool esVictoria)
    {
        if (panelMensaje == null)
        {
            textoMensaje = CrearPanel("MensajeFinal", new Vector2(0.5f, 0.5f), Vector2.zero,
                                      new Vector2(950f, 420f), 0.88f, out panelMensaje);
            textoMensaje.alignment = TextAlignmentOptions.Center;
            textoMensaje.fontSize = 52;
        }
        textoMensaje.text = texto + "\n<size=45%>Presiona Iniciar para jugar otra</size>";
        textoMensaje.color = esVictoria ? new Color(0.22f, 0.83f, 0.93f) : colorPeligro;   // cian o rojo
        panelMensaje.SetActive(true);
    }

    // Crea un panel oscuro con un texto adentro. No bloquea los clics de los botones.
    private TMP_Text CrearPanel(string nombre, Vector2 ancla, Vector2 posicion, Vector2 tamano, float opacidad,
                                out GameObject panelCreado, Vector2? pivote = null)
    {
        panelCreado = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        panelCreado.transform.SetParent(transform, false);
        RectTransform panel = panelCreado.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = ancla;
        panel.pivot = pivote ?? new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = posicion;
        panel.sizeDelta = tamano;
        Image fondo = panelCreado.GetComponent<Image>();
        fondo.color = new Color(0.02f, 0.06f, 0.09f, opacidad);
        fondo.raycastTarget = false;

        GameObject hijo = new GameObject("Texto", typeof(RectTransform));
        hijo.transform.SetParent(panelCreado.transform, false);
        RectTransform caja = hijo.GetComponent<RectTransform>();
        caja.anchorMin = Vector2.zero;
        caja.anchorMax = Vector2.one;
        caja.offsetMin = new Vector2(24f, 16f);
        caja.offsetMax = new Vector2(-24f, -16f);
        TextMeshProUGUI texto = hijo.AddComponent<TextMeshProUGUI>();
        texto.raycastTarget = false;
        EstiloHUD.Fuente(texto);
        return texto;
    }

    /// <summary>Pausa desde código (partida terminada o sin conexión al servidor).</summary>
    public void Detener()
    {
        corriendo = false;
        ActualizarBotones();
    }

    // ---------- Controles ----------

    private void OnIniciar()
    {
        corriendo = true;
        if (panelInicio != null) panelInicio.SetActive(false);
        ActualizarBotones();
        Debug.Log("[HUD] Iniciar simulación");
    }

    private void OnPausar()
    {
        corriendo = false;
        ActualizarBotones();
        Debug.Log("[HUD] Pausar simulación");
    }

    private void OnCambiarVelocidad()
    {
        indiceVelocidad = (indiceVelocidad + 1) % velocidades.Length;
        ActualizarVelocidadLabel();
        Debug.Log($"[HUD] Velocidad x{velocidades[indiceVelocidad]}");
    }

    private void OnCambiarEstrategia(int indice)
    {
        estrategiaGuardada = indice;
        Debug.Log($"[HUD] Estrategia: {estrategiaDropdown.options[indice].text}");
    }

    private void ActualizarVelocidadLabel()
    {
        if (velocidadLabel != null) velocidadLabel.text = $"x{velocidades[indiceVelocidad]}";
    }

    private void ActualizarBotones()
    {
        // Solo un botón activo a la vez; la estrategia se bloquea mientras corre
        iniciarButton.interactable = !corriendo;
        pausarButton.interactable = corriendo;
        estrategiaDropdown.interactable = !corriendo;
    }
}
