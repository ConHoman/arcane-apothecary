using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: builds the windowsill owl from faceted shapes and the three sill landing spots.
//   Tools > Arcane > Build Owl   (re-running replaces the old one)
public static class OwlBuilder
{
    const string MaterialFolder = "Assets/Materials/Owl";

    [MenuItem("Tools/Arcane/Build Owl")]
    public static void Build()
    {
        foreach (var name in new[] { "Owl", "Owl Sills" })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }
        Directory.CreateDirectory(MaterialFolder);

        var ico = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Generated/LowPolyIco.asset");
        var cone = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Generated/LowPolyCone.asset");
        var brown = Mat("OwlBrown", new Color(0.40f, 0.28f, 0.18f));
        var dark = Mat("OwlDark", new Color(0.27f, 0.18f, 0.11f));
        var tan = Mat("OwlTan", new Color(0.80f, 0.67f, 0.50f));
        var eye = Mat("OwlEye", new Color(1f, 0.75f, 0.2f), glow: new Color(0.35f, 0.22f, 0.02f));
        var pupil = Mat("OwlPupil", new Color(0.05f, 0.04f, 0.04f));
        var beak = Mat("OwlBeak", new Color(0.85f, 0.6f, 0.25f));

        // --- Landing spots: each one's forward faces into the room ---
        var sillRoot = new GameObject("Owl Sills");
        Undo.RegisterCreatedObjectUndo(sillRoot, "Owl Sills");
        var sills = new[]
        {
            Sill(sillRoot.transform, "Left window sill", new Vector3(-3.25f, 0.98f, -1.5f), Vector3.right),
            Sill(sillRoot.transform, "Arched window sill", new Vector3(-3.25f, 0.79f, 1.5f), Vector3.right),
            Sill(sillRoot.transform, "Right window sill", new Vector3(3.25f, 0.98f, 1.5f), Vector3.left),
        };

        // --- The owl (about 24cm tall, origin at its feet, facing +Z) ---
        var root = new GameObject("Owl");
        Undo.RegisterCreatedObjectUndo(root, "Owl");
        var model = new GameObject("Model").transform;
        model.SetParent(root.transform, false);

        Part(model, "Body", ico, brown, new Vector3(0, 0.09f, 0), new Vector3(0.085f, 0.11f, 0.08f));
        Part(model, "Belly", ico, tan, new Vector3(0, 0.08f, 0.045f), new Vector3(0.06f, 0.08f, 0.04f));
        Part(model, "Foot L", cone, beak, new Vector3(-0.025f, 0.004f, 0.035f), new Vector3(0.012f, 0.012f, 0.012f), new Vector3(90, 0, 0));
        Part(model, "Foot R", cone, beak, new Vector3(0.025f, 0.004f, 0.035f), new Vector3(0.012f, 0.012f, 0.012f), new Vector3(90, 0, 0));
        Part(model, "Tail", ico, dark, new Vector3(0, 0.03f, -0.065f), new Vector3(0.035f, 0.05f, 0.015f), new Vector3(-30, 0, 0));

        // Wings pivot at the shoulder so they can flap
        var wingL = new GameObject("Wing L").transform; wingL.SetParent(model, false); wingL.localPosition = new Vector3(-0.07f, 0.14f, 0);
        Part(wingL, "Feathers", ico, dark, new Vector3(-0.012f, -0.055f, -0.005f), new Vector3(0.018f, 0.075f, 0.055f), new Vector3(0, 0, -8));
        var wingR = new GameObject("Wing R").transform; wingR.SetParent(model, false); wingR.localPosition = new Vector3(0.07f, 0.14f, 0);
        Part(wingR, "Feathers", ico, dark, new Vector3(0.012f, -0.055f, -0.005f), new Vector3(0.018f, 0.075f, 0.055f), new Vector3(0, 0, 8));

        // Head turns on its own pivot (owls can look almost straight behind them)
        var head = new GameObject("Head").transform; head.SetParent(model, false); head.localPosition = new Vector3(0, 0.175f, 0);
        Part(head, "Skull", ico, brown, new Vector3(0, 0.035f, 0), new Vector3(0.075f, 0.065f, 0.07f));
        Part(head, "Face Disc", ico, tan, new Vector3(0, 0.032f, 0.05f), new Vector3(0.06f, 0.05f, 0.02f));
        var eyeL = Part(head, "Eye L", ico, eye, new Vector3(-0.023f, 0.038f, 0.064f), Vector3.one * 0.018f);
        var eyeR = Part(head, "Eye R", ico, eye, new Vector3(0.023f, 0.038f, 0.064f), Vector3.one * 0.018f);
        Part(eyeL, "Pupil", ico, pupil, new Vector3(0, 0, 0.7f), Vector3.one * 0.5f);
        Part(eyeR, "Pupil", ico, pupil, new Vector3(0, 0, 0.7f), Vector3.one * 0.5f);
        Part(head, "Beak", cone, beak, new Vector3(0, 0.03f, 0.075f), new Vector3(0.008f, 0.02f, 0.008f), new Vector3(160, 0, 0));
        Part(head, "Tuft L", cone, dark, new Vector3(-0.042f, 0.075f, 0.01f), new Vector3(0.013f, 0.035f, 0.013f), new Vector3(0, 0, 25));
        Part(head, "Tuft R", cone, dark, new Vector3(0.042f, 0.075f, 0.01f), new Vector3(0.013f, 0.035f, 0.013f), new Vector3(0, 0, -25));

        var voice = root.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.minDistance = 0.8f;
        voice.maxDistance = 10f;

        var owl = root.AddComponent<WindowOwl>();
        owl.model = model.gameObject;
        owl.head = head;
        owl.eyes = new[] { eyeL, eyeR };
        owl.leftWing = wingL;
        owl.rightWing = wingR;
        owl.sills = sills;
        owl.voice = voice;
        owl.hoots = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sourced/owlHoot1.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sourced/owlHoot2.wav"),
        };
        owl.fairy = Object.FindFirstObjectByType<FairyGuide>(FindObjectsInactive.Include);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Owl built.");
    }

    static Transform Sill(Transform parent, string name, Vector3 pos, Vector3 intoRoom)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(pos, Quaternion.LookRotation(intoRoom));
        return t;
    }

    static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Material Mat(string name, Color color, Color glow = default)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.2f);
        if (glow.maxColorComponent > 0f)
        {
            // A faint glow so its eyes catch the light at night (URP needs the emissive flag + keyword)
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", glow);
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }
}
