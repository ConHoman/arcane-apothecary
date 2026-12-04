using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: builds the golden potion's bonus stand in the middle of the table: a little
// wooden stand with a velvet cushion, a snap slot that only accepts the golden potion, and a gold
// "?" floating above it.
//   Tools > Arcane > Build Bonus Pedestal   (re-running replaces the old one)
public static class PedestalBuilder
{
    const string GoldTag = "GoldPotion";

    [MenuItem("Tools/Arcane/Build Bonus Pedestal")]
    public static void Build()
    {
        var old = GameObject.Find("Bonus Pedestal");
        if (old != null) Undo.DestroyObjectImmediate(old);

        // --- A tag just for the golden potion, so the stand accepts it and nothing else ---
        AddTag(GoldTag);
        const string goldPath = "Assets/Prefabs/Bottle (Gold).prefab";
        var goldRoot = PrefabUtility.LoadPrefabContents(goldPath);
        goldRoot.tag = GoldTag;
        PrefabUtility.SaveAsPrefabAsset(goldRoot, goldPath);
        PrefabUtility.UnloadPrefabContents(goldRoot);

        // --- Find the table top in the middle of the shop ---
        float top = 0.8f;
        if (Physics.Raycast(new Vector3(0, 2f, 0), Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) top = hit.point.y;

        var root = new GameObject("Bonus Pedestal");
        Undo.RegisterCreatedObjectUndo(root, "Bonus Pedestal");
        root.transform.position = new Vector3(0, top, 0);

        // --- Stand: wooden base + velvet cushion, faceted like everything else ---
        var wood = Mat("Assets/Materials/Shop/PedestalWood.mat", new Color(0.55f, 0.34f, 0.18f));
        var velvet = Mat("Assets/Materials/Shop/Velvet.mat", new Color(0.62f, 0.26f, 0.72f));
        var baseMesh = PotionBuilder.SaveMesh(WithLightmapUVs(PotionBuilder.Lathe(PotionBuilder.V(
            0.095f,0, 0.100f,0.012f, 0.090f,0.030f, 0.070f,0.035f, 0.065f,0.050f), 8, 0f)), "Pedestal_Base");
        var cushionMesh = PotionBuilder.SaveMesh(WithLightmapUVs(PotionBuilder.Lathe(PotionBuilder.V(
            0.060f,0.050f, 0.072f,0.060f, 0.070f,0.075f, 0.050f,0.085f, 0.001f,0.086f), 8, 22.5f)), "Pedestal_Cushion");
        Part(root.transform, "Base", baseMesh, wood);
        Part(root.transform, "Cushion", cushionMesh, velvet);
        const float cushionTop = 0.086f;

        // --- Snap slot: a copy of a shelf slot (keeps all its socket settings), golden potion only ---
        var shelfSlot = Object.FindFirstObjectByType<PotionSlot>();
        var slotGo = Object.Instantiate(shelfSlot.gameObject, root.transform);
        slotGo.name = "Slot";
        // Same height above the surface as on the shelves, so the bottle stands on the cushion
        slotGo.transform.localPosition = new Vector3(0, cushionTop + 0.155f, 0);
        slotGo.transform.localRotation = Quaternion.identity;
        var slot = slotGo.GetComponent<PotionSlot>();
        slot.acceptedTag = GoldTag;
        slot.isBonus = true;

        // --- The floating "?" ---
        var mark = new GameObject("Question Mark");
        mark.transform.SetParent(root.transform, false);
        mark.transform.localPosition = new Vector3(0, 0.5f, 0);
        var tmp = mark.AddComponent<TextMeshPro>();
        var hud = Object.FindFirstObjectByType<GameManager>();
        if (hud != null && hud.progressText != null) tmp.font = hud.progressText.font;
        tmp.text = "?";
        tmp.fontSize = 3f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.82f, 0.3f);
        tmp.outlineWidth = 0.15f;
        tmp.outlineColor = new Color32(90, 50, 10, 255);
        tmp.rectTransform.sizeDelta = new Vector2(0.3f, 0.3f);

        var additive = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Shop/FireAdditive.mat");
        var glow = Particles(mark.transform, "Glow", additive, loop: true);
        var gm = glow.main;
        gm.startSize = 0.22f; gm.startLifetime = 100000f; gm.startSpeed = 0f; gm.maxParticles = 1;
        gm.startColor = new Color(1f, 0.75f, 0.25f, 0.35f);
        gm.simulationSpace = ParticleSystemSimulationSpace.Local;
        var ge = glow.emission; ge.rateOverTime = 0f; ge.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var gs = glow.shape; gs.enabled = false;

        // --- Celebration burst ---
        var burst = Particles(root.transform, "Celebrate", additive, loop: false);
        burst.transform.localPosition = new Vector3(0, 0.25f, 0);
        var bm = burst.main;
        bm.duration = 0.5f; bm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        bm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f); bm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        bm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 0.8f));
        bm.gravityModifier = 0.25f; bm.maxParticles = 150;
        var be = burst.emission; be.rateOverTime = 0f; be.SetBursts(new[] { new ParticleSystem.Burst(0f, 120) });
        var bs = burst.shape; bs.shapeType = ParticleSystemShapeType.Sphere; bs.radius = 0.08f;

        var ped = root.AddComponent<BonusPedestal>();
        ped.slot = slot;
        ped.questionMark = mark.transform;
        ped.celebrate = burst;
        ped.returnedSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/win_chime.wav");
        ped.fairy = Object.FindFirstObjectByType<FairyGuide>(FindObjectsInactive.Include);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Bonus pedestal built.");
    }

    // Baked lighting is stored in a texture (a lightmap), and each surface needs its own patch of it.
    // "Lightmap UVs" say where each triangle's patch is; without them the bake has nowhere to put
    // the light and the object comes out dark. Unity can lay them out automatically.
    static Mesh WithLightmapUVs(Mesh mesh)
    {
        Unwrapping.GenerateSecondaryUVSet(mesh);
        return mesh;
    }

    static void AddTag(string tag)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tagManager.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tagManager.ApplyModifiedProperties();
    }

    static void Part(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh; // potions can rest on it
        // It never moves, so let it be part of the baked lighting like the rest of the shop
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(GameObject.Find("Shop/Shell/Post")));
    }

    static ParticleSystem Particles(Transform parent, string name, Material mat, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = loop;
        main.playOnAwake = loop;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    static Material Mat(string path, Color color)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
