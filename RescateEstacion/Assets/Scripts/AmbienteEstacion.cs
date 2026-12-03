using UnityEngine;

/// <summary>
/// Ambientación alrededor de la estación, para que no se vea el fondo gris de Unity:
///   - Espacio: fondo casi negro, estrellas (partículas quietas) y un planeta que gira despacio.
///   - Casco: una plataforma de dos casillas alrededor del hangar con borde de luz cian,
///     una base oscura debajo y equipo (computadoras, tubos y cápsulas) encima.
/// Todo se crea por código al iniciar; no cambia el tablero ni las coordenadas del servidor.
/// Lo agrega VisualizadorEstado en su Start.
/// </summary>
public class AmbienteEstacion : MonoBehaviour
{
    const int ANCHO_CASCO = 2;                       // casillas de plataforma alrededor del hangar
    static readonly Color Cian = new Color(0.22f, 0.83f, 0.93f);

    private ConstructorEstacion estacion;
    private Transform raiz, planeta;

    public void Construir(ConstructorEstacion constructor, GameObject[] decoracion)
    {
        estacion = constructor;
        raiz = new GameObject("Ambiente").transform;
        raiz.SetParent(estacion.transform, false);

        // Centro de la estación (entre la fila 0 y la 7, columna 0 y 9).
        Vector3 centro = estacion.Celda(ConstructorEstacion.FILAS + 1, ConstructorEstacion.COLUMNAS + 1) * 0.5f
                       + estacion.Celda(0, 0) * 0.5f;

        Espacio();
        Nebulosa(centro);
        Estrellas(centro);
        Planeta(centro);
        Casco(centro);
        PanelesSolares();
        Equipo(decoracion);
    }

