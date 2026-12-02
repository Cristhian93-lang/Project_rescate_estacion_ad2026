using UnityEngine;

/// <summary>
/// Cámara inclinada para recorrer la estación: ve desde arriba pero "acostada" un poco,
/// así se ven los muros de frente, los daños y los efectos.
/// Gira alrededor de un punto del piso (el objetivo) a cierta distancia.
///   - Mover: WASD o flechas, o arrastrar con el botón derecho del mouse.
///   - Zoom: rueda del mouse (o + y -).
///   - Girar alrededor de la estación: Q y E.
///   - R: regresar a la vista inicial.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CamaraEstacion : MonoBehaviour
{
    [Header("Vista")]
    [Tooltip("Grados hacia abajo: 90 = completamente desde arriba, 0 = de frente.")]
    [Range(30f, 90f)] public float inclinacion = 55f;
    [Tooltip("Desactívalo para usar cámara ortográfica (sin perspectiva) con la misma inclinación.")]
    public bool usarPerspectiva = true;
    public float campoDeVision = 40f;

    [Header("Punto al que mira (centro de la estación)")]
    public Vector3 objetivo = new Vector3(4.5f, 0f, -3.6f);
    public float distancia = 12f;

    [Header("Controles")]
    public float velocidad = 6f;
    public float velocidadZoom = 2f;
    public float distanciaMinima = 4f;
    public float distanciaMaxima = 18f;
    [Tooltip("Grados por segundo al girar con Q y E.")]
    public float velocidadGiro = 90f;

    [Header("Límites del recorrido (en casillas)")]
    public Vector2 limiteX = new Vector2(-1f, 10f);
    public Vector2 limiteZ = new Vector2(-8f, 1f);

    [Tooltip("Grados por segundo que orbita la cámara mientras se ve la pantalla de inicio.")]
    public float velocidadIntro = 6f;

    private Camera camara;
    private HUDController hud;
    private bool estabaEnInicio = false;
    private float giro = 0f;                       // giro horizontal alrededor de la estación
    private Vector3 objetivoInicial;
    private float distanciaInicial, giroInicial;

    void Start()
    {
        camara = GetComponent<Camera>();
        hud = FindFirstObjectByType<HUDController>();
        camara.orthographic = !usarPerspectiva;
        camara.fieldOfView = campoDeVision;
        objetivoInicial = objetivo;
        distanciaInicial = distancia;
        giroInicial = giro;
        Colocar();
    }

    // LateUpdate: la cámara se mueve después de todo lo demás (Lab 1-2).
    // Se usa unscaledDeltaTime para que funcione aunque la simulación esté en pausa.
    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;

        // Intro: mientras está la pantalla de inicio la cámara gira sola alrededor de la estación;
        // al presionar Iniciar regresa a la vista inicial.
        bool enInicio = hud != null && hud.EnInicio;
        if (enInicio)
        {
            giro += velocidadIntro * dt;
            estabaEnInicio = true;
            Colocar();
            return;
        }
        if (estabaEnInicio)
        {
            estabaEnInicio = false;
            objetivo = objetivoInicial;
            distancia = distanciaInicial;
            giro = giroInicial;
        }

        // Girar alrededor del objetivo.
        if (Input.GetKey(KeyCode.Q)) giro += velocidadGiro * dt;
        if (Input.GetKey(KeyCode.E)) giro -= velocidadGiro * dt;

        // Mover en el piso según hacia dónde mira la cámara (W = hacia adelante en la pantalla).
        Quaternion soloGiro = Quaternion.Euler(0f, giro, 0f);
        Vector3 adelante = soloGiro * Vector3.forward;
        Vector3 derecha = soloGiro * Vector3.right;
        Vector3 mov = derecha * Input.GetAxisRaw("Horizontal") + adelante * Input.GetAxisRaw("Vertical");
        objetivo += mov.normalized * velocidad * dt;

        // Mover arrastrando con el botón derecho.
        if (Input.GetMouseButton(1))
        {
            float escala = distancia / 10f;
            objetivo -= (derecha * Input.GetAxis("Mouse X") + adelante * Input.GetAxis("Mouse Y")) * escala;
        }

        objetivo.x = Mathf.Clamp(objetivo.x, limiteX.x, limiteX.y);
        objetivo.z = Mathf.Clamp(objetivo.z, limiteZ.x, limiteZ.y);

        // Zoom: acercar o alejar la cámara del objetivo.
        float rueda = Input.mouseScrollDelta.y;
        if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus)) rueda += 3f * dt;
        if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) rueda -= 3f * dt;
        distancia = Mathf.Clamp(distancia - rueda * velocidadZoom, distanciaMinima, distanciaMaxima);

        // Regresar a la vista inicial.
        if (Input.GetKeyDown(KeyCode.R))
        {
            objetivo = objetivoInicial;
            distancia = distanciaInicial;
            giro = giroInicial;
        }

        Colocar();
    }

    /// <summary>Pone la cámara a "distancia" del objetivo, inclinada y mirándolo.</summary>
    void Colocar()
    {
        Quaternion rotacion = Quaternion.Euler(inclinacion, giro, 0f);
        transform.rotation = rotacion;
        transform.position = objetivo - rotacion * Vector3.forward * distancia;

        // En ortográfica el zoom es el tamaño de la vista, no la distancia.
        if (!usarPerspectiva) camara.orthographicSize = distancia * 0.45f;
    }
}
