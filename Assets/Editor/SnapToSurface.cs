using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Editor-only tool (lives in an "Editor" folder, so it's never built into the game).
// Adds two menu commands that slide the selected objects until they touch the nearest surface:
//   Tools > Arcane > Snap Selected Down      (Ctrl+Shift+D) - drop onto the floor / table / cabinet below
//   Tools > Arcane > Snap Selected To Wall   (Ctrl+Shift+W) - push backwards until flush with the wall behind
//
// Many models have no colliders, and the ones that do often use rough boxes (plus the room has
// invisible graybox walls). So this tool temporarily adds MeshColliders (exact visible shape) to
// everything in the scene, fires a grid of rays from the selected object, only counts hits on those
// exact shapes, moves the object, then removes the temporary colliders.
public static class SnapToSurface
{
    const int Grid = 5;              // 5x5 rays across the object's footprint
    const float StartBack = 0.03f;   // start rays 3cm inside the object, to catch surfaces it already touches
    const float MaxDistance = 3f;    // don't snap to anything farther than 3m away
    const float Sink = 0.001f;       // sink 1mm into the surface so there's no visible hairline gap

    [MenuItem("Tools/Arcane/Snap Selected Down %#d")]
    static void SnapDown() => Run(t => Vector3.down);

    [MenuItem("Tools/Arcane/Snap Selected To Wall %#w")]
    static void SnapToWall() => Run(t => SnapToAxis(-t.forward)); // "behind" = opposite of where it faces

    [MenuItem("Tools/Arcane/Snap Selected Down %#d", true)]
    [MenuItem("Tools/Arcane/Snap Selected To Wall %#w", true)]
    static bool HasSelection() => Selection.transforms.Length > 0;

    // Only hits on these count. Existing colliders are often simplified boxes (or invisible
    // graybox walls), so snapping to them would leave a gap between the visible meshes.
    static HashSet<Collider> visibleShapes;

    static void Run(System.Func<Transform, Vector3> directionFor)
    {
        var temp = AddTemporaryColliders();
        visibleShapes = new HashSet<Collider>(temp);
        try
        {
            Physics.SyncTransforms(); // make the physics world aware of the new colliders
            foreach (var t in Selection.transforms)
                Snap(t, directionFor(t));
        }
        finally
        {
            foreach (var c in temp)
                if (c != null) Object.DestroyImmediate(c);
            visibleShapes = null;
        }
    }

    static List<Collider> AddTemporaryColliders()
    {
        var added = new List<Collider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null) continue;
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled) continue;

            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.hideFlags = HideFlags.HideAndDontSave; // never saved into the scene
            mc.sharedMesh = mf.sharedMesh;
            added.Add(mc);
        }
        return added;
    }

    static void Snap(Transform obj, Vector3 dir)
    {
        if (!TryGetBounds(obj, out Bounds b))
        {
            Debug.LogWarning($"Snap: '{obj.name}' has no visible mesh, skipped.", obj);
            return;
        }

        // Pick the two axes perpendicular to the movement, to lay out the ray grid
        int axis = dir.x != 0 ? 0 : dir.y != 0 ? 1 : 2;
        int u = (axis + 1) % 3, v = (axis + 2) % 3;

        // The face of the box that leads the movement (e.g. the bottom when moving down)
        Vector3 face = b.center + Vector3.Scale(dir, b.extents);

        // For each ray, find the nearest visible surface it hits
        var gaps = new List<(float gap, string name)>();
        for (int i = 0; i < Grid; i++)
        for (int j = 0; j < Grid; j++)
        {
            Vector3 p = face;
            p[u] = Mathf.Lerp(b.min[u], b.max[u], (i + 0.5f) / Grid);
            p[v] = Mathf.Lerp(b.min[v], b.max[v], (j + 0.5f) / Grid);
            Vector3 origin = p - dir * StartBack;

            float nearest = float.PositiveInfinity;
            string nearestName = null;
            foreach (var hit in Physics.RaycastAll(origin, dir, MaxDistance + StartBack, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!visibleShapes.Contains(hit.collider)) continue; // only real, visible geometry
                if (hit.transform.IsChildOf(obj)) continue;          // ignore ourselves
                float gap = hit.distance - StartBack;
                if (gap < nearest) { nearest = gap; nearestName = hit.transform.name; }
            }
            if (nearestName != null) gaps.Add((nearest, nearestName));
        }

        float best = float.PositiveInfinity;
        string hitName = null;

        if (dir == Vector3.down)
        {
            // Dropping: stop at the first thing we'd land on
            foreach (var g in gaps)
                if (g.gap < best) { best = g.gap; hitName = g.name; }
        }
        else
        {
            // Walls: bumps like stone bricks stick out, so use the most common distance
            // (the flat plaster) rather than the closest one (a brick tip)
            var counts = new Dictionary<int, int>();
            foreach (var g in gaps)
            {
                int cm = Mathf.RoundToInt(g.gap * 100f);
                counts[cm] = counts.TryGetValue(cm, out int n) ? n + 1 : 1;
            }
            int bestCm = 0, bestCount = 0;
            foreach (var kv in counts)
                if (kv.Value > bestCount || (kv.Value == bestCount && kv.Key > bestCm)) { bestCm = kv.Key; bestCount = kv.Value; }

            foreach (var g in gaps)
                if (Mathf.RoundToInt(g.gap * 100f) == bestCm && g.gap < best) { best = g.gap; hitName = g.name; }
        }

        if (hitName == null)
        {
            Debug.LogWarning($"Snap: nothing found {DirName(dir)} '{obj.name}'.", obj);
            return;
        }

        Undo.RecordObject(obj, "Snap To Surface"); // makes Ctrl+Z work
        obj.position += dir * (best + Sink);
        Debug.Log($"Snap: moved '{obj.name}' {best * 100f:F1} cm {DirName(dir)} onto '{hitName}'.", obj);
    }

    // Combine the bounds of every visible mesh in this object and its children
    static bool TryGetBounds(Transform obj, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var r in obj.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    // Round a direction to the nearest world axis (walls here are all axis-aligned)
    static Vector3 SnapToAxis(Vector3 d)
    {
        Vector3 a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
        if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(d.x), 0, 0);
        if (a.y >= a.z) return new Vector3(0, Mathf.Sign(d.y), 0);
        return new Vector3(0, 0, Mathf.Sign(d.z));
    }

    static string DirName(Vector3 d) => d == Vector3.down ? "down" : "toward the wall";
}
