using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: dresses up the cauldron (Shop/Props/Cauldron) - raises it on longer legs over a
// little campfire, swaps the flat brew for a rippling surface, and adds bubbles, steam, sounds,
// and the "toss a potion in" trigger.
//   Tools > Arcane > Build Cauldron   (safe to re-run: it replaces what it added before)
public static class CauldronBuilder
{
    const float Raise = 0.18f;
    static readonly string[] Added = { "Brew Surface", "Fire", "Steam", "Bubbles", "Splash", "Smoke Puff", "Bubbling Sound", "Splash Sound" };

    [MenuItem("Tools/Arcane/Build Cauldron")]
    public static void Build()
    {
        var cauldron = GameObject.Find("Shop/Props/Cauldron");
        if (cauldron == null) { Debug.LogError("Shop/Props/Cauldron not found"); return; }
        var root = cauldron.transform;
        Undo.RegisterFullObjectHierarchyUndo(cauldron, "Build Cauldron");

        foreach (var name in Added)
        {
            var old = root.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        // --- Up on longer legs, so a fire fits underneath (only once) ---
        if (root.position.y < 0.05f)
        {
            root.position += Vector3.up * Raise;
            var glowLight = GameObject.Find("Shop/Props/Cauldron Glow");
            if (glowLight != null) { Undo.RecordObject(glowLight.transform, "raise"); glowLight.transform.position += Vector3.up * Raise; }
        }
        // Legs: three evenly spaced, tucked in under the round belly (whose sides curve in near the
        // bottom), running from inside the belly down to the floor so they visibly hold it up
        const float legRadius = 0.17f, legTop = 0.2f, legBottom = -Raise;
        int leg = 0;
        foreach (Transform t in root)
            if (t.name == "Leg")
            {
                float a = leg++ * Mathf.PI * 2f / 3f;
                t.localScale = new Vector3(t.localScale.x, (legTop - legBottom) / 2f, t.localScale.z); // cylinder is 2 units tall
                t.localPosition = new Vector3(Mathf.Cos(a) * legRadius, (legTop + legBottom) / 2f, Mathf.Sin(a) * legRadius);
            }

        var ico = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Generated/LowPolyIco.asset");
        var brewMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Shop/CauldronBrew.mat");
        var particleMat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");

        // --- Rippling brew surface replaces the flat disc ---
        var oldBrew = root.Find("Brew");
        if (oldBrew != null) oldBrew.GetComponent<Renderer>().enabled = false;
        var surface = new GameObject("Brew Surface");
        surface.transform.SetParent(root, false);
        surface.transform.localPosition = new Vector3(0, 0.585f, 0);
        surface.transform.localScale = new Vector3(0.6f, 1f, 0.6f);
        surface.AddComponent<MeshFilter>().sharedMesh = BrewDisc();
        surface.AddComponent<MeshRenderer>().sharedMaterial = brewMat;

        // --- Campfire underneath ---
        var fire = new GameObject("Fire").transform;
        fire.SetParent(root, false);
        fire.localPosition = new Vector3(0, -Raise + 0.005f, 0);
        var bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Exterior/Bark.mat");
        for (int i = 0; i < 3; i++)
        {
            var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            log.name = "Log";
            Object.DestroyImmediate(log.GetComponent<Collider>());
            log.transform.SetParent(fire, false);
            log.transform.localPosition = new Vector3(0, 0.035f, 0);
            log.transform.localRotation = Quaternion.Euler(0, i * 60f, 90f);   // lying down, in a star
            log.transform.localScale = new Vector3(0.07f, 0.16f, 0.07f);      // 32cm long
            log.GetComponent<Renderer>().sharedMaterial = bark;
        }
        var coalMat = FindMaterial("FlameGlow");
        for (int i = 0; i < 6; i++)
        {
            var coal = new GameObject("Ember Coal");
            coal.transform.SetParent(fire, false);
            float a = i * 1.05f;
            coal.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.07f, 0.03f, Mathf.Sin(a) * 0.07f);
            coal.transform.localScale = Vector3.one * (0.02f + (i % 3) * 0.006f);
            coal.AddComponent<MeshFilter>().sharedMesh = ico;
            coal.AddComponent<MeshRenderer>().sharedMaterial = coalMat;
        }
        var fireMat = AdditiveParticles();
        Flames(fire, fireMat);
        Embers(fire, fireMat);

        var light = new GameObject("Fire Light").AddComponent<Light>();
        light.transform.SetParent(fire, false);
        light.transform.localPosition = new Vector3(0, 0.15f, 0);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.2f);
        light.range = 1.8f;
        light.intensity = 2f;
        light.shadows = LightShadows.None;
        light.lightmapBakeType = LightmapBakeType.Realtime; // it flickers, so it can't be baked

