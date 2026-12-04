using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Editor-only tool: builds low-poly, faceted potion models (matching the KayKit look) and swaps
// them into the five Bottle prefabs.
//   Tools > Arcane > Build Potion Models
//
// Each color gets its own bottle SHAPE as well as its own liquid color, so players who have trouble
// telling colors apart can still sort by shape. Gameplay components (Rigidbody, grab, collider,
// PotionBottle, tag) are left untouched; only the visible model inside each prefab is replaced.
public static class PotionBuilder
{
    const string MeshFolder = "Assets/Models/Generated/Potions";
    const string MaterialFolder = "Assets/Materials/Potions";
    const string ModelName = "Potion Model";

    // A bottle is described by its outline from bottom to top: (radius, height) points in meters.
    // Spinning that outline around the vertical axis (a "lathe") makes the 3D shape.
    struct Design
    {
        public string color;
        public Color liquid;
        public int sides;            // fewer sides = more faceted (4 = square bottle)
        public float rotate;         // spin the facets (degrees) so a square bottle faces you flat
        public Vector2[] glass;      // outer glass outline
        public Vector2[] cork;       // cork outline (sits in the neck)
        public float fill;           // liquid height
    }

    static readonly Design[] Designs =
    {
        new Design { color = "Red", liquid = new Color(0.90f, 0.18f, 0.20f), sides = 8, fill = 0.09f,   // round flask
            glass = V(0.028f,0, 0.047f,0.012f, 0.055f,0.045f, 0.053f,0.080f, 0.043f,0.110f, 0.026f,0.130f, 0.017f,0.145f, 0.017f,0.215f, 0.022f,0.220f, 0.022f,0.232f, 0.017f,0.234f),
            cork  = V(0.015f,0.222f, 0.019f,0.232f, 0.020f,0.270f, 0.016f,0.278f) },
        new Design { color = "Blue", liquid = new Color(0.20f, 0.45f, 0.98f), sides = 8, fill = 0.14f,  // tall bottle
            glass = V(0.036f,0, 0.042f,0.008f, 0.044f,0.030f, 0.044f,0.160f, 0.036f,0.185f, 0.018f,0.200f, 0.015f,0.235f, 0.020f,0.240f, 0.020f,0.250f, 0.015f,0.252f),
            cork  = V(0.013f,0.240f, 0.017f,0.250f, 0.018f,0.282f, 0.014f,0.288f) },
        new Design { color = "Green", liquid = new Color(0.30f, 0.85f, 0.30f), sides = 6, fill = 0.075f, // cone flask
            glass = V(0.046f,0, 0.055f,0.008f, 0.053f,0.030f, 0.032f,0.120f, 0.017f,0.160f, 0.016f,0.220f, 0.021f,0.225f, 0.021f,0.236f, 0.016f,0.238f),
            cork  = V(0.014f,0.226f, 0.018f,0.236f, 0.019f,0.272f, 0.015f,0.278f) },
        new Design { color = "Yellow", liquid = new Color(1.00f, 0.80f, 0.18f), sides = 4, rotate = 45f, fill = 0.11f, // square bottle
            glass = V(0.045f,0, 0.055f,0.010f, 0.055f,0.150f, 0.040f,0.175f, 0.020f,0.190f, 0.018f,0.225f, 0.024f,0.230f, 0.024f,0.240f, 0.018f,0.242f),
            cork  = V(0.016f,0.230f, 0.020f,0.240f, 0.021f,0.275f, 0.017f,0.282f) },
        new Design { color = "Purple", liquid = new Color(0.65f, 0.30f, 0.95f), sides = 8, fill = 0.07f, // teardrop, long neck
            glass = V(0.025f,0, 0.045f,0.010f, 0.054f,0.040f, 0.050f,0.075f, 0.035f,0.105f, 0.020f,0.125f, 0.012f,0.150f, 0.012f,0.230f, 0.018f,0.235f, 0.018f,0.246f, 0.012f,0.248f),
            cork  = V(0.010f,0.238f, 0.015f,0.246f, 0.016f,0.280f, 0.012f,0.286f) },
        // Pip's lucky potion: a six-sided crystal flask with shimmering white-gold liquid.
        // Deliberately a different shape AND tone from the yellow potions, so nobody confuses them.
        new Design { color = "Gold", liquid = new Color(1.00f, 0.74f, 0.22f), sides = 6, fill = 0.11f,
            glass = V(0.030f,0, 0.050f,0.030f, 0.055f,0.090f, 0.045f,0.130f, 0.020f,0.165f, 0.014f,0.190f, 0.014f,0.235f, 0.020f,0.240f, 0.020f,0.250f, 0.014f,0.252f),
            cork  = V(0.012f,0.240f, 0.016f,0.250f, 0.017f,0.282f, 0.012f,0.288f) },
    };

