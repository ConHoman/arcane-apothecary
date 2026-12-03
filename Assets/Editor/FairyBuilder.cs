using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Editor-only tool: assembles Pip the potion sprite in the open scene and wires up FairyGuide.
//   Tools > Arcane > Build Fairy Guide   (re-running replaces the old Pip)
public static class FairyBuilder
{
    const string MaterialFolder = "Assets/Materials/Fairy";

    [MenuItem("Tools/Arcane/Build Fairy Guide")]
    public static void Build()
    {
        foreach (var name in new[] { "Fairy Guide", "Fairy Path" })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        Directory.CreateDirectory(MaterialFolder);
        var ico = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Generated/LowPolyIco.asset");
        var coreMat = GlowMat("FairyCore", new Color(0.92f, 1f, 0.97f), new Color(0.45f, 0.55f, 0.5f));
        var eyeMat = UnlitMat("FairyEyes", new Color(0.12f, 0.08f, 0.14f));
        var wingMat = SeeThroughMat("FairyWing", new Color(0.9f, 1f, 1f, 0.75f));

        // --- Flight path: outside the right-hand window -> through it -> into the room ---
        var path = new GameObject("Fairy Path");
        Undo.RegisterCreatedObjectUndo(path, "Fairy Path");
        var points = new[]
        {
            Point(path.transform, "Outside", new Vector3(6.0f, 1.6f, 1.5f)),
            Point(path.transform, "Window", new Vector3(3.0f, 1.6f, 1.5f)),
            Point(path.transform, "Inside", new Vector3(2.0f, 1.5f, 0.6f)),
        };
        // Where she floats between comments (height follows the player's eyes at runtime)
        var perch = Point(path.transform, "Perch", new Vector3(0f, 2.15f, 0.3f));

        // --- Pip ---
        var root = new GameObject("Fairy Guide");
        Undo.RegisterCreatedObjectUndo(root, "Fairy Guide");
        root.transform.position = points[0].position;

        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);
        Ball(body, "Core", ico, coreMat, 0.035f);
        // Two little eyes on the front (Pip turns to face you while talking)
        Ball(body, "Eye L", ico, eyeMat, 0.0065f).localPosition = new Vector3(-0.012f, 0.008f, 0.031f);
        Ball(body, "Eye R", ico, eyeMat, 0.0065f).localPosition = new Vector3(0.012f, 0.008f, 0.031f);
        HaloGlow(body);

        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(body, false);
        light.type = LightType.Point;
        light.color = new Color(0.7f, 1f, 0.95f);
        light.range = 1.2f;
        light.intensity = 0.8f;
        light.shadows = LightShadows.None;
        light.lightmapBakeType = LightmapBakeType.Realtime; // it moves, so it can't be baked

        // Four wings: each has a pivot at the body (that's what flaps) and a flat blob as the wing
        var left = new[] { Wing(body, ico, wingMat, -1, 20f, 0.058f), Wing(body, ico, wingMat, -1, -25f, 0.045f) };
        var right = new[] { Wing(body, ico, wingMat, 1, 20f, 0.058f), Wing(body, ico, wingMat, 1, -25f, 0.045f) };

        Sparkles(root.transform);
        var (bubble, text) = SpeechBubble(root.transform);

        var voice = root.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0.8f; // mostly 3D, so you hear Pip from where Pip is
        voice.minDistance = 0.5f;
        voice.maxDistance = 6f;

        var guide = root.AddComponent<FairyGuide>();
        guide.body = body;
        guide.leftWings = left;
        guide.rightWings = right;
        guide.bubble = bubble;
        guide.text = text;
        guide.glow = light;
        guide.entryPath = points;
        guide.perch = perch;
        guide.voice = voice;
        guide.chirp = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/fairy_chirp.wav");
        guide.twinkle = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/fairy_twinkle.wav");

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Fairy Guide built.");
    }

    static Transform Point(Transform parent, string name, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = pos;
        return t;
    }

    static Transform Ball(Transform parent, string name, Mesh ico, Material mat, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * radius;
        go.AddComponent<MeshFilter>().sharedMesh = ico;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // A single big, soft particle that always faces the camera = a fuzzy glow around Pip
    static void HaloGlow(Transform parent)
    {
        var go = new GameObject("Halo Glow");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 1000f;
        main.startSpeed = 0f;
        main.startSize = 0.2f;
        main.startColor = new Color(0.65f, 1f, 0.95f, 0.7f);
        main.maxParticles = 1;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // follows Pip
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var shape = ps.shape;
        shape.enabled = false;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
    }

    // Lit (so the facets show) but glowing. URP keeps the glow switched on only if the material is
    // flagged as emissive, so set that flag too.
    static Material GlowMat(string name, Color color, Color glow)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.4f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", glow);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    static Transform Wing(Transform body, Mesh ico, Material mat, int side, float sweep, float length)
    {
        var pivot = new GameObject(side < 0 ? "Wing L" : "Wing R").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = new Vector3(0.015f * side, 0.012f, -0.01f);

        var wing = new GameObject("Membrane");
        wing.transform.SetParent(pivot, false);
        wing.transform.localPosition = new Vector3(length * side, 0.012f, 0);
        wing.transform.localRotation = Quaternion.Euler(0, sweep * side, 12f * side);
        wing.transform.localScale = new Vector3(length, 0.003f, length * 0.55f); // a squashed blob = a wing
        wing.AddComponent<MeshFilter>().sharedMesh = ico;
        var r = wing.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return pivot;
    }

    static void Sparkles(Transform parent)
    {
        var go = new GameObject("Sparkle Trail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.5f), new Color(0.6f, 1f, 1f));
        main.gravityModifier = -0.02f; // drift gently upward
        main.simulationSpace = ParticleSystemSimulationSpace.World; // sparkles stay behind as a trail

        var em = ps.emission;
        em.rateOverTime = 12f;
        em.rateOverDistance = 30f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.02f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
        col.color = g;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
    }

    static (GameObject, TMP_Text) SpeechBubble(Transform parent)
    {
        // A world-space canvas is UI that lives in the 3D world (like a sign) instead of on the screen.
        // 1 canvas unit = 1mm here (scale 0.001), so the bubble is 44cm x 15cm.
        var go = new GameObject("Speech Bubble", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(-0.04f, 0.15f, 0);
        go.transform.localScale = Vector3.one * 0.001f;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(440, 150);

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(go.transform, false);
        Stretch(bg.GetComponent<RectTransform>(), 0);
        var img = bg.GetComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"); // rounded corners
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 0.96f, 0.86f, 0.96f); // parchment

        var txt = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txt.transform.SetParent(go.transform, false);
        Stretch(txt.GetComponent<RectTransform>(), 22);
        var tmp = txt.GetComponent<TextMeshProUGUI>();
        var hud = Object.FindFirstObjectByType<GameManager>();
        if (hud != null && hud.progressText != null) tmp.font = hud.progressText.font; // match the game's font
        tmp.fontSize = 30;
        tmp.color = new Color(0.25f, 0.15f, 0.08f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.text = "Hello!";

        return (go, tmp);
    }

    static void Stretch(RectTransform r, float margin)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(margin, margin);
        r.offsetMax = new Vector2(-margin, -margin);
    }

    static Material UnlitMat(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color); // unlit = ignores lighting, so it reads as glowing
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // See-through: start from the potion glass (already set up as transparent alpha-blended)
    static Material SeeThroughMat(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            AssetDatabase.CopyAsset("Assets/Materials/Potions/PotionGlass.mat", path);
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
