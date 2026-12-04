using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only tool: builds the scenery you see through the shop's windows.
//   Tools > Arcane > Build Exterior   - (re)builds everything under a root object named "Exterior"
//
// Everything is made from simple shapes (planes, cylinders, a generated cone mesh) so it matches
// the low-poly KayKit style without needing extra asset packs. A fixed random seed means you get
// the same layout every time; change Seed to get a different forest.
public static class ExteriorBuilder
{
    const int Seed = 1234;
    const int TreeCount = 120;
    const float TreeMinRadius = 7f, TreeMaxRadius = 45f, TreeSpacing = 2.4f;
    const float GroundY = -0.12f; // just below the shop floor
    const int BushCount = 50;
    const int GrassNear = 2600, GrassFar = 1400;   // tufts within 12m of the house / out to 30m
    const int FlowerCount = 300;
    const int GrassSectors = 8;                   // grass is merged into this many slices around the house

    const string GeneratedFolder = "Assets/Models/Generated";
    const string MaterialFolder = "Assets/Materials/Exterior";

    [MenuItem("Tools/Arcane/Build Exterior")]
    public static void Build()
    {
        var old = GameObject.Find("Exterior");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("Exterior");
        Undo.RegisterCreatedObjectUndo(root, "Build Exterior");

        var rng = new System.Random(Seed);
        Mesh cone = GetConeMesh();

        var grass = Mat("Grass", new Color(0.16f, 0.24f, 0.12f));
        var hill = Mat("Hill", new Color(0.13f, 0.20f, 0.11f));
        var pineA = Mat("PineDark", new Color(0.09f, 0.20f, 0.13f));
        var pineB = Mat("PineLight", new Color(0.14f, 0.27f, 0.15f));
        var bark = Mat("Bark", new Color(0.28f, 0.18f, 0.11f));
        var stone = Mat("Stone", new Color(0.42f, 0.40f, 0.38f));
        var bush = Mat("Bush", new Color(0.15f, 0.29f, 0.14f));
        var mountain = Mat("Mountain", new Color(0.26f, 0.24f, 0.33f));

        // --- Ground: 200m square, so you never see its edge through the fog ---
        var ground = Prim(PrimitiveType.Plane, "Ground", root.transform, grass);
        ground.transform.position = new Vector3(0, GroundY, 0);
        ground.transform.localScale = new Vector3(20, 1, 20);

        // --- Rolling hills and distant mountains (fog turns them into soft silhouettes) ---
        var hills = Group("Hills", root.transform);
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.PI * 2f + Range(rng, -0.2f, 0.2f);
            float r = Range(rng, 50f, 70f);
            var h = Prim(PrimitiveType.Sphere, "Hill", hills, hill);
            h.transform.position = new Vector3(Mathf.Cos(a) * r, GroundY - 2f, Mathf.Sin(a) * r);
            h.transform.localScale = new Vector3(Range(rng, 30f, 45f), Range(rng, 8f, 14f), Range(rng, 30f, 45f));
        }
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * Mathf.PI * 2f + Range(rng, -0.25f, 0.25f);
            float r = Range(rng, 95f, 120f);
            var m = MeshObject(cone, "Mountain", hills, mountain);
            m.transform.position = new Vector3(Mathf.Cos(a) * r, GroundY - 1f, Mathf.Sin(a) * r);
            m.transform.localScale = new Vector3(Range(rng, 35f, 55f), Range(rng, 22f, 38f), Range(rng, 35f, 55f));
            m.transform.rotation = Quaternion.Euler(0, Range(rng, 0f, 360f), 0);
        }

        // --- Pine forest ---
        var trees = Group("Trees", root.transform);
        var placed = new List<Vector2>();
        int attempts = 0;
        while (placed.Count < TreeCount && attempts++ < 5000)
        {
            float a = Range(rng, 0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(Range(rng, TreeMinRadius * TreeMinRadius, TreeMaxRadius * TreeMaxRadius)); // even spread
            var p = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);

            if (BlocksAWindow(p)) continue;
            if (NearAlcove(p, 3.2f)) continue; // branches would poke through the alcove

            bool crowded = false;
            foreach (var q in placed)
                if ((q - p).sqrMagnitude < TreeSpacing * TreeSpacing) { crowded = true; break; }
            if (crowded) continue;

            placed.Add(p);
            BuildPine(trees, cone, new Vector3(p.x, GroundY, p.y), Range(rng, 0.8f, 1.7f),
                      Range(rng, 0f, 360f), rng.NextDouble() < 0.5 ? pineA : pineB, bark);
        }

        Mesh ico = GetIcoMesh();
        var bushDark = Mat("BushDark", new Color(0.11f, 0.23f, 0.11f));

        // --- Bushes: a few clustered right outside each window, plus more scattered around ---
        var bushes = Group("Bushes", root.transform);
        foreach (var w in Windows)
        {
            for (int i = 0; i < 3; i++)
            {
                var pos = new Vector3(w.x * Range(rng, 4.0f, 5.2f), GroundY, w.y + Range(rng, -1.6f, 1.6f));
                BuildBush(bushes, ico, pos, Range(rng, 0.45f, 0.75f), rng, rng.NextDouble() < 0.5 ? bush : bushDark);
            }
        }
        for (int i = 0; i < BushCount; i++)
        {
            Vector2 p = RandomOutside(rng, 4.5f, 28f);
            BuildBush(bushes, ico, new Vector3(p.x, GroundY, p.y), Range(rng, 0.4f, 0.9f), rng, rng.NextDouble() < 0.5 ? bush : bushDark);
        }

        // (The front doorway has a closed door, so nothing is placed outside it.)

        // --- Rocks scattered between the trees ---
        var rocks = Group("Rocks", root.transform);
        for (int i = 0; i < 25; i++)
        {
            Vector2 p = RandomOutside(rng, 5f, 30f);
            var rock = MeshObject(ico, "Rock", rocks, stone);
            float s = Range(rng, 0.2f, 0.6f);
            rock.transform.position = new Vector3(p.x, GroundY + s * 0.15f, p.y);
            rock.transform.localScale = new Vector3(s * Range(rng, 1.0f, 1.6f), s * Range(rng, 0.45f, 0.7f), s);
            rock.transform.rotation = Quaternion.Euler(Range(rng, -10f, 10f), Range(rng, 0f, 360f), Range(rng, -10f, 10f));
        }

        // --- Grass tufts and wildflowers, merged into a handful of big meshes ---
        BuildGrassAndFlowers(root.transform, ico, rng);

        // --- Fireflies drifting around the house ---
        BuildFireflies(root.transform);

        // Outdoor objects sit outside the room's light probes, so let them use the sky's ambient
        // light instead (otherwise they'd borrow the dim indoor probe lighting).
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // --- Fog: dusky haze that starts beyond the walls, so the room itself is untouched ---
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.42f, 0.33f, 0.34f);
        RenderSettings.fogStartDistance = 8f;
        RenderSettings.fogEndDistance = 110f;

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"Exterior built: {placed.Count} trees.");
    }

    static void BuildPine(Transform parent, Mesh cone, Vector3 pos, float s, float yaw, Material leaves, Material bark)
    {
        var tree = new GameObject("Pine");
        tree.transform.SetParent(parent, false);
        tree.transform.position = pos;
        tree.transform.rotation = Quaternion.Euler(0, yaw, 0);

        var trunk = Prim(PrimitiveType.Cylinder, "Trunk", tree.transform, bark);
        trunk.transform.localPosition = new Vector3(0, 0.6f * s, 0);
        trunk.transform.localScale = new Vector3(0.35f * s, 0.6f * s, 0.35f * s); // cylinder is 2 units tall

        // Three stacked, overlapping cones, each smaller than the one below
        float[] radius = { 1.7f, 1.3f, 0.9f };
        float[] height = { 2.2f, 1.9f, 1.6f };
        float y = 0.9f;
        for (int i = 0; i < 3; i++)
        {
            var tier = MeshObject(cone, "Leaves", tree.transform, leaves);
            tier.transform.localPosition = new Vector3(0, y * s, 0);
            tier.transform.localScale = new Vector3(radius[i] * s, height[i] * s, radius[i] * s);
            tier.transform.localRotation = Quaternion.Euler(0, i * 25f, 0); // offset the facets so tiers don't line up
            y += height[i] * 0.55f;
        }
    }

    static void BuildFireflies(Transform parent)
    {
        var go = new GameObject("Fireflies");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(0, 0.8f, 0);
        go.transform.rotation = Quaternion.Euler(90, 0, 0); // lay the emission circle flat on the ground

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true; // already full of fireflies when the game starts
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.45f), new Color(0.75f, 1f, 0.4f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var emission = ps.emission;
        emission.rateOverTime = 18f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 14f;
        shape.radiusThickness = 0.7f; // only emit from the outer 70% of the circle, i.e. outside the shop

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.25f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.3f;

        // Fade in, twinkle, fade out
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.3f, 0.4f),
                    new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
    }

    // A bush is 2-4 squashed, faceted blobs bunched together
    static void BuildBush(Transform parent, Mesh ico, Vector3 pos, float size, System.Random rng, Material mat)
    {
        var bush = new GameObject("Bush");
        bush.transform.SetParent(parent, false);
        bush.transform.position = pos;
        bush.transform.rotation = Quaternion.Euler(0, Range(rng, 0f, 360f), 0);

        int blobs = rng.Next(2, 5);
        for (int i = 0; i < blobs; i++)
        {
            var b = MeshObject(ico, "Blob", bush.transform, mat);
            float s = size * Range(rng, 0.6f, 1f);
            b.transform.localPosition = new Vector3(Range(rng, -0.5f, 0.5f) * size, s * 0.45f, Range(rng, -0.5f, 0.5f) * size);
            b.transform.localScale = new Vector3(s, s * Range(rng, 0.75f, 0.95f), s);
            b.transform.localRotation = Quaternion.Euler(Range(rng, 0f, 360f), Range(rng, 0f, 360f), 0);
        }
    }

    // Random point on the ground between two distances from the house, never inside the shop itself
    static Vector2 RandomOutside(System.Random rng, float minR, float maxR)
    {
        while (true)
        {
            float a = Range(rng, 0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(Range(rng, minR * minR, maxR * maxR)); // even spread over the area
            var p = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            if ((Mathf.Abs(p.x) > 3.8f || Mathf.Abs(p.y) > 3.8f) && !NearAlcove(p, 0.2f)) return p;
        }
    }

    // The storage alcove sticks out of the front-left wall (x -3.75..0.75, z -6.75..-3). Keep scenery out
    // of it: margin = extra clearance (trees need lots, because their branches are wide).
    static bool NearAlcove(Vector2 p, float margin) =>
        p.x > -3.75f - margin && p.x < 0.75f + margin && p.y > -6.75f - margin && p.y < -2.9f + margin;

    // Thousands of separate grass objects would mean thousands of draw calls (slow, especially in VR).
    // Instead every tuft's triangles are written into a few shared meshes: one per slice around the
    // house per material. Slices also let Unity skip drawing the grass behind you.
    static void BuildGrassAndFlowers(Transform parent, Mesh ico, System.Random rng)
    {
        var grassGroup = Group("Grass", parent);
        var bladeA = Mat("GrassBlade", new Color(0.20f, 0.33f, 0.13f));
        var bladeB = Mat("GrassBladeLight", new Color(0.27f, 0.40f, 0.16f));

        var builders = new Dictionary<(int sector, int mat), MeshBuilder>();
        MeshBuilder For(Vector2 p, int m)
        {
            int sector = Mathf.FloorToInt((Mathf.Atan2(p.y, p.x) + Mathf.PI) / (Mathf.PI * 2f) * GrassSectors) % GrassSectors;
            if (!builders.TryGetValue((sector, m), out var b)) builders[(sector, m)] = b = new MeshBuilder();
            return b;
        }

        for (int i = 0; i < GrassNear + GrassFar; i++)
        {
            Vector2 p = i < GrassNear ? RandomOutside(rng, 3.8f, 12f) : RandomOutside(rng, 12f, 30f);
            AddTuft(For(p, rng.Next(2)), new Vector3(p.x, GroundY, p.y), rng);
        }

        for (int s = 0; s < GrassSectors; s++)
            for (int m = 0; m < 2; m++)
                if (builders.TryGetValue((s, m), out var b))
                {
                    var mesh = b.Save($"Grass_{s}_{m}", flatUpNormals: true);
                    var go = MeshObject(mesh, $"Grass {s}-{m}", grassGroup, m == 0 ? bladeA : bladeB);
                    go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

        // Wildflowers: tiny faceted blobs poking up out of the grass, one merged mesh per color
        var flowerColors = new[]
        {
            Mat("FlowerYellow", new Color(1.0f, 0.85f, 0.35f)),
            Mat("FlowerLavender", new Color(0.75f, 0.65f, 1.0f)),
            Mat("FlowerPink", new Color(1.0f, 0.55f, 0.70f)),
        };
        var flowerBuilders = new MeshBuilder[flowerColors.Length];
        for (int c = 0; c < flowerBuilders.Length; c++) flowerBuilders[c] = new MeshBuilder();
        for (int i = 0; i < FlowerCount; i++)
        {
            Vector2 p = RandomOutside(rng, 3.9f, 14f);
            float s = Range(rng, 0.025f, 0.045f);
            var m = Matrix4x4.TRS(new Vector3(p.x, GroundY + Range(rng, 0.10f, 0.22f), p.y),
                                  Quaternion.Euler(Range(rng, 0f, 360f), Range(rng, 0f, 360f), 0), Vector3.one * s);
            flowerBuilders[rng.Next(flowerBuilders.Length)].AddMesh(ico, m);
        }
        for (int c = 0; c < flowerBuilders.Length; c++)
        {
            var mesh = flowerBuilders[c].Save($"Flowers_{c}", flatUpNormals: false);
            var go = MeshObject(mesh, $"Flowers {c}", grassGroup, flowerColors[c]);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // One tuft = several thin triangle blades fanned out and leaning a little
    static void AddTuft(MeshBuilder b, Vector3 center, System.Random rng)
    {
        int blades = rng.Next(4, 7);
        float tuftHeight = Range(rng, 0.12f, 0.32f);
        for (int i = 0; i < blades; i++)
        {
            float yaw = Range(rng, 0f, Mathf.PI * 2f);
            var dir = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));       // which way this blade leans
            var side = new Vector3(-dir.z, 0, dir.x);                       // across the blade
            var basePos = center + dir * Range(rng, 0f, 0.05f);
            float h = tuftHeight * Range(rng, 0.7f, 1.1f);
            float w = Range(rng, 0.012f, 0.022f);

            Vector3 left = basePos - side * w, right = basePos + side * w;
            Vector3 tip = basePos + dir * h * Range(rng, 0.15f, 0.45f) + Vector3.up * h;
            b.AddDoubleSidedTriangle(left, tip, right);
        }
    }

    // Collects triangles from many objects into one mesh
    class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        // Blades are paper-thin, so add a back face too or they'd vanish when seen from behind
        public void AddDoubleSidedTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
        }

        public void AddMesh(Mesh mesh, Matrix4x4 m)
        {
            int start = verts.Count;
            foreach (var v in mesh.vertices) verts.Add(m.MultiplyPoint3x4(v));
            foreach (var t in mesh.triangles) tris.Add(start + t);
        }

        public Mesh Save(string name, bool flatUpNormals)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; // allow more than 65k vertices
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            if (flatUpNormals)
            {
                // Point every grass normal straight up: blades then light like the ground they grow from,
                // instead of flickering light/dark depending on which way each one faces
                var normals = new Vector3[verts.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.normals = normals;
            }
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Directory.CreateDirectory(GeneratedFolder);
            AssetDatabase.CreateAsset(mesh, $"{GeneratedFolder}/{name}.asset"); // replaces the old one on rebuild
            return mesh;
        }
    }

    // A 20-sided low-poly ball (icosahedron) with flat faces, radius 1. Used for bushes, rocks, flowers.
    static Mesh GetIcoMesh()
    {
        Directory.CreateDirectory(GeneratedFolder);
        string path = $"{GeneratedFolder}/LowPolyIco.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        float t = (1f + Mathf.Sqrt(5f)) / 2f; // golden ratio: gives the 12 corner points of an icosahedron
        var p = new[]
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        int[] faces =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        };

        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = p[faces[i]].normalized, b = p[faces[i + 1]].normalized, c = p[faces[i + 2]].normalized;
            // Make sure each face winds so its front points outward (Unity draws clockwise faces)
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0) { var tmp = b; b = c; c = tmp; }
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); // separate vertices per face = flat shading
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }

        var mesh = new Mesh { name = "LowPolyIco" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Window centers on the side walls (x = wall side, y = z position along that wall)
    static readonly Vector2[] Windows = { new Vector2(-1, -1.5f), new Vector2(-1, 1.5f), new Vector2(1, 1.5f) };

    // Keep a clear view out of each window: no trees in a 5m-wide lane for the first 14m
    static bool BlocksAWindow(Vector2 p)
    {
        foreach (var w in Windows)
            if (Mathf.Sign(p.x) == w.x && Mathf.Abs(p.x) < 14f && Mathf.Abs(p.y - w.y) < 2.5f)
                return true;
        return false;
    }

    // ---------- helpers ----------

    static Transform Group(string name, Transform parent)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        return g.transform;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        Object.DestroyImmediate(go.GetComponent<Collider>()); // scenery: nothing to bump into out there
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static GameObject MeshObject(Mesh mesh, string name, Transform parent, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    static Material Mat(string name, Color color)
    {
        Directory.CreateDirectory(MaterialFolder);
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // A low-poly cone (base radius 1 at y=0, tip at y=1), saved as an asset so the scene can reference it.
    // Each face gets its own vertices, which gives the flat-shaded faceted look of the KayKit models.
    static Mesh GetConeMesh()
    {
        Directory.CreateDirectory(GeneratedFolder);
        string path = $"{GeneratedFolder}/LowPolyCone.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        const int sides = 7;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        Vector3 tip = Vector3.up;
        for (int i = 0; i < sides; i++)
        {
            float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
            Vector3 p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));

            int s = verts.Count; // side face
            verts.Add(p0); verts.Add(tip); verts.Add(p1);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);

            int b = verts.Count; // bottom face
            verts.Add(Vector3.zero); verts.Add(p0); verts.Add(p1);
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
        }

        var mesh = new Mesh { name = "LowPolyCone" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }
}
