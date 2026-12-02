using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Estilo visual del HUD: tipografía Chakra Petch (sci-fi, de Google Fonts, licencia OFL),
/// barra superior oscura con una línea cian, indicadores con etiqueta chica y valor grande,
/// y botones oscuros con borde cian. Se aplica desde código al iniciar, así no se toca
/// el prefab del HUD. Las fuentes están en Assets/Resources/Fuentes.
/// </summary>
public class EstiloHUD : MonoBehaviour
{
    public static readonly Color Cian = new Color(0.22f, 0.83f, 0.93f);
    public static readonly Color FondoOscuro = new Color(0.02f, 0.06f, 0.09f, 0.88f);
    public static readonly Color TextoSuave = new Color(0.56f, 0.64f, 0.70f);

    private static TMP_FontAsset fuenteTitulos, fuenteTexto;

    /// <summary>Fuente para indicadores, botones y títulos (Chakra Petch SemiBold).</summary>
    public static TMP_FontAsset FuenteTitulos => fuenteTitulos != null ? fuenteTitulos : (fuenteTitulos = Cargar("ChakraPetch-SemiBold"));
    /// <summary>Fuente para párrafos: bitácora e historia (Chakra Petch Regular).</summary>
    public static TMP_FontAsset FuenteTexto => fuenteTexto != null ? fuenteTexto : (fuenteTexto = Cargar("ChakraPetch-Regular"));

    // Crea la fuente de TextMeshPro a partir del .ttf (dinámica: incluye acentos y ñ).
    static TMP_FontAsset Cargar(string nombre)
    {
        Font ttf = Resources.Load<Font>("Fuentes/" + nombre);
        if (ttf == null)
        {
            Debug.LogWarning($"[EstiloHUD] No encontré Resources/Fuentes/{nombre}.ttf; se queda la fuente por defecto.");
            return null;
        }
        return TMP_FontAsset.CreateFontAsset(ttf);
    }

    /// <summary>Pone la fuente a un texto (lo usan también los paneles que crea HUDController).</summary>
    public static void Fuente(TMP_Text texto, bool parrafo = false)
    {
        TMP_FontAsset fuente = parrafo ? FuenteTexto : FuenteTitulos;
        if (texto != null && fuente != null) texto.font = fuente;
    }

    void Start()
    {
        // Todos los textos del HUD: tipografía sci-fi.
        foreach (TMP_Text t in GetComponentsInChildren<TMP_Text>(true)) Fuente(t);

        EstiloBarraSuperior();
        foreach (Button b in GetComponentsInChildren<Button>(true))
        {
            EstiloBoton(b.gameObject, b.name == "IniciarButton");   // Iniciar es el botón principal
            b.onClick.AddListener(() => SonidosEstacion.Reproducir("boton"));
        }
        foreach (TMP_Dropdown d in GetComponentsInChildren<TMP_Dropdown>(true)) EstiloDropdown(d);
        EstiloBarraDanio();
        ControlesEnColumna();
    }

    // Los botones abajo al centro tapaban el hangar de abajo: se acomodan en una columna
    // a la derecha de la pantalla, donde no hay estación.
    void ControlesEnColumna()
    {
        Transform controles = BuscarHijo(transform, "Controles");
        if (controles == null) return;
        HorizontalLayoutGroup fila = controles.GetComponent<HorizontalLayoutGroup>();
        if (fila != null) fila.enabled = false;            // se acomodan a mano
        Image fondo = controles.GetComponent<Image>();
        if (fondo != null) fondo.color = new Color(0f, 0f, 0f, 0f);

        const float ancho = 240f, alto = 62f, espacio = 14f;
        int n = controles.childCount;
        RectTransform rt = (RectTransform)controles;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-28f, -30f);
        rt.sizeDelta = new Vector2(ancho, n * alto + (n - 1) * espacio);

