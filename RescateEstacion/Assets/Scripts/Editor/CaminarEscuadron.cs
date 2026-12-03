using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Agrega la animación de caminar al escuadrón: en los Animator Controller de Astronaut, Astronaut_2
/// y Astronaut_3 crea el estado "Caminar" con el clip CharacterArmature|Walk del FBX, el parámetro
/// bool "caminando" y las transiciones Idle ⇄ Caminar (como el idle/walk de la Clase 3).
/// VisualizadorEstado prende "caminando" mientras el agente se mueve.
/// Menú: Rescate > Animación de caminar del escuadrón. Solo hace falta correrlo una vez.
/// </summary>
public static class CaminarEscuadron
{
    [MenuItem("Rescate/Animación de caminar del escuadrón")]
    public static void Agregar()
    {
        int listos = 0;
        foreach (string nombre in new[] { "Astronaut", "Astronaut_2", "Astronaut_3" })
        {
            var controlador = AssetDatabase.LoadAssetAtPath<AnimatorController>($"Assets/Animacion/{nombre}.controller");
            AnimationClip caminar = BuscarClip($"Assets/ThirdParty/SpaceKit/{nombre}.fbx", "CharacterArmature|Walk");
            if (controlador == null || caminar == null)
            {
                Debug.LogWarning($"[Caminar] Falta el controller o el clip de {nombre}");
                continue;
            }

            bool tieneParametro = false;
            foreach (AnimatorControllerParameter p in controlador.parameters)
                if (p.name == "caminando") tieneParametro = true;
            if (!tieneParametro) controlador.AddParameter("caminando", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine maquina = controlador.layers[0].stateMachine;
            AnimatorState quieto = maquina.defaultState;
            AnimatorState estadoCaminar = null;
            foreach (ChildAnimatorState c in maquina.states)
                if (c.state.name == "Caminar") estadoCaminar = c.state;

            if (estadoCaminar == null)
            {
                estadoCaminar = maquina.AddState("Caminar");
                estadoCaminar.motion = caminar;

                AnimatorStateTransition ida = quieto.AddTransition(estadoCaminar);
                ida.hasExitTime = false;
                ida.duration = 0.1f;
                ida.AddCondition(AnimatorConditionMode.If, 0, "caminando");

                AnimatorStateTransition vuelta = estadoCaminar.AddTransition(quieto);
                vuelta.hasExitTime = false;
                vuelta.duration = 0.15f;
                vuelta.AddCondition(AnimatorConditionMode.IfNot, 0, "caminando");
            }
            EditorUtility.SetDirty(controlador);
            listos++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Caminar] Listo: {listos} controllers del escuadrón con la animación de caminar.");
    }

    static AnimationClip BuscarClip(string rutaFbx, string nombreClip)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(rutaFbx))
            if (o is AnimationClip clip && clip.name == nombreClip && !clip.name.StartsWith("__preview__"))
                return clip;
        return null;
    }
}
