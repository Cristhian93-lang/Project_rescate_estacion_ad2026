using System;

/// <summary>
/// Compone por código una pieza espacial de 8 compases (96 pulsos por minuto, unos 20 s) que se repite.
/// Progresión en menor, al estilo de las bandas sonoras de ciencia ficción:
///   La m - Fa - Do - Sol  |  Re m - Fa - La m - Mi
/// Capas (cada una es una suma de ondas seno con su envolvente de volumen):
///   - Pad: el acorde con armónicos y dos voces un poco desafinadas (suena "ancho").
///   - Bajo: la raíz del acorde con ritmo "dum, da-dum".
///   - Arpegio: notas del acorde en corcheas, cortas (pulsadas), con eco.
///   - Metales: en la segunda mitad, raíz y quinta con muchos armónicos y entrada lenta (épico).
///   - Percusión: golpe grave tipo timbal al inicio de cada compás y platillo suave.
/// No usa nada de Unity, así se puede calcular en otro hilo.
/// </summary>
public static class MusicaEspacial
{
    const double BPM = 96.0;
    const double PULSO = 60.0 / BPM;          // 0.625 s
    const double COMPAS = PULSO * 4;          // 2.5 s
    const int COMPASES = 8;

    // Raíz de cada compás (MIDI) y si es mayor.
    static readonly int[] Raiz = { 57, 53, 48, 55, 50, 53, 57, 52 };
    static readonly bool[] Mayor = { false, true, true, true, false, true, false, true };

    static double Hz(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);
    static double Seno(double f, double t) => Math.Sin(2.0 * Math.PI * f * t);

    static int[] Acorde(int c)
    {
        int r = Raiz[c];
        return new[] { r, r + (Mayor[c] ? 4 : 3), r + 7 };
    }

    public static float[] Componer(int frecuencia)
    {
        double duracion = COMPAS * COMPASES;
        int n = (int)(duracion * frecuencia);
        float[] salida = new float[n];
        Random azar = new Random(11);
        double[] ruido = new double[n];
        for (int i = 0; i < n; i++) ruido[i] = azar.NextDouble() * 2.0 - 1.0;

        double maximo = 0.0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / frecuencia;
            double v = Pad(t) * 0.22 + Bajo(t) * 0.30 + Arpegio(t, duracion) * 0.16
                     + Metales(t) * 0.12 + Percusion(t, ruido[i]) * 0.35;
            salida[i] = (float)v;
            maximo = Math.Max(maximo, Math.Abs(v));
        }
        // Normaliza a 0.8 para que no sature.
        float escala = (float)(0.8 / Math.Max(maximo, 1e-6));
        for (int i = 0; i < n; i++) salida[i] *= escala;
        return salida;
    }

    // Envolvente del pad: entra en 0.35 s y sale en los últimos 0.35 s del compás (se encadenan).
    static double Pad(double t)
    {
        int c = (int)(t / COMPAS) % COMPASES;
        double local = t - Math.Floor(t / COMPAS) * COMPAS;
        double env = Math.Min(1.0, local / 0.35) * Math.Min(1.0, (COMPAS - local) / 0.35);
        double v = 0.0;
        foreach (int nota in Acorde(c))
        {
            double f = Hz(nota + 12);
            for (int h = 1; h <= 4; h++)
            {
                double a = 1.0 / (h * h);
                v += a * (Seno(f * h * 0.9985, t) + Seno(f * h * 1.0015, t));
            }
        }
        double vibrato = 1.0 + 0.08 * Math.Sin(2.0 * Math.PI * 0.25 * t);  // respira despacio
        return v * env * vibrato / 6.0;
    }

    // Bajo: golpes en el pulso 1, en el "y" del 2 y en el 3 (dum . da-dum .).
    static readonly double[] GolpesBajo = { 0.0, 1.5, 2.0, 3.0 };
    static double Bajo(double t)
    {
        int c = (int)(t / COMPAS) % COMPASES;
        double local = t - Math.Floor(t / COMPAS) * COMPAS;
        double ultimo = -1.0;
        foreach (double g in GolpesBajo) if (local >= g * PULSO) ultimo = g * PULSO;
        if (ultimo < 0) return 0.0;
        double dt = local - ultimo;
        double f = Hz(Raiz[c] - 12);
        double env = Math.Min(1.0, dt / 0.01) * Math.Exp(-dt * 3.0);
        return (Seno(f, t) + 0.5 * Seno(2 * f, t) + 0.2 * Seno(3 * f, t)) * env;
    }

    // Arpegio en corcheas: raíz, tercera, quinta, octava, quinta, tercera... con eco a 3/4 de pulso.
    static readonly int[] Patron = { 0, 1, 2, 3, 2, 1, 2, 3 };
    static double Arpegio(double t, double duracion)
    {
        double eco = PULSO * 0.75;
        double atras = t - eco;
        if (atras < 0) atras += duracion;            // el eco da la vuelta al bucle
        return NotaArpegio(t) + 0.35 * NotaArpegio(atras);
    }

    static double NotaArpegio(double t)
    {
        double corchea = PULSO / 2.0;
        int k = (int)(t / corchea);
        double dt = t - k * corchea;
        int c = (int)(t / COMPAS) % COMPASES;
        int[] ac = Acorde(c);
        int indice = Patron[k % Patron.Length];
        int nota = (indice == 3 ? ac[0] + 12 : ac[indice]) + 24;
        double f = Hz(nota);
        double env = Math.Min(1.0, dt / 0.004) * Math.Exp(-dt * 9.0);
        return (Seno(f, t) + 0.3 * Seno(2 * f, t) + 0.1 * Seno(3 * f, t)) * env;
    }

    // Metales: solo en los compases 5 a 8, raíz y quinta, entrada lenta (crescendo) y muchos armónicos.
    static double Metales(double t)
    {
        int c = (int)(t / COMPAS) % COMPASES;
        if (c < 4) return 0.0;
        double local = t - Math.Floor(t / COMPAS) * COMPAS;
        double env = Math.Min(1.0, local / 0.8) * Math.Min(1.0, (COMPAS - local) / 0.2);
        double v = 0.0;
        int[] notas = { Raiz[c], Raiz[c] + 7 };
        foreach (int nota in notas)
        {
            double f = Hz(nota);
            for (int h = 1; h <= 7; h++) v += Seno(f * h, t) / h;
        }
        return v * env / 3.0;
    }

    // Timbal grave al inicio de cada compás (más fuerte en el 1 y el 5) y platillo suave en los contratiempos.
    static double Percusion(double t, double ruido)
    {
        int c = (int)(t / COMPAS) % COMPASES;
        double local = t - Math.Floor(t / COMPAS) * COMPAS;
        double fuerza = (c == 0 || c == 4) ? 1.0 : 0.6;
        double timbal = Seno(70.0 - 25.0 * Math.Min(1.0, local / 0.4), t) * Math.Exp(-local * 5.0) * fuerza;
        timbal += ruido * 0.15 * Math.Exp(-local * 30.0) * fuerza;

        double enPulso = local % PULSO;
        double platillo = 0.0;
        if (enPulso >= PULSO / 2.0) platillo = ruido * 0.12 * Math.Exp(-(enPulso - PULSO / 2.0) * 45.0);
        return timbal + platillo;
    }
}
