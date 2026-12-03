using System;

/// <summary>
/// Clases con la misma forma que el JSON del servidor (docs/formato_json.md, sección 4).
/// JsonUtility llena los campos por nombre, así que deben llamarse exactamente igual.
/// </summary>
[Serializable]
public class EstadoJuego
{
    public int turno;
    public int agente_turno;
    public string estrategia;
    public string estado_partida;   // "jugando", "victoria", "derrota_perdidos", "derrota_casco"
    public int rescatados;
    public int perdidos;
    public int danio;
    public AgenteDatos[] agentes;
    public SenalDatos[] senales;
    public AlienDatos[] aliens;
    public CompuertaDatos[] compuertas;
    public MuroDatos[] muros_danados;
    public EventoDatos[] eventos;
}

[Serializable]
public class AgenteDatos
{
    public int id;
    public int fila;
    public int col;
    public int pa;
    public bool escoltando;
    public bool derribado;
    // 0.3.0: estrategia mejorada. En la aleatoria llegan vacíos ("", -1, []).
    public string rol;              // "rescatador", "guardian" o ""
    public int objetivo_fila;
    public int objetivo_col;
    public CeldaDatos[] ruta;       // celdas que le faltan, sin la actual
}

[Serializable]
public class CeldaDatos
{
    public int fila;
    public int col;
}

[Serializable]
public class SenalDatos
{
    public int fila;
    public int col;
    public bool revelada;
    public string tipo;             // "desconocida" o "piloto"
}

[Serializable]
public class AlienDatos
{
    public int fila;
    public int col;
    public string tipo;             // "espora" o "criatura"
}

[Serializable]
public class CompuertaDatos
{
    public int fila1;
    public int col1;
    public int fila2;
    public int col2;
    public string estado;           // "cerrada", "abierta" o "destruida"
}

[Serializable]
public class MuroDatos
{
    public int fila;
    public int col;
    public int lado;
    public int danio;               // 1 dañado, 2 destruido
}

[Serializable]
public class EventoDatos
{
    public string tipo;
    public int agente;
    public int fila;
    public int col;
    public int fila2;
    public int col2;
}

/// <summary>Lo que Unity le manda al servidor (sección 2.1).</summary>
[Serializable]
public class PeticionServidor
{
    public string accion;           // "iniciar" o "turno"
    public string estrategia;       // "aleatoria" o "mejorada"
}
