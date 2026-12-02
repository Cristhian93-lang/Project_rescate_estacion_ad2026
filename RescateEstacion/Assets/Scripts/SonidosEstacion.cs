using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sonidos de la estación generados por código (síntesis): no hay archivos de audio.
/// Cada sonido es un arreglo de muestras (44100 por segundo) que se llena con ondas
/// (seno, ruido) y una envolvente de volumen, y se convierte en AudioClip con
/// AudioClip.Create de Unity. Así se controla el tono y la duración de cada efecto.
///   - Música: pieza espacial de 20 s en bucle, compuesta por código (MusicaEspacial):
///     acordes en menor (La m, Fa, Do, Sol / Re m, Fa, La m, Mi) con pad, bajo,
///     arpegio con eco, metales y percusión. Se calcula en otro hilo para no trabar el juego.
///   - Efectos: eclosión, espora, criatura, compuerta, rescate, derribado, piloto perdido,
///     revelar y botón.
/// Tecla M: silenciar o activar el sonido.
/// </summary>
public class SonidosEstacion : MonoBehaviour
{
    const int FRECUENCIA = 44100;
    public static SonidosEstacion Instancia { get; private set; }

    [Range(0f, 1f)] public float volumenEfectos = 0.5f;
    [Range(0f, 1f)] public float volumenAmbiente = 0.4f;

    private AudioSource fuenteEfectos, fuenteAmbiente;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> ultimaVez = new Dictionary<string, float>();
    private System.Random azar = new System.Random(3);

    void Awake()
    {
        Instancia = this;
        fuenteEfectos = gameObject.AddComponent<AudioSource>();
        fuenteEfectos.playOnAwake = false;
        fuenteAmbiente = gameObject.AddComponent<AudioSource>();
        fuenteAmbiente.loop = true;
        fuenteAmbiente.volume = volumenAmbiente;

        clips["eclosion"] = Crear("eclosion", 1.2f, Eclosion);
        clips["espora"] = Crear("espora", 0.25f, t => Tono(t, 0.25f, 520f, 380f, 0.5f));
        clips["criatura"] = Crear("criatura", 0.5f, Criatura);
        clips["compuerta"] = Crear("compuerta", 0.45f, Compuerta);
        clips["rescate"] = Crear("rescate", 0.7f, Rescate);
        clips["derribado"] = Crear("derribado", 0.8f, t => Tono(t, 0.8f, 440f, 110f, 0.7f));
        clips["perdido"] = Crear("perdido", 1.0f, Perdido);
        clips["revelar"] = Crear("revelar", 0.3f, t => Tono(t, 0.3f, 660f, 990f, 0.4f));
        clips["boton"] = Crear("boton", 0.08f, t => Tono(t, 0.08f, 1200f, 1200f, 0.3f));

        // La música tarda ~1 s en calcularse: se hace en otro hilo y suena cuando está lista.
        tareaMusica = System.Threading.Tasks.Task.Run(() => MusicaEspacial.Componer(FRECUENCIA));
    }

    private System.Threading.Tasks.Task<float[]> tareaMusica;

    void Update()
    {
        if (tareaMusica != null && tareaMusica.IsCompleted)
        {
            if (tareaMusica.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                float[] m = tareaMusica.Result;
                AudioClip clip = AudioClip.Create("musica", m.Length, 1, FRECUENCIA, false);
                clip.SetData(m, 0);
                fuenteAmbiente.clip = clip;
                fuenteAmbiente.volume = volumenAmbiente;
                fuenteAmbiente.Play();
            }
            else Debug.LogWarning("[Sonidos] No se pudo componer la música: " + tareaMusica.Exception);
            tareaMusica = null;
        }
        if (Input.GetKeyDown(KeyCode.M)) AudioListener.volume = AudioListener.volume > 0f ? 0f : 1f;
    }

    /// <summary>Reproduce un efecto. Si el mismo suena muy seguido (x4) se salta, para no saturar.</summary>
    public static void Reproducir(string nombre, float volumen = 1f)
    {
        SonidosEstacion s = Instancia;
        if (s == null || string.IsNullOrEmpty(nombre) || !s.clips.ContainsKey(nombre)) return;
        float ahora = Time.unscaledTime;
        if (s.ultimaVez.TryGetValue(nombre, out float antes) && ahora - antes < 0.12f) return;
        s.ultimaVez[nombre] = ahora;
        s.fuenteEfectos.PlayOneShot(s.clips[nombre], s.volumenEfectos * volumen);
    }

