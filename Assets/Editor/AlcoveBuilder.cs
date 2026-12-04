using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: opens the front-left wall of the shop into a 3m x 3m storage nook, built from the
// same KayKit pieces as the rest of the shop, with collisions, lighting, spawn area and furniture.
//   Tools > Arcane > Build Alcove   (safe to re-run: it replaces what it built before)
//
// Layout: the shop's interior is x -3..3, z -3..3 (plaster at about +-3.14). The alcove is the box
// x -3..0, z -6..-3, opening into the shop where the front-left wall piece used to be.
public static class AlcoveBuilder
{
    const string KK = "Assets/ThirdParty/KayKit/";
    static StaticEditorFlags staticFlags;

    [MenuItem("Tools/Arcane/Build Alcove")]
    public static void Build()
    {
        var shop = GameObject.Find("Shop").transform;
        var shell = shop.Find("Shell");
        var room = GameObject.Find("Room").transform;
        staticFlags = GameObjectUtility.GetStaticEditorFlags(shell.Find("Post").gameObject);

        // --- Clean up an earlier run ---
        var old = shop.Find("Alcove");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var toRemove = new List<GameObject>();
        foreach (Transform t in room) if (t.name.StartsWith("Alcove ")) toRemove.Add(t.gameObject);
        var oldArea = GameObject.Find("SpawnAreas/Area_Alcove");
        if (oldArea != null) toRemove.Add(oldArea);
        foreach (var g in toRemove) Undo.DestroyObjectImmediate(g);

        var root = new GameObject("Alcove").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Alcove");
        root.SetParent(shop, false);

        // --- 1. Open the wall: hide (not delete) the front-left wall piece ---
        foreach (Transform t in shell)
            if (t.name == "wall" && (t.position - new Vector3(-1.5f, 0, -3.325f)).sqrMagnitude < 0.01f)
            {
                Undo.RecordObject(t.gameObject, "Open wall");
                t.gameObject.SetActive(false);
            }

        // --- 2. Floor, ceiling and three walls (same pieces, scale and offsets as the shop) ---
        var shellRoot = new GameObject("Shell").transform;
        shellRoot.SetParent(root, false);
        Model(KK + "Dungeon/floor_wood_large.fbx", shellRoot, new Vector3(-1.5f, -0.034f, -4.5f), 0, 0.75f);
        Model(KK + "Dungeon/floor_wood_large_dark.fbx", shellRoot, new Vector3(-1.5f, 3.034f, -4.5f), 0, 0.75f);
        // A wall's plaster sits 0.185m in from its center, so each wall is placed to put plaster on the edge
        Model(KK + "Dungeon/wall.fbx", shellRoot, new Vector3(-1.5f, 0, -6.185f), 180, 0.75f);   // back, faces the shop
        Model(KK + "Dungeon/wall.fbx", shellRoot, new Vector3(-3.325f, 0, -4.5f), 90, 0.75f);   // left side
        Model(KK + "Dungeon/wall.fbx", shellRoot, new Vector3(0.185f, 0, -4.5f), 270, 0.75f);   // right side

        // Wooden posts, corner fills and beams: copies of the shop's own pieces, so they match exactly
        Copy(shell.Find("Post"), shellRoot, new Vector3(-2.84f, 1.5f, -5.84f));
        Copy(shell.Find("Post"), shellRoot, new Vector3(-0.16f, 1.5f, -5.84f));
        Copy(shell.Find("Post"), shellRoot, new Vector3(-0.11f, 1.5f, -3.0f));     // frames the opening
        Copy(shell.Find("CornerFill"), shellRoot, new Vector3(-3.375f, 1.555f, -6.375f));
        Copy(shell.Find("CornerFill"), shellRoot, new Vector3(0.375f, 1.555f, -6.375f));
        Copy(shell.Find("CornerFill"), shellRoot, new Vector3(0.375f, 1.555f, -3.375f));  // seam by the doorway
        Copy(shell.Find("Beam"), shellRoot, new Vector3(-1.5f, 2.9f, -3.0f)).localScale = new Vector3(3f, 0.18f, 0.22f);
        Copy(shell.Find("Beam"), shellRoot, new Vector3(-1.5f, 2.9f, -4.5f)).localScale = new Vector3(3f, 0.18f, 0.22f);
        Copy(shell.Find("FloorUnderlay"), shellRoot, new Vector3(-1.5f, -0.06f, -4.75f)).localScale = new Vector3(4.5f, 0.1f, 3.9f);
        Copy(shell.Find("CeilingOverlay"), shellRoot, new Vector3(-1.5f, 3.07f, -4.75f)).localScale = new Vector3(4.5f, 0.1f, 3.9f);

        // --- 3. Furniture: a cozy storage nook ---
        var props = new GameObject("Props").transform;
        props.SetParent(root, false);

        var crates = GameObject.Find("Shop/Props/crates_stacked");
        if (crates != null)
        {
            Undo.RecordObject(crates.transform, "Move crates");
            crates.transform.SetPositionAndRotation(new Vector3(-2.35f, 0, -5.25f), Quaternion.identity); // back-left corner
        }
        Model(KK + "Dungeon/chest.fbx", props, new Vector3(-0.7f, 0, -5.5f), 0, 0.6f);
        Model(KK + "Dungeon/barrel_large.fbx", props, new Vector3(-0.45f, 0, -3.75f), 30, 0.6f);
        Model(KK + "Furniture/rug_oval_A.fbx", props, new Vector3(-1.5f, 0.003f, -4.4f), 90, 0.6f);

        // Two plank shelves on the back wall, above the chest
        const float S = 0.82f;
        foreach (var top in new[] { 1.25f, 1.78f })
            Model(KK + "Dungeon/shelf_large.fbx", props, new Vector3(-1.0f, top - 0.10f * S, -6.0f), 0, S);
        Model(KK + "Furniture/book_set.fbx", props, new Vector3(-1.55f, 1.25f, -5.8f), 0, 0.45f);
        Model(KK + "Dungeon/bottle_A_green.fbx", props, new Vector3(-0.95f, 1.25f, -5.8f), 0, 0.3f);
        Model(KK + "Dungeon/candle_lit.fbx", props, new Vector3(-0.5f, 1.25f, -5.8f), 0, 0.3f);
        Model(KK + "Dungeon/plate_stack.fbx", props, new Vector3(-1.5f, 1.78f, -5.8f), 0, 0.4f);
        Model(KK + "Dungeon/bottle_B_green.fbx", props, new Vector3(-1.0f, 1.78f, -5.8f), 20, 0.3f);
        Model(KK + "Dungeon/box_small.fbx", props, new Vector3(-0.45f, 1.78f, -5.8f), -15, 0.35f);

        // A candle shelf on the left wall, with lit flames (same wick spots as the shop's candle shelves)
        var candleShelf = Model(KK + "Dungeon/shelf_small_candles.fbx", props, new Vector3(-3.14f, 1.6f, -4.6f), 90, 0.6f);
        foreach (var tip in new[] { new Vector3(0.115f, 0.416f, -0.096f), new Vector3(0.115f, 0.332f, 0.054f), new Vector3(0.217f, 0.251f, -0.054f) })
            Flame(candleShelf, candleShelf.position + tip);

        // Hanging lantern: a copy of the shop's, with its flame and (baked) light
        foreach (Transform t in GameObject.Find("Shop/Props").transform)
            if (Mathf.Abs(t.position.x + 1.3f) < 0.01f && (t.name == "lantern_hanging" || t.name == "Lantern Flame" || t.name == "Lantern Light"))
                Copy(t, props, t.position + new Vector3(-0.2f, 0f, -4.5f));

        // A warm light by the candle shelf, matching the shop's wall-candle lights
        var wallLight = GameObject.Find("Shop/Props/Left Wall Candles");
        if (wallLight != null) Copy(wallLight.transform, props, new Vector3(-2.54f, 1.65f, -4.6f)).name = "Alcove Candles";

        // --- 4. Make everything solid and part of the baked lighting ---
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.GetComponentInParent<CandleFlame>() != null) continue;
            GameObjectUtility.SetStaticEditorFlags(mf.gameObject, staticFlags);
            if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null)
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        // --- 5. Invisible boundary walls (the "Room" boxes): open the front, wall in the alcove ---
        var front = room.Find("Wall_Front");
        if (front != null)
        {
            Undo.RecordObject(front, "Open front collider");
            // Was x -4.14..4.14; now only the doorway half, x 0..4.14
            front.position = new Vector3(2.07f, front.position.y, front.position.z);
            front.localScale = new Vector3(4.14f, front.localScale.y, front.localScale.z);
        }
        Box(room, "Alcove Wall Back", new Vector3(-1.5f, 1.5f, -6.5f), new Vector3(5f, 3f, 1f));
        Box(room, "Alcove Wall Left", new Vector3(-3.64f, 1.5f, -4.5f), new Vector3(1f, 3f, 4f));
        Box(room, "Alcove Wall Right", new Vector3(0.5f, 1.5f, -4.57f), new Vector3(1f, 3f, 3.14f));
        Box(room, "Alcove Ceiling", new Vector3(-1.5f, 3.5f, -4.5f), new Vector3(4f, 1f, 4f));

        // --- 6. Bottles in the alcove count as "inside the shop" (no respawning) ---
        var playArea = Object.FindFirstObjectByType<PlayArea>();
        if (playArea != null)
        {
            Undo.RecordObject(playArea, "Alcove play area");
            playArea.extraAreas = new[] { new Bounds(new Vector3(-1.57f, 1.25f, -4.55f), new Vector3(3.14f, 3.5f, 3.3f)) };
        }

        // --- 7. Some potions can spawn in the alcove too, so it's worth exploring ---
        var spawnAreas = GameObject.Find("SpawnAreas");
        if (spawnAreas != null)
        {
            var area = new GameObject("Area_Alcove");
            Undo.RegisterCreatedObjectUndo(area, "Alcove spawn area");
            area.transform.SetParent(spawnAreas.transform, false);
            area.transform.position = new Vector3(-1.4f, 0.51f, -4.3f);
            var bc = area.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.6f, 0.5f, 1.4f);
        }

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log("Alcove built. Re-bake lighting to light it.");
    }

    // ---------- helpers ----------

    static Transform Model(string path, Transform parent, Vector3 pos, float yaw, float scale)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) { Debug.LogWarning("Alcove: missing " + path); return new GameObject("missing").transform; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = Vector3.one * scale;
        return go.transform;
    }

    static Transform Copy(Transform source, Transform parent, Vector3 pos)
    {
        var go = Object.Instantiate(source.gameObject, parent);
        go.name = source.name;
        go.transform.position = pos;
        go.transform.rotation = source.rotation;
        go.SetActive(true);
        return go.transform;
    }

    static void Box(Transform room, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(room, true);
        go.transform.position = center;
        go.transform.localScale = size;
        go.AddComponent<BoxCollider>(); // unit box scaled to the size
    }

    // Copies one of the shop's existing candle flames (outer flame, core and glow) onto a wick tip
    static void Flame(Transform parent, Vector3 tip)
    {
        var existing = Object.FindFirstObjectByType<CandleFlame>();
        if (existing == null) return;
        var f = Object.Instantiate(existing.gameObject, parent);
        f.name = "Candle Flame";
        f.transform.position = tip;
        f.transform.rotation = Quaternion.identity;
    }
}
