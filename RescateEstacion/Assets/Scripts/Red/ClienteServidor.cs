using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

/// <summary>
/// Cliente que habla con el servidor de Python, basado en WebClient.cs de la plantilla de clase.
/// Mientras el HUD esté corriendo, pide un turno cada cierto tiempo (más rápido con x2 o x4)
/// y le pasa el estado que responde el servidor al VisualizadorEstado.
/// </summary>
public class ClienteServidor : MonoBehaviour
{
    public string url = "http://localhost:8585";
    public HUDController hud;
    public VisualizadorEstado visualizador;

    [Tooltip("Segundos entre turnos a velocidad x1.")]
    public float segundosPorTurno = 1f;

    [Header("Modo prueba (sin servidor)")]
    [Tooltip("Si está activo, no se conecta: solo dibuja el estado de prueba.")]
    public bool modoPrueba = false;
    public TextAsset estadoDePrueba;

    private bool partidaIniciada = false;
    private bool partidaTerminada = false;
    private bool esperandoRespuesta = false;
    private float espera = 0f;

    void Update()
    {
        if (hud == null || !hud.Corriendo || esperandoRespuesta) return;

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
        EstadoJuego estado = JsonUtility.FromJson<EstadoJuego>(texto);
        visualizador.Aplicar(estado);

        if (estado.estado_partida != "jugando")
        {
            Debug.Log($"[Cliente] Partida terminada: {estado.estado_partida}. Presiona Iniciar para jugar otra.");
            partidaTerminada = true;
            hud.Detener();
        }
    }
}