    // ------------------------------------------------------------ síntesis
    delegate float Onda(float t);

    AudioClip Crear(string nombre, float segundos, Onda onda)
    {
        int n = Mathf.CeilToInt(segundos * FRECUENCIA);
        float[] muestras = new float[n];
        for (int i = 0; i < n; i++) muestras[i] = Mathf.Clamp(onda((float)i / FRECUENCIA), -1f, 1f);
        AudioClip clip = AudioClip.Create(nombre, n, 1, FRECUENCIA, false);
        clip.SetData(muestras, 0);
        return clip;
    }

    float Ruido() => (float)(azar.NextDouble() * 2.0 - 1.0);
    static float Seno(float frecuencia, float t) => Mathf.Sin(2f * Mathf.PI * frecuencia * t);

    // Envolvente: sube rápido (ataque) y baja hasta 0 al final.
    static float Envolvente(float t, float duracion, float ataque = 0.01f)
    {
        if (t < ataque) return t / ataque;
        return Mathf.Clamp01(1f - (t - ataque) / (duracion - ataque));
    }

    // Tono que cambia de frecuencia (glissando) de f0 a f1. Se acumula la fase para que no truene.
    float faseTono; float tAnterior = -1f;
    float Tono(float t, float duracion, float f0, float f1, float volumen)
    {
        if (t < tAnterior) faseTono = 0f;
        tAnterior = t;
        float f = Mathf.Lerp(f0, f1, t / duracion);
        faseTono += 2f * Mathf.PI * f / FRECUENCIA;
        float onda = Mathf.Sin(faseTono) * 0.8f + Mathf.Sin(faseTono * 2f) * 0.2f;
        return onda * Envolvente(t, duracion) * volumen;
    }

    // Eclosión: golpe de ruido grave que se apaga y un tono que baja.
    float graveEclosion;
    float Eclosion(float t)
    {
        graveEclosion = graveEclosion * 0.97f + Ruido() * 0.03f;
        float golpe = graveEclosion * 6f * Mathf.Exp(-t * 3.5f);
        float tono = Seno(Mathf.Lerp(90f, 35f, t / 1.2f), t) * 0.5f * Mathf.Exp(-t * 2.5f);
        return golpe + tono;
    }

    // Criatura: gruñido (tono grave con vibrato y algo de ruido).
    float Criatura(float t)
    {
        float vibrato = 8f * Seno(18f, t);
        return (Seno(95f + vibrato, t) * 0.6f + Ruido() * 0.15f) * Envolvente(t, 0.5f, 0.05f) * 0.7f;
    }

    // Compuerta: soplido de aire (ruido que sube y baja) y un clic.
    float aire;
    float Compuerta(float t)
    {
        aire = aire * 0.9f + Ruido() * 0.1f;
        float soplido = aire * 1.6f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f));
        float clic = t < 0.015f ? Seno(1800f, t) * 0.5f : 0f;
        return soplido + clic;
    }

    // Rescate: tres notas que suben (do, mi, sol).
    float Rescate(float t)
    {
        float[] notas = { 523.25f, 659.25f, 783.99f };
        int i = Mathf.Min(2, (int)(t / 0.18f));
        float local = t - i * 0.18f;
        float dur = i == 2 ? 0.34f : 0.18f;
        return (Seno(notas[i], t) * 0.7f + Seno(notas[i] * 2f, t) * 0.15f) * Envolvente(local, dur, 0.005f) * 0.6f;
    }

    // Piloto perdido: dos notas graves que bajan.
    float Perdido(float t)
    {
        float f = t < 0.45f ? 220f : 165f;
        float local = t < 0.45f ? t : t - 0.45f;
        float dur = t < 0.45f ? 0.45f : 0.55f;
        return (Seno(f, t) * 0.6f + Seno(f * 1.5f, t) * 0.2f) * Envolvente(local, dur, 0.02f) * 0.6f;
    }
}