        var crackle = fire.gameObject.AddComponent<AudioSource>();
        crackle.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sourced/candleCrackle.wav");
        Loop3D(crackle, 0.35f, 0.4f, 4f);

        // --- Steam, bubbles, splash, smoke ---
        Steam(root, particleMat);
        Bubbles(root, particleMat, ico);
        var splash = Splash(root, particleMat, ico);
        var puff = SmokePuff(root, particleMat);

        var bubbling = new GameObject("Bubbling Sound").AddComponent<AudioSource>();
        bubbling.transform.SetParent(root, false);
        bubbling.transform.localPosition = new Vector3(0, 0.6f, 0);
        bubbling.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/brew_bubbling.wav");
        Loop3D(bubbling, 0.3f, 0.5f, 5f);

        var splashAudio = new GameObject("Splash Sound").AddComponent<AudioSource>();
        splashAudio.transform.SetParent(root, false);
        splashAudio.transform.localPosition = new Vector3(0, 0.6f, 0);
        splashAudio.playOnAwake = false;
        splashAudio.spatialBlend = 1f;
        splashAudio.minDistance = 0.6f;
        splashAudio.maxDistance = 8f;

        // --- "Toss a potion in" trigger: a box just above the brew. It's on the cauldron itself so
        //     the Cauldron script receives OnTriggerEnter. ---
        foreach (var bc in cauldron.GetComponents<BoxCollider>())
            if (bc.isTrigger) Object.DestroyImmediate(bc);
        var trigger = cauldron.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 0.67f, 0);
        trigger.size = new Vector3(0.5f, 0.2f, 0.5f);

        var c = cauldron.GetComponent<Cauldron>();
        if (c == null) c = cauldron.AddComponent<Cauldron>();
        c.brewSurface = surface.GetComponent<MeshFilter>();
        c.fireLight = light;
        c.fireIntensity = 2f;
        c.splash = splash;
        c.smokePuff = puff;
        c.splashAudio = splashAudio;
        c.splashSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/cauldron_splash.wav");
        c.fairy = Object.FindFirstObjectByType<FairyGuide>(FindObjectsInactive.Include);

        EditorSceneManager.MarkSceneDirty(cauldron.scene);
        Debug.Log("Cauldron built.");
    }

    // ---------- particles ----------

    static ParticleSystem NewSystem(Transform parent, string name, Vector3 localPos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        return ps;
    }

    static void Fade(ParticleSystem ps, Color start, Color end, float peak = 0.15f)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(start, 0), new GradientColorKey(end, 1) },
                  new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, peak), new GradientAlphaKey(0, 1) });
        col.color = g;
    }

    static void Flames(Transform fire, Material mat)
    {
        var ps = NewSystem(fire, "Flames", new Vector3(0, 0.05f, 0), mat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
        main.startColor = new Color(1f, 0.6f, 0.2f, 0.8f);
        main.maxParticles = 120;
        var em = ps.emission; em.rateOverTime = 60f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = 0.07f;
        shape.rotation = new Vector3(-90, 0, 0); // a cone pointing up: particles rise
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
        Fade(ps, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.3f, 0.1f), 0.1f);
        ps.Play();
    }

    static void Embers(Transform fire, Material mat)
    {
        var ps = NewSystem(fire, "Embers", new Vector3(0, 0.08f, 0), mat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.015f);
        main.startColor = new Color(1f, 0.6f, 0.2f);
        main.maxParticles = 30;
        var em = ps.emission; em.rateOverTime = 6f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 15f; shape.radius = 0.06f; shape.rotation = new Vector3(-90, 0, 0);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 1.5f;
        Fade(ps, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.3f, 0.1f), 0.05f);
        ps.Play();
    }

    static void Steam(Transform root, Material mat)
    {
        var ps = NewSystem(root, "Steam", new Vector3(0, 0.62f, 0), mat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        main.startColor = new Color(0.6f, 1f, 0.75f, 0.22f);
        main.maxParticles = 20;
        var em = ps.emission; em.rateOverTime = 4f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 10f; shape.radius = 0.2f; shape.rotation = new Vector3(-90, 0, 0);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.8f, 1, 2.2f));
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.5f;
        Fade(ps, Color.white, Color.white, 0.3f);
        ps.Play();
    }

    static void Bubbles(Transform root, Material mat, Mesh ico)
    {
        var ps = NewSystem(root, "Bubbles", new Vector3(0, 0.59f, 0), mat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = 0.01f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startColor = new Color(0.85f, 1f, 0.9f);
        main.maxParticles = 20;
        var em = ps.emission; em.rateOverTime = 7f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 0f; shape.radius = 0.22f; shape.rotation = new Vector3(-90, 0, 0);
        // Swell up, then vanish = pop
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh; // little faceted balls instead of flat sprites
        r.mesh = ico;
        ps.Play();
    }

    static ParticleSystem Splash(Transform root, Material mat, Mesh ico)
    {
        var ps = NewSystem(root, "Splash", new Vector3(0, 0.6f, 0), mat);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        main.startColor = new Color(0.55f, 1f, 0.75f);
        main.gravityModifier = 1f;
        main.maxParticles = 60;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 30f; shape.radius = 0.08f; shape.rotation = new Vector3(-90, 0, 0);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = ico;
        return ps;
    }

    static ParticleSystem SmokePuff(Transform root, Material mat)
    {
        var ps = NewSystem(root, "Smoke Puff", new Vector3(0, 0.7f, 0), mat);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.maxParticles = 40;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 25) });
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.1f;
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2f));
        var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.limit = 0.3f; vel.dampen = 0.15f;
        Fade(ps, Color.white, Color.white, 0.1f);
        return ps;
    }

    // Additive blending: overlapping particles ADD their light, so a cluster of flames gets bright
    // like real fire, instead of just stacking up like paper cutouts
    static Material AdditiveParticles()
    {
        const string path = "Assets/Materials/Shop/FireAdditive.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            AssetDatabase.CopyAsset("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat", path);
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        mat.SetFloat("_Surface", 1f);   // transparent
        mat.SetFloat("_Blend", 2f);     // URP blend mode 2 = Additive
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    // ---------- helpers ----------

    static void Loop3D(AudioSource a, float volume, float minDistance, float maxDistance)
    {
        a.loop = true;
        a.playOnAwake = true;
        a.volume = volume;
        a.spatialBlend = 1f;
        a.minDistance = minDistance;
        a.maxDistance = maxDistance;
    }

    static Material FindMaterial(string name)
    {
        foreach (var guid in AssetDatabase.FindAssets(name + " t:Material"))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.name == name) return m;
        }
        return null;
    }

    // A flat, faceted disc (radius 0.5) made of rings of triangles, so it can ripple
    static Mesh BrewDisc()
    {
        const int rings = 4, segments = 14;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        Vector3 P(int ring, int seg)
        {
            float r = 0.5f * ring / rings;
            float a = (seg % segments) / (float)segments * Mathf.PI * 2f + ring * 0.2f; // twist rings a little
            return new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var t = b; b = c; c = t; } // face up
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }
        for (int ring = 0; ring < rings; ring++)
            for (int s = 0; s < segments; s++)
            {
                if (ring == 0) { Tri(Vector3.zero, P(1, s), P(1, s + 1)); continue; }
                Vector3 a = P(ring, s), b = P(ring, s + 1), c = P(ring + 1, s), d = P(ring + 1, s + 1);
                Tri(a, c, d);
                Tri(a, d, b);
            }

        var mesh = new Mesh { name = "BrewDisc" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Directory.CreateDirectory("Assets/Models/Generated");
        AssetDatabase.CreateAsset(mesh, "Assets/Models/Generated/BrewDisc.asset");
        return mesh;
    }
}
