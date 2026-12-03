using UnityEditor;
using UnityEngine;

/// <summary>
/// El escuadrón (Astronaut) y los Prototipos M (Mech) del Ultimate Space Kit se veían blancos:
/// al convertirlos de .glb a FBX se perdió su textura (una paleta de colores llamada Atlas).
/// Este menú crea un material URP con la textura correcta y lo pone en los prefabs.
/// También quita la esfera ("Icosphere") que se coló al convertir los modelos.
/// Menú: Rescate > Aplicar texturas del Space Kit. Se puede correr las veces que sea.
/// </summary>
public static class TexturasSpaceKit
{
    const string Carpeta = "Assets/ThirdParty/SpaceKit/";

    [MenuItem("Rescate/Aplicar texturas del Space Kit")]
    public static void Aplicar()
    {
        Material astronauta = CrearMaterial("Atlas_Astronaut", "M_Astronauta");
        Material mech = CrearMaterial("Atlas_Mech", "M_Mech");
        if (astronauta == null || mech == null) return;

        int cambiados = 0;
        for (int i = 1; i <= 3; i++) cambiados += PonerMaterial($"Assets/Prefabs/Personajes/Escuadron_{i}.prefab", astronauta);
        for (int i = 1; i <= 4; i++) cambiados += PonerMaterial($"Assets/Prefabs/Personajes/Prototipo_{i}.prefab", mech);

        AssetDatabase.SaveAssets();
        Debug.Log($"[Texturas] Listo: {cambiados} prefabs con su textura del Space Kit.");
    }

    // Material URP Lit con la paleta. Filtro Point para que los colores no se mezclen entre sí.
    static Material CrearMaterial(string textura, string nombre)
    {
        string rutaTex = Carpeta + "Texturas/" + textura + ".png";
        TextureImporter importador = AssetImporter.GetAtPath(rutaTex) as TextureImporter;
        if (importador == null)
        {
            Debug.LogError($"[Texturas] No encontré {rutaTex}");
            return null;
        }
        importador.filterMode = FilterMode.Point;
        importador.mipmapEnabled = false;
        importador.SaveAndReimport();
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaTex);

        string rutaMat = Carpeta + "Materiales/" + nombre + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(rutaMat);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(Carpeta + "Materiales"))
                AssetDatabase.CreateFolder("Assets/ThirdParty/SpaceKit", "Materiales");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, rutaMat);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static int PonerMaterial(string rutaPrefab, Material mat)
    {
        GameObject raiz = PrefabUtility.LoadPrefabContents(rutaPrefab);
        if (raiz == null) return 0;

        // Al convertir de .glb a FBX con Blender se coló una esfera ("Icosphere") que no es del modelo:
        // se veía como una bola blanca en los pies. Se apaga en el prefab (no se puede borrar porque
        // es parte del modelo importado, pero apagada no se dibuja).
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (t.name == "Icosphere") t.gameObject.SetActive(false);
        foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
        PrefabUtility.SaveAsPrefabAsset(raiz, rutaPrefab);
        PrefabUtility.UnloadPrefabContents(raiz);
        return 1;
    }
}
