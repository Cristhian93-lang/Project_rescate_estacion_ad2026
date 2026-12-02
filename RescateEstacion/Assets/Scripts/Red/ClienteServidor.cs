using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

/// <summary>
/// Cliente que habla con el servidor de Python, basado en WebClient.cs de la plantilla de clase.
/// Mientras el HUD esté corriendo, pide un turno, espera a que el VisualizadorEstado termine
/// de reproducirlo y después pide el siguiente (más rápido con x2 o x4).
/// </summary>
public class ClienteServidor : MonoBehaviour
{
    public string url = "http://localhost:8585";
    public HUDController hud;
    public VisualizadorEstado visualizador;

    [Tooltip("Segundos de espera entre un turno y el siguiente, a velocidad x1.")]
    public float segundosPorTurno = 0.5f;

    [Header("Modo prueba (sin servidor)")]
    [Tooltip("Si está activo, no se conecta: solo dibuja el estado de prueba.")]
    public bool modoPrueba = false;
    public TextAsset estadoDePrueba;

    private EstadoJuego ultimoEstado;
    private bool partidaIniciada = false;
    private bool partidaTerminada = false;
    private bool esperandoRespuesta = false;
    private float espera = 0f;

    void Update()
    {
        // Mientras llega la respuesta o se reproduce el turno, no se pide otro.
        if (esperandoRespuesta || visualizador.Ocupado) return;

        // Cuando termina de reproducirse el último turno, se anuncia el final.
        if (!partidaTerminada && ultimoEstado != null && ultimoEstado.estado_partida != "jugando")
        {
            partidaTerminada = true;
            hud.Detener();
            hud.MostrarMensaje(TextoFinal(ultimoEstado), ultimoEstado.estado_partida == "victoria");
            SonidosEstacion.Reproducir(ultimoEstado.estado_partida == "victoria" ? "rescate" : "perdido");
            Debug.Log($"[Cliente] Partida terminada: {ultimoEstado.estado_partida}.");
            return;
        }

        if (!hud.Corriendo) return;

        // Si la partida anterior ya terminó, se recarga la escena para empezar de cero.
        if (partidaTerminada)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }

        espera -= Time.deltaTime * hud.Velocidad;
        if (espera > 0f) return;
        espera = segundosPorTurno;

        if (modoPrueba)
        {
            if (!partidaIniciada && estadoDePrueba != null)
            {
                Aplicar(estadoDePrueba.text);
                partidaIniciada = true;
            }
            return;
        }

        StartCoroutine(EnviarPeticion(partidaIniciada ? "turno" : "iniciar"));
    }

    // Igual que SendData de la plantilla: POST con el JSON en el cuerpo.
    IEnumerator EnviarPeticion(string accion)
    {
        esperandoRespuesta = true;

        PeticionServidor peticion = new PeticionServidor();
        peticion.accion = accion;
        peticion.estrategia = hud.Estrategia;
        string json = JsonUtility.ToJson(peticion);

        WWWForm form = new WWWForm();
        using (UnityWebRequest www = UnityWebRequest.Post(url, form))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            www.uploadHandler = new UploadHandlerRaw(bodyRaw);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");

            yield return www.SendWebRequest();          // habla con Python

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Cliente] No se pudo conectar a {url}: {www.error}");
                hud.Detener();
            }
            else
            {
                if (accion == "iniciar") partidaIniciada = true;
                Aplicar(www.downloadHandler.text);      // respuesta de Python
            }
        }

        esperandoRespuesta = false;
    }

    void Aplicar(string texto)
    {
        ultimoEstado = JsonUtility.FromJson<EstadoJuego>(texto);
        visualizador.Aplicar(ultimoEstado);
    }

    static string TextoFinal(EstadoJuego e)
    {
        string titulo;
        switch (e.estado_partida)
        {
            case "victoria": titulo = "¡MISIÓN CUMPLIDA!"; break;
            case "derrota_perdidos": titulo = "MISIÓN FALLIDA: se perdieron 4 pilotos"; break;
            case "derrota_casco": titulo = "DESPRESURIZACIÓN: el casco llegó a 24"; break;
            default: titulo = e.estado_partida; break;
        }
        string estrategia = e.estrategia == "mejorada" ? "Mejorada" : "Aleatoria";
        return $"{titulo}\n<size=50%><color=#FFFFFF>Estrategia {estrategia} · {e.turno} turnos\n" +
               $"Rescatados {e.rescatados}/7 · Perdidos {e.perdidos}/4 · Daño al casco {e.danio}/24</color></size>";
    }
}