    [MenuItem("Tools/Arcane/Build Potion Models")]
    public static void Build()
    {
        Directory.CreateDirectory(MeshFolder);
        Directory.CreateDirectory(MaterialFolder);

        var glassMat = GlassMaterial();
        var corkMat = SolidMaterial("PotionCork", new Color(0.55f, 0.36f, 0.20f), Color.black);
        var corkMesh = new Dictionary<string, Mesh>();

        foreach (var d in Designs)
        {
            string prefabPath = $"Assets/Prefabs/Bottle ({d.color}).prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) { Debug.LogWarning("Missing " + prefabPath); continue; }

            // Glow so the colors read clearly in the dim, warm candlelit room
            bool gold = d.color == "Gold";
            var liquidMat = LiquidMaterial($"PotionLiquid_{d.color}", d.liquid, d.liquid * (gold ? 1.1f : 0.5f)); // gold glows brighter
            var glassMesh = SaveMesh(Lathe(d.glass, d.sides, d.rotate), $"Glass_{d.color}");
            // The liquid mesh fills the whole inside up to the cork; the shader cuts it off at the
            // (sloshing) surface, so the liquid can run anywhere in the bottle when it's tilted
            float innerTop = d.cork[0].y;
            var liquidMesh = SaveMesh(Lathe(LiquidOutline(d.glass, innerTop), d.sides, d.rotate), $"Liquid_{d.color}");
            var corkM = SaveMesh(Lathe(d.cork, 8, 0f), $"Cork_{d.color}");

            // Edit the prefab file directly (like double-clicking it to open Prefab Mode)
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                // Remove the old model(s)
                var old = new List<GameObject>();
                foreach (Transform child in root.transform)
                    if (child.name.StartsWith("Potion_") || child.name == ModelName) old.Add(child.gameObject);
                foreach (var o in old) Object.DestroyImmediate(o);

                // The prefab root is scaled (0.1, 0.15, 0.1), so undo that on the model's parent
                // to be able to build the parts in real meters. Bottom of the bottle = bottom of the collider.
                var model = new GameObject(ModelName);
                model.transform.SetParent(root.transform, false);
                Vector3 s = root.transform.localScale;
                model.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                model.transform.localPosition = new Vector3(0, -1f, 0); // collider spans -1..1 in root space

                Part(model.transform, "Liquid", liquidMesh, liquidMat);
                Part(model.transform, "Glass", glassMesh, gold ? GoldGlass(glassMat) : glassMat);
                Part(model.transform, "Cork", corkM, corkMat);

                // Point the script at the new liquid and give it the same color
                var bottle = root.GetComponent<PotionBottle>();
                bottle.liquidRenderer = model.transform.Find("Liquid").GetComponent<Renderer>();
                bottle.bottleColor = d.liquid;

                // Sloshing: tells the shader where the liquid's surface is each frame
                var wobble = root.GetComponent<LiquidWobble>();
                if (wobble == null) wobble = root.AddComponent<LiquidWobble>();
                wobble.liquid = bottle.liquidRenderer;
                wobble.fillHeight = d.fill;
                wobble.innerTop = innerTop;
                wobble.invertedHeight = InvertedSurfaceHeight(LiquidOutline(d.glass, innerTop), d.fill, innerTop);

                // Shake to fizz: bubbles rising inside the liquid + a fizzing sound
                wobble.bubbles = Bubbles(model.transform, d.liquid);
                wobble.fizzAudio = FizzSound(model.transform);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Potion models rebuilt.");
    }

    // Volume of liquid from the bottom up to height h, by adding up thin circular slices
    // (pi * r^2 * thickness). The facets change the exact number, but not the ratios we need.
    static float VolumeBelow(Vector2[] outline, float h)
    {
        float v = 0f;
        const int steps = 400;
        float bottom = outline[0].y, top = outline[outline.Length - 1].y;
        float dy = (top - bottom) / steps;
        for (int i = 0; i < steps; i++)
        {
            float y = bottom + (i + 0.5f) * dy;
            if (y > h) break;
            float r = RadiusAt(outline, y);
            v += Mathf.PI * r * r * dy;
        }
        return v;
    }

    static float RadiusAt(Vector2[] outline, float y)
    {
        for (int i = 0; i < outline.Length - 1; i++)
            if (y >= outline[i].y && y <= outline[i + 1].y)
                return Mathf.Lerp(outline[i].x, outline[i + 1].x, Mathf.InverseLerp(outline[i].y, outline[i + 1].y, y));
        return 0f;
    }

    // Upside down, the liquid collects at the cork end. Find the surface height that holds the same
    // amount of liquid as the bottle does when upright (binary search: halve the range each step).
    static float InvertedSurfaceHeight(Vector2[] outline, float fill, float innerTop)
    {
        float target = VolumeBelow(outline, fill);
        float total = VolumeBelow(outline, innerTop);
        float lo = outline[0].y, hi = innerTop;
        for (int i = 0; i < 40; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (total - VolumeBelow(outline, mid) > target) lo = mid; else hi = mid;
        }
        return (lo + hi) * 0.5f;
    }

    // Liquid uses the custom sloshing shader. Its glow is always on (no keyword needed).
    static Material LiquidMaterial(string name, Color color, Color glow)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var shader = Shader.Find("Arcane/PotionLiquid");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_EmissionColor", glow);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    // Tiny bubbles that float up through the liquid. LiquidWobble turns the emission rate up when shaken.
    static ParticleSystem Bubbles(Transform model, Color liquid)
    {
        var go = new GameObject("Bubbles");
        go.transform.SetParent(model, false);
        go.transform.localPosition = new Vector3(0, 0.03f, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true; // keeps "running" with 0 bubbles until the bottle is shaken
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
        main.startColor = Color.Lerp(liquid, Color.white, 0.6f); // pale version of the potion color
        main.simulationSpace = ParticleSystemSimulationSpace.World; // bubbles rise straight up, whatever the bottle does
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 60;

        var em = ps.emission;
        em.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.018f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f);
        vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0, 1) });
        col.color = g;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        return ps;
    }

    static AudioSource FizzSound(Transform model)
    {
        var go = new GameObject("Fizz Sound");
        go.transform.SetParent(model, false);
        var a = go.AddComponent<AudioSource>();
        a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sourced/sodaFizz.wav")
              ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/fizz_loop.wav"); // fallback: generated one
        a.loop = true;
        a.playOnAwake = false;
        a.volume = 0f;
        a.spatialBlend = 1f;
        a.minDistance = 0.2f;
        a.maxDistance = 5f;
        return a;
    }

    static void Part(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // The liquid follows the inside of the glass (a bit narrower) up to the fill line, then has a flat top
    static Vector2[] LiquidOutline(Vector2[] glass, float fill)
    {
        const float inset = 0.86f;
        var pts = new List<Vector2>();
        for (int i = 0; i < glass.Length; i++)
        {
            var p = glass[i];
            if (p.y <= fill)
            {
                pts.Add(new Vector2(p.x * inset, Mathf.Max(p.y, 0.004f)));
                continue;
            }
            // First point above the fill line: interpolate the radius exactly at the fill height
            var prev = glass[i - 1];
            float t = (fill - prev.y) / (p.y - prev.y);
            pts.Add(new Vector2(Mathf.Lerp(prev.x, p.x, t) * inset, fill));
            break;
        }
        return pts.ToArray();
    }

    // Spin an outline around the Y axis. Every face gets its own vertices -> flat, faceted shading.
    internal static Mesh Lathe(Vector2[] outline, int sides, float rotateDeg)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        Vector3 Ring(Vector2 p, int i)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f + rotateDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
        }

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            // Unity draws the side whose vertices go clockwise; flip if this one faces inward
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var t = b; b = c; c = t; }
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }

        // Side walls: one quad per outline segment per side
        for (int k = 0; k < outline.Length - 1; k++)
        {
            Vector2 p0 = outline[k], p1 = outline[k + 1];
            // Outward direction of this segment in the (radius, height) plane
            Vector2 seg = p1 - p0;
            Vector2 n2 = new Vector2(seg.y, -seg.x).normalized;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(p0, i), b = Ring(p0, i + 1), c = Ring(p1, i + 1), d = Ring(p1, i);
                Vector3 mid = (a + b + c + d) / 4f;
                Vector3 radial = new Vector3(mid.x, 0, mid.z).normalized;
                Vector3 outward = radial * n2.x + Vector3.up * n2.y;
                Tri(a, b, c, outward);
                Tri(a, c, d, outward);
            }
        }

        // Flat caps on the bottom and top
        Vector2 bottom = outline[0], top = outline[outline.Length - 1];
        for (int i = 0; i < sides; i++)
        {
            if (bottom.x > 0) Tri(new Vector3(0, bottom.y, 0), Ring(bottom, i), Ring(bottom, i + 1), Vector3.down);
            if (top.x > 0) Tri(new Vector3(0, top.y, 0), Ring(top, i), Ring(top, i + 1), Vector3.up);
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal static Mesh SaveMesh(Mesh mesh, string name)
    {
        mesh.name = name;
        string path = $"{MeshFolder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            // Overwrite in place so anything referencing the old mesh keeps working
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Material SolidMaterial(string name, Color color, Color emission)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.25f);
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION"); // a soft magical glow from the liquid
            mat.SetColor("_EmissionColor", emission);
            // URP only keeps the emission keyword on if this flag says the material is emissive
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat); // write it now, or the emission keyword can get lost
        return mat;
    }

    // Gold-tinted version of the glass for the lucky potion
    static Material GoldGlass(Material glass)
    {
        string path = $"{MaterialFolder}/PotionGlassGold.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(glass), path);
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        mat.CopyPropertiesFromMaterial(glass);
        mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.45f, 0.35f));
        mat.SetFloat("_Smoothness", 0.8f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    // See-through glass: start from a copy of the old potion glass (already set up as transparent in URP)
    static Material GlassMaterial()
    {
        string path = $"{MaterialFolder}/PotionGlass.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var guids = AssetDatabase.FindAssets("Potion_Glass t:Material");
            if (guids.Length > 0) AssetDatabase.CopyAsset(AssetDatabase.GUIDToAssetPath(guids[0]), path);
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        mat.SetColor("_BaseColor", new Color(0.92f, 0.97f, 1f, 0.2f));
        mat.SetFloat("_Smoothness", 0.55f);
        mat.SetFloat("_Metallic", 0f);

        // Plain alpha blending. "Premultiply" mode keeps reflections at full strength even where the
        // glass is see-through, which put a warm haze over the liquid colors.
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_BlendModePreserveSpecular", 0f); // URP's "Preserve Specular" re-enables premultiply if left on
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    internal static Vector2[] V(params float[] xy)
    {
        var pts = new Vector2[xy.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return pts;
    }
}
