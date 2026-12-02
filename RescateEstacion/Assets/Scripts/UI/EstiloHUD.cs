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
        foreach (Button b in GetComponentsInChildren<Button>(true)) EstiloBoton(b.gameObject);
        foreach (TMP_Dropdown d in GetComponentsInChildren<TMP_Dropdown>(true)) EstiloDropdown(d);
        EstiloBarraDanio();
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

    // Botón oscuro con borde cian y texto en mayúsculas con letras separadas.
    void EstiloBoton(GameObject boton)
    {
        Image fondo = boton.GetComponent<Image>();
        if (fondo != null)
        {
            fondo.sprite = null;                    // sin el sprite redondeado gris por defecto
            fondo.color = Color.white;              // el color lo ponen los ColorBlock
        }
        Selectable s = boton.GetComponent<Selectable>();
        if (s != null)
        {
            ColorBlock c = s.colors;
            c.normalColor = new Color(0.04f, 0.10f, 0.14f, 0.92f);
            c.highlightedColor = new Color(0.07f, 0.20f, 0.26f, 0.95f);
            c.pressedColor = new Color(0.12f, 0.45f, 0.52f, 1f);
            c.selectedColor = c.normalColor;
            c.disabledColor = new Color(0.03f, 0.06f, 0.08f, 0.55f);
            c.colorMultiplier = 1f;
            s.colors = c;
        }
        Outline borde = boton.GetComponent<Outline>();
        if (borde == null) borde = boton.AddComponent<Outline>();
        borde.effectColor = new Color(Cian.r, Cian.g, Cian.b, 0.8f);
        borde.effectDistance = new Vector2(1.5f, -1.5f);

        foreach (TMP_Text t in boton.GetComponentsInChildren<TMP_Text>(true))
        {
            t.color = Cian;
            t.fontStyle = FontStyles.UpperCase;
            t.characterSpacing = 6f;
        }
    }

    void EstiloDropdown(TMP_Dropdown d)
    {
        EstiloBoton(d.gameObject);
        // La lista que se despliega también va oscura.
        if (d.template != null)
        {
            Image fondoLista = d.template.GetComponent<Image>();
            if (fondoLista != null) { fondoLista.sprite = null; fondoLista.color = FondoOscuro; }
            foreach (TMP_Text t in d.template.GetComponentsInChildren<TMP_Text>(true))
            {
                Fuente(t);
                t.color = Color.white;
                t.fontStyle = FontStyles.UpperCase;
                t.characterSpacing = 4f;
            }
            foreach (Toggle item in d.template.GetComponentsInChildren<Toggle>(true))
            {
                ColorBlock c = item.colors;
                c.normalColor = new Color(0.04f, 0.10f, 0.14f, 1f);
                c.highlightedColor = new Color(0.10f, 0.35f, 0.42f, 1f);
                c.pressedColor = c.highlightedColor;
                c.selectedColor = c.normalColor;
                item.colors = c;
            }
        }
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