    // ------------------------------------------------------------ espacio
    void Espacio()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.015f, 0.035f);
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 200f);
        }
        // Sin el cielo de Unity la luz ambiental se apaga; se pone una luz ambiental azulada
        // para que la estación se siga viendo igual de clara.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f);
        RenderSettings.ambientEquatorColor = new Color(0.38f, 0.42f, 0.50f);
        RenderSettings.ambientGroundColor = new Color(0.18f, 0.20f, 0.24f);
    }

    // Unas 1500 estrellas en una esfera grande alrededor de la estación. No se mueven ni parpadean.
    void Estrellas(Vector3 centro)
    {
        GameObject obj = new GameObject("Estrellas");
        obj.transform.SetParent(raiz, false);
        obj.transform.position = centro;
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.maxParticles = 2000;
        main.startSpeed = 0f;
        main.startLifetime = 100000f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emision = ps.emission;
        emision.enabled = false;
        var forma = ps.shape;
        forma.enabled = false;

        Random.State antes = Random.state;
        Random.InitState(7);                          // siempre el mismo cielo
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        for (int i = 0; i < 1500; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (dir.y < -0.35f) dir.y = -dir.y;      // casi todas arriba o a los lados, que es lo que ve la cámara
            p.position = centro + dir * Random.Range(70f, 95f);
            p.startSize = Random.Range(0.12f, 0.45f);
            float tono = Random.value;
            p.startColor = tono < 0.15f ? new Color(1f, 0.85f, 0.7f) : tono < 0.3f ? new Color(0.7f, 0.85f, 1f) : Color.white;
            ps.Emit(p, 1);
        }
        Random.state = antes;

        ParticleSystemRenderer r = obj.GetComponent<ParticleSystemRenderer>();
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = Circulo();
        r.material = m;
    }

    // Planeta grande abajo a un lado, con bandas de color (textura hecha por código) y un brillo de atmósfera.
    void Planeta(Vector3 centro)
    {
        GameObject esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(esfera.GetComponent<Collider>());
        esfera.name = "Planeta";
        esfera.transform.SetParent(raiz, false);
        esfera.transform.position = centro + new Vector3(-16f, -24f, 30f);   // abajo, al fondo: se ve detrás de la estación
        esfera.transform.localScale = Vector3.one * 26f;
        esfera.transform.rotation = Quaternion.Euler(18f, 0f, 12f);
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", TexturaPlaneta());
        m.SetFloat("_Smoothness", 0.15f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.05f, 0.03f, 0.08f));
        esfera.GetComponent<Renderer>().material = m;
        planeta = esfera.transform;

        // Atmósfera: una esfera un poco más grande, transparente y azulada.
        GameObject atm = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(atm.GetComponent<Collider>());
        atm.name = "Atmosfera";
        atm.transform.SetParent(raiz, false);
        atm.transform.position = esfera.transform.position;
        atm.transform.localScale = Vector3.one * 27.2f;
        Material ma = new Material(Shader.Find("Sprites/Default"));
        ma.color = new Color(0.35f, 0.6f, 1f, 0.12f);
        atm.GetComponent<Renderer>().material = ma;
    }

    void Update()
    {
        if (planeta != null) planeta.Rotate(Vector3.up, 1.5f * Time.unscaledDeltaTime, Space.Self);   // muy despacio
    }

    // ------------------------------------------------------------ casco de la estación
    void Casco(Vector3 centro)
    {
        float t = estacion.tamCelda;
        int f0 = -ANCHO_CASCO, f1 = ConstructorEstacion.FILAS + 1 + ANCHO_CASCO;
        int c0 = -ANCHO_CASCO, c1 = ConstructorEstacion.COLUMNAS + 1 + ANCHO_CASCO;

        // Plataforma: casillas de piso del hangar alrededor (menos las esquinas de las enfermerías,
        // que ya tienen su plataforma).
        for (int f = f0; f <= f1; f++)
            for (int c = c0; c <= c1; c++)
            {
                bool tablero = f >= 0 && f <= ConstructorEstacion.FILAS + 1 && c >= 0 && c <= ConstructorEstacion.COLUMNAS + 1;
                bool enfermeria = (f == -1 || f == ConstructorEstacion.FILAS + 2) && (c == -1 || c == ConstructorEstacion.COLUMNAS + 2);
                if (tablero || enfermeria) continue;
                if (estacion.prefabPisoHangar != null)
                {
                    GameObject piso = Instantiate(estacion.prefabPisoHangar, estacion.Celda(f, c), Quaternion.identity, raiz);
                    piso.name = "Casco";
                    foreach (Renderer r in piso.GetComponentsInChildren<Renderer>())
                        r.material.color *= 0.7f;              // un poco más oscuro que el hangar
                }
            }

        // Base oscura debajo, para que se vea como un bloque y no como un piso flotando.
        Vector3 esquinaA = estacion.Celda(f0, c0), esquinaB = estacion.Celda(f1, c1);
        Vector3 medio = (esquinaA + esquinaB) * 0.5f;
        Vector3 tam = new Vector3(Mathf.Abs(esquinaB.x - esquinaA.x) + t, 1.2f * t, Mathf.Abs(esquinaB.z - esquinaA.z) + t);
        Cubo("BaseCasco", medio + Vector3.down * (0.6f * t + 0.05f), tam,
                                    new Color(0.08f, 0.10f, 0.13f), 0f);

        // Borde de luz cian alrededor de la plataforma.
        float y = 0.03f;
        float ancho = tam.x, largo = tam.z, g = 0.08f * t;
        Cubo("BordeLuz", medio + new Vector3(0f, y, largo / 2f), new Vector3(ancho, 0.04f, g), Cian, 2f);
        Cubo("BordeLuz", medio + new Vector3(0f, y, -largo / 2f), new Vector3(ancho, 0.04f, g), Cian, 2f);
        Cubo("BordeLuz", medio + new Vector3(ancho / 2f, y, 0f), new Vector3(g, 0.04f, largo), Cian, 2f);
        Cubo("BordeLuz", medio + new Vector3(-ancho / 2f, y, 0f), new Vector3(g, 0.04f, largo), Cian, 2f);
        // Y una franja en el costado de la base.
        Cubo("FranjaBase", medio + new Vector3(0f, -0.45f * t, largo / 2f + 0.01f), new Vector3(ancho, 0.06f, 0.02f), Cian, 1.2f);
        Cubo("FranjaBase", medio + new Vector3(0f, -0.45f * t, -largo / 2f - 0.01f), new Vector3(ancho, 0.06f, 0.02f), Cian, 1.2f);
        Cubo("FranjaBase", medio + new Vector3(ancho / 2f + 0.01f, -0.45f * t, 0f), new Vector3(0.02f, 0.06f, largo), Cian, 1.2f);
        Cubo("FranjaBase", medio + new Vector3(-ancho / 2f - 0.01f, -0.45f * t, 0f), new Vector3(0.02f, 0.06f, largo), Cian, 1.2f);

        // Antenas en dos esquinas del casco (cilindro + luz roja fija, sin parpadear).
        Antena(estacion.Celda(f0, c1 - 1));
        Antena(estacion.Celda(f1, c0 + 1));
    }

    void Antena(Vector3 pie)
    {
        float t = estacion.tamCelda;
        GameObject mastil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(mastil.GetComponent<Collider>());
        mastil.name = "Antena";
        mastil.transform.SetParent(raiz, false);
        mastil.transform.position = pie + Vector3.up * 0.9f * t;
        mastil.transform.localScale = new Vector3(0.06f, 0.9f, 0.06f) * t;
        Pintar(mastil, new Color(0.35f, 0.4f, 0.45f), 0f);
        GameObject punta = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(punta.GetComponent<Collider>());
        punta.transform.SetParent(raiz, false);
        punta.transform.position = pie + Vector3.up * 1.85f * t;
        punta.transform.localScale = Vector3.one * 0.12f * t;
        Pintar(punta, new Color(1f, 0.25f, 0.2f), 2f);
        GameObject plato = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(plato.GetComponent<Collider>());
        plato.transform.SetParent(raiz, false);
        plato.transform.position = pie + Vector3.up * 1.3f * t;
        plato.transform.rotation = Quaternion.Euler(35f, 30f, 0f);
        plato.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f) * t;
        Pintar(plato, new Color(0.6f, 0.65f, 0.7f), 0f);
    }

    // Equipo acomodado en orden (no al azar): una fila de computadoras al fondo (puesto de control),
    // tubos de experimento a los lados y cápsulas en la entrada de abajo. Todos miran a la estación.
    void Equipo(GameObject[] decoracion)
    {
        if (decoracion == null || decoracion.Length == 0) return;
        int ultF = ConstructorEstacion.FILAS + 1, ultC = ConstructorEstacion.COLUMNAS + 1;
        const int COMPU = 0, TUBO = 1, CAPSULA = 2;
        int[,] lugares = {
            { COMPU, -2, 2 }, { COMPU, -2, 3 }, { COMPU, -2, 4 }, { COMPU, -2, 5 }, { COMPU, -2, 6 }, { COMPU, -2, 7 },
            { TUBO, 1, -2 }, { TUBO, 3, -2 }, { TUBO, 5, -2 },
            { TUBO, 1, ultC + 2 }, { TUBO, 3, ultC + 2 }, { TUBO, 5, ultC + 2 },
            { CAPSULA, ultF + 2, 3 }, { CAPSULA, ultF + 2, 6 }
        };
        for (int i = 0; i < lugares.GetLength(0); i++)
        {
            GameObject prefab = decoracion[Mathf.Min(lugares[i, 0], decoracion.Length - 1)];
            if (prefab == null) continue;
            int f = lugares[i, 1], c = lugares[i, 2];
            Vector3 pos = estacion.Celda(f, c);
            GameObject obj = Instantiate(prefab, pos, Quaternion.identity, raiz);
            obj.name = "Equipo_" + prefab.name;
            AjustarAlPiso(obj, 0.75f * estacion.tamCelda);
            Vector3 haciaDentro = f < 0 ? Vector3.back : f > ultF ? Vector3.forward : c < 0 ? Vector3.right : Vector3.left;
            obj.transform.rotation = Quaternion.LookRotation(haciaDentro);
        }
    }

    // Nebulosa: un plano enorme muy abajo con nubes de colores y estrellas, para que el fondo no sea negro liso.
    void Nebulosa(Vector3 centro)
    {
        GameObject plano = GameObject.CreatePrimitive(PrimitiveType.Plane);   // 10 x 10 unidades
        Destroy(plano.GetComponent<Collider>());
        plano.name = "Nebulosa";
        plano.transform.SetParent(raiz, false);
        plano.transform.position = centro + Vector3.down * 45f;
        plano.transform.localScale = new Vector3(40f, 1f, 40f);
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", TexturaNebulosa());
        m.SetColor("_BaseColor", Color.white);
        plano.GetComponent<Renderer>().material = m;
    }

    // Alas de paneles solares a la izquierda y a la derecha, unidas al casco con una viga.
    void PanelesSolares()
    {
        float t = estacion.tamCelda;
        int ultF = ConstructorEstacion.FILAS + 1, ultC = ConstructorEstacion.COLUMNAS + 1;
        Vector3 izq = estacion.Celda(ultF / 2, -ANCHO_CASCO) + Vector3.left * 0.5f * t + Vector3.back * 0.5f * t;
        Vector3 der = estacion.Celda(ultF / 2, ultC + ANCHO_CASCO) + Vector3.right * 0.5f * t + Vector3.back * 0.5f * t;
        Material panel = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        panel.SetTexture("_BaseMap", TexturaPanel());
        panel.SetFloat("_Smoothness", 0.8f);
        panel.SetFloat("_Metallic", 0.3f);

        foreach (float lado in new[] { -1f, 1f })
        {
            Vector3 inicio = lado < 0 ? izq : der;
            // Viga
            Cubo("Viga", inicio + Vector3.right * lado * 3f * t + Vector3.down * 0.2f, new Vector3(6f * t, 0.15f * t, 0.15f * t),
                 new Color(0.4f, 0.44f, 0.5f), 0f);
            // Dos filas de paneles a cada lado de la viga
            for (int k = 0; k < 3; k++)
                foreach (float fila in new[] { -1f, 1f })
                {
                    Vector3 pos = inicio + Vector3.right * lado * (1.4f + k * 1.6f) * t + Vector3.forward * fila * 0.85f * t + Vector3.down * 0.2f;
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(p.GetComponent<Collider>());
                    p.name = "PanelSolar";
                    p.transform.SetParent(raiz, false);
                    p.transform.position = pos;
                    p.transform.localScale = new Vector3(1.45f * t, 0.04f, 1.4f * t);
                    p.transform.rotation = Quaternion.Euler(fila * 8f, 0f, 0f);
                    p.GetComponent<Renderer>().material = panel;
                }
            // Luz en la punta de la viga (fija)
            GameObject punta = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(punta.GetComponent<Collider>());
            punta.transform.SetParent(raiz, false);
            punta.transform.position = inicio + Vector3.right * lado * 6f * t + Vector3.down * 0.2f;
            punta.transform.localScale = Vector3.one * 0.18f * t;
            Pintar(punta, lado < 0 ? new Color(1f, 0.3f, 0.25f) : new Color(0.3f, 1f, 0.45f), 2f);
        }
    }

    // ------------------------------------------------------------ utilidades
    // Escala el modelo a "medida" (su lado mayor) y lo baja para que toque el piso.
    static void AjustarAlPiso(GameObject go, float medida)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        float mayor = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (mayor > 0.0001f) go.transform.localScale *= medida / mayor;
        b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        go.transform.position += Vector3.up * (go.transform.position.y - b.min.y);
    }

    GameObject Cubo(string nombre, Vector3 pos, Vector3 escala, Color color, float brillo)
    {
        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(c.GetComponent<Collider>());
        c.name = nombre;
        c.transform.SetParent(raiz, false);
        c.transform.position = pos;
        c.transform.localScale = escala;
        Pintar(c, color, brillo);
        return c;
    }

    // brillo 0 = material normal con luz; mayor que 0 = sin luz y brillante (tiras de luz).
    static void Pintar(GameObject go, Color color, float brillo)
    {
        Renderer r = go.GetComponent<Renderer>();
        Shader s = Shader.Find(brillo > 0f ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (r == null || s == null) return;
        Material m = new Material(s);
        m.SetColor("_BaseColor", brillo > 0f ? color * brillo : color);
        if (brillo <= 0f) m.SetFloat("_Smoothness", 0.35f);
        r.material = m;
    }

    static Texture2D Circulo()
    {
        const int n = 16;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        return tex;
    }

    // Nubes de colores (ruido Perlin en varias escalas) morado, azul y rosa, con estrellas encima.
    static Texture2D TexturaNebulosa()
    {
        const int n = 512;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        Color fondo = new Color(0.01f, 0.012f, 0.03f);
        Color morado = new Color(0.35f, 0.12f, 0.55f), azul = new Color(0.08f, 0.35f, 0.65f), rosa = new Color(0.75f, 0.2f, 0.45f);
        System.Random r = new System.Random(5);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float a = Mathf.PerlinNoise(u * 3f, v * 3f) * 0.6f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.3f + Mathf.PerlinNoise(u * 25f, v * 25f) * 0.1f;
                float b = Mathf.PerlinNoise(u * 4f + 30f, v * 4f + 30f);
                float densidad = Mathf.Clamp01((a - 0.42f) * 2.2f);
                Color nube = Color.Lerp(Color.Lerp(azul, morado, b), rosa, Mathf.Clamp01((b - 0.6f) * 2.5f));
                Color col = Color.Lerp(fondo, nube, densidad * 0.85f);
                if (r.NextDouble() < 0.004) col = Color.Lerp(col, Color.white, 0.6f + (float)r.NextDouble() * 0.4f);
                tex.SetPixel(x, y, col);
            }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // Celdas azules oscuras con líneas claras, como un panel solar.
    static Texture2D TexturaPanel()
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool linea = x % 16 == 0 || y % 16 == 0 || x == n - 1 || y == n - 1;
                tex.SetPixel(x, y, linea ? new Color(0.55f, 0.65f, 0.75f) : new Color(0.06f, 0.12f, 0.32f));
            }
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return tex;
    }

    // Bandas horizontales de color con ruido (Perlin), como un planeta gaseoso morado y naranja.
    static Texture2D TexturaPlaneta()
    {
        const int w = 256, h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
        Color a = new Color(0.30f, 0.16f, 0.42f), b = new Color(0.85f, 0.45f, 0.30f), c = new Color(0.12f, 0.10f, 0.25f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = (float)y / h;
                float ruido = Mathf.PerlinNoise(x * 0.03f, y * 0.15f) * 0.5f + Mathf.PerlinNoise(x * 0.1f, y * 0.4f) * 0.2f;
                float banda = Mathf.Sin((v * 9f + ruido * 2.5f) * Mathf.PI) * 0.5f + 0.5f;
                Color col = Color.Lerp(a, b, banda * 0.8f);
                col = Color.Lerp(col, c, Mathf.PerlinNoise(x * 0.02f + 40f, y * 0.05f) * 0.5f);
                tex.SetPixel(x, y, col);
            }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }
}