        for (int i = 0; i < n; i++)
        {
            RectTransform b = (RectTransform)controles.GetChild(i);
            b.anchorMin = new Vector2(0f, 1f);
            b.anchorMax = new Vector2(1f, 1f);
            b.pivot = new Vector2(0.5f, 1f);
            b.sizeDelta = new Vector2(0f, alto);
            b.anchoredPosition = new Vector2(0f, -i * (alto + espacio));
        }
    }

    // Barra de arriba: fondo oscuro translúcido con una línea cian abajo.
    void EstiloBarraSuperior()
    {
        Transform barra = BuscarHijo(transform, "TopBar");
        if (barra == null) return;
        Image fondo = barra.GetComponent<Image>();
        if (fondo != null) fondo.color = FondoOscuro;

        GameObject linea = new GameObject("LineaCian", typeof(RectTransform), typeof(Image));
        linea.transform.SetParent(barra, false);
        RectTransform rt = linea.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(0f, 3f);
        Image img = linea.GetComponent<Image>();
        img.color = Cian;
        img.raycastTarget = false;

        foreach (TMP_Text t in barra.GetComponentsInChildren<TMP_Text>(true))
            t.characterSpacing = 2f;
    }

    // Botón con esquinas cortadas en diagonal (biselado), como los paneles de una nave.
    // El principal (Iniciar) va relleno de cian con texto oscuro; los demás, oscuros con borde cian.
    void EstiloBoton(GameObject boton, bool principal)
    {
        Image fondo = boton.GetComponent<Image>();
        if (fondo != null)
        {
            fondo.sprite = principal ? SpritePrincipal : SpriteSecundario;
            fondo.type = Image.Type.Sliced;         // las esquinas no se deforman al estirar
            fondo.color = Color.white;
        }
        Selectable s = boton.GetComponent<Selectable>();
        if (s != null)
        {
            ColorBlock c = s.colors;                // el color lo da el sprite; esto solo lo aclara u oscurece
            c.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            c.highlightedColor = Color.white;
            c.pressedColor = new Color(0.6f, 0.95f, 1f, 1f);
            c.selectedColor = c.normalColor;
            c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.45f);
            c.colorMultiplier = 1.15f;
            s.colors = c;
        }
        Outline borde = boton.GetComponent<Outline>();
        if (borde != null) Destroy(borde);

        foreach (TMP_Text t in boton.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.transform.IsChildOf(boton.transform) && t.GetComponentInParent<ScrollRect>() != null) continue; // lista del dropdown
            t.color = principal ? new Color(0.02f, 0.08f, 0.11f) : Cian;
            t.fontStyle = FontStyles.UpperCase;
            t.characterSpacing = 4f;
            t.textWrappingMode = TextWrappingModes.NoWrap;   // que nunca se parta en dos renglones
            t.enableAutoSizing = true;
            t.fontSizeMin = 16f;
            t.fontSizeMax = 30f;
        }
    }

    void EstiloDropdown(TMP_Dropdown d)
    {
        EstiloBoton(d.gameObject, false);
        if (d.template == null) return;

        // La lista que se despliega: oscura, con renglones altos para que las opciones no se encimen.
        const float altoRenglon = 54f;
        Image fondoLista = d.template.GetComponent<Image>();
        if (fondoLista != null) { fondoLista.sprite = SpriteSecundario; fondoLista.type = Image.Type.Sliced; fondoLista.color = Color.white; }
        d.template.sizeDelta = new Vector2(d.template.sizeDelta.x, altoRenglon * d.options.Count + 16f);

        foreach (Toggle item in d.template.GetComponentsInChildren<Toggle>(true))
        {
            RectTransform rt = (RectTransform)item.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, altoRenglon);
            ColorBlock c = item.colors;
            c.normalColor = new Color(0.04f, 0.10f, 0.14f, 1f);
            c.highlightedColor = new Color(0.10f, 0.35f, 0.42f, 1f);
            c.pressedColor = c.highlightedColor;
            c.selectedColor = c.normalColor;
            item.colors = c;
        }
        RectTransform contenido = d.template.GetComponentInChildren<ScrollRect>(true) != null
            ? d.template.GetComponentInChildren<ScrollRect>(true).content : null;
        if (contenido != null) contenido.sizeDelta = new Vector2(contenido.sizeDelta.x, altoRenglon);

        foreach (TMP_Text t in d.template.GetComponentsInChildren<TMP_Text>(true))
        {
            Fuente(t);
            t.color = Color.white;
            t.fontStyle = FontStyles.UpperCase;
            t.characterSpacing = 3f;
            t.fontSize = 24f;
            t.enableAutoSizing = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    // ---------- Sprites biselados generados por código (no hay que importar imágenes) ----------
    private static Sprite spritePrincipal, spriteSecundario;
    static Sprite SpritePrincipal => spritePrincipal != null ? spritePrincipal
        : (spritePrincipal = Biselado(new Color(0.22f, 0.83f, 0.93f, 0.95f), new Color(0.75f, 0.97f, 1f, 1f)));
    static Sprite SpriteSecundario => spriteSecundario != null ? spriteSecundario
        : (spriteSecundario = Biselado(new Color(0.03f, 0.09f, 0.12f, 0.92f), new Color(0.22f, 0.83f, 0.93f, 0.95f)));

    // Rectángulo de 64x64 con la esquina superior izquierda y la inferior derecha cortadas en diagonal,
    // relleno de un color y con un borde de 2 px de otro. Se usa como sprite de 9 partes (Sliced).
    static Sprite Biselado(Color relleno, Color borde)
    {
        const int n = 64, corte = 16, grosor = 2;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int arribaIzq = x + (n - 1 - y);     // distancia "diagonal" a la esquina de arriba a la izquierda
                int abajoDer = (n - 1 - x) + y;      // y a la de abajo a la derecha
                Color c;
                if (arribaIzq < corte || abajoDer < corte) c = Color.clear;
                else if (Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y)) < grosor
                         || arribaIzq < corte + grosor + 1 || abajoDer < corte + grosor + 1) c = borde;
                else c = relleno;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
    }

    // Barra de daño: fondo oscuro y relleno que el HUD pinta según el daño.
    void EstiloBarraDanio()
    {
        Transform barra = BuscarHijo(transform, "DanioBar");
        if (barra == null) return;
        foreach (Image img in barra.GetComponentsInChildren<Image>(true))
        {
            if (img.name == "Background") { img.sprite = null; img.color = new Color(0.10f, 0.16f, 0.20f, 1f); }
            else if (img.name == "Fill") { img.sprite = null; img.color = Cian; }
            else if (img.name == "Handle") img.enabled = false;
        }
    }

    /// <summary>Pinta el relleno de la barra de daño (cian, ámbar o rojo).</summary>
    public static void ColorBarra(Slider barra, Color color)
    {
        if (barra == null || barra.fillRect == null) return;
        Image fill = barra.fillRect.GetComponent<Image>();
        if (fill != null) fill.color = color;
    }

    static Transform BuscarHijo(Transform padre, string nombre)
    {
        foreach (Transform t in padre.GetComponentsInChildren<Transform>(true))
            if (t.name == nombre) return t;
        return null;
    }
}
