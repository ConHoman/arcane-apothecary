using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: gives Pip a tiny faceted witch hat (purple, gold band, bent tip) that wobbles as
// she flies. It's added to the existing Pip, so everything that points at her keeps working.
//   Tools > Arcane > Build Pip Hat   (re-running replaces the old hat)
public static class PipHatBuilder
{
    [MenuItem("Tools/Arcane/Build Pip Hat")]
    public static void Build()
    {
        var pip = Object.FindFirstObjectByType<FairyGuide>(FindObjectsInactive.Include);
        if (pip == null) { Debug.LogError("Pip not found"); return; }
        var body = pip.body;
        Undo.RegisterFullObjectHierarchyUndo(pip.gameObject, "Pip Hat");

        var old = body.Find("Hat");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // A faint glow keeps the colors readable in the dim shop (Pip isn't part of the baked lighting)
        var purple = Mat("HatPurple", new Color(0.60f, 0.30f, 0.88f), new Color(0.16f, 0.06f, 0.26f));
        var gold = Mat("HatGold", new Color(1f, 0.82f, 0.32f), new Color(0.45f, 0.32f, 0.06f));
        var cone = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Generated/LowPolyCone.asset");

        // Pivot just above her head (her glowing body has a 3.5cm radius), at a jaunty tilt
        var hat = new GameObject("Hat").transform;
        hat.SetParent(body, false);
        hat.localPosition = new Vector3(0, 0.03f, -0.003f);
        hat.localRotation = Quaternion.Euler(-12f, 0f, 10f);

        // Lathe outlines: (radius, height) points spun into faceted shapes, like the potions
        Part(hat, "Brim", PotionBuilder.SaveMesh(PotionBuilder.Lathe(PotionBuilder.V(
            0.001f,0f, 0.052f,0f, 0.054f,0.005f, 0.030f,0.008f), 10, 0f), "PipHat_Brim"), purple);
        Part(hat, "Crown", PotionBuilder.SaveMesh(PotionBuilder.Lathe(PotionBuilder.V(
            0.028f,0.004f, 0.016f,0.050f), 8, 0f), "PipHat_Crown"), purple);
        Part(hat, "Band", PotionBuilder.SaveMesh(PotionBuilder.Lathe(PotionBuilder.V(
            0.0295f,0.005f, 0.0275f,0.016f), 8, 0f), "PipHat_Band"), gold);

        // The floppy tip, bent backwards
        var tip = new GameObject("Tip");
        tip.transform.SetParent(hat, false);
        tip.transform.localPosition = new Vector3(0, 0.048f, 0);
        tip.transform.localRotation = Quaternion.Euler(-35f, 0, 0);
        tip.transform.localScale = new Vector3(0.016f, 0.04f, 0.016f);
        tip.AddComponent<MeshFilter>().sharedMesh = cone;
        tip.AddComponent<MeshRenderer>().sharedMaterial = purple;

        hat.gameObject.AddComponent<HatWobble>();

        EditorSceneManager.MarkSceneDirty(pip.gameObject.scene);
        Debug.Log("Pip has a hat.");
    }

    static void Part(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material Mat(string name, Color color, Color glow)
    {
        string path = $"Assets/Materials/Fairy/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.2f);
        // URP only keeps the glow switched on when the material is flagged as emissive
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", glow);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }
}
