using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only tool: mounts the best-times chalkboard on the right-hand wall, between the picture frame
// and the candle shelf, above the purple potion shelf.
//   Tools > Arcane > Build Chalkboard   (re-running replaces the old one)
//
// Built in the board's own local space: x = across (viewer's right), y = up, z = into the wall.
public static class ChalkboardBuilder
{
    [MenuItem("Tools/Arcane/Build Chalkboard")]
    public static void Build()
    {
        var old = GameObject.Find("Best Times Chalkboard");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("Best Times Chalkboard");
        Undo.RegisterCreatedObjectUndo(root, "Chalkboard");
        root.transform.position = new Vector3(2.93f, 1.62f, -0.87f);
        root.transform.rotation = Quaternion.LookRotation(Vector3.right); // facing into the room

        var slate = Mat("ChalkSlate", new Color(0.13f, 0.17f, 0.15f), lit: true);
        var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Shop/PedestalWood.mat");
        var chalkMat = Mat("Chalk", new Color(0.93f, 0.93f, 0.88f), lit: false);
        var starMat = Mat("ChalkStar", new Color(1f, 0.88f, 0.5f), lit: false);
        var flags = GameObjectUtility.GetStaticEditorFlags(GameObject.Find("Shop/Shell/Post"));

        // Board, frame and ledge (cubes have lightmap UVs, so they can join the baked lighting)
        Cube(root.transform, "Slate", slate, new Vector3(0, 0, 0), new Vector3(0.80f, 0.60f, 0.02f), flags);
        Cube(root.transform, "Frame Top", wood, new Vector3(0, 0.315f, -0.005f), new Vector3(0.88f, 0.04f, 0.035f), flags);
        Cube(root.transform, "Frame Bottom", wood, new Vector3(0, -0.315f, -0.005f), new Vector3(0.88f, 0.04f, 0.035f), flags);
        // Side bars fit BETWEEN the top and bottom bars (no overlap), and sit a hair further back, so
        // no two faces share the exact same depth (which makes them flicker / "z-fight")
        Cube(root.transform, "Frame Left", wood, new Vector3(-0.42f, 0, -0.004f), new Vector3(0.04f, 0.59f, 0.033f), flags);
        Cube(root.transform, "Frame Right", wood, new Vector3(0.42f, 0, -0.004f), new Vector3(0.04f, 0.59f, 0.033f), flags);
        Cube(root.transform, "Chalk Ledge", wood, new Vector3(0, -0.35f, -0.035f), new Vector3(0.70f, 0.015f, 0.06f), flags);
        var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stick.name = "Chalk Stick";
        Object.DestroyImmediate(stick.GetComponent<Collider>());
        stick.transform.SetParent(root.transform, false);
        stick.transform.localPosition = new Vector3(0.18f, -0.333f, -0.045f);
        stick.transform.localRotation = Quaternion.Euler(0, 0, 90);
        stick.transform.localScale = new Vector3(0.012f, 0.03f, 0.012f);
        stick.GetComponent<Renderer>().sharedMaterial = chalkMat;

        // Writing
        var font = Object.FindFirstObjectByType<GameManager>()?.progressText?.font;
        Text(root.transform, "Title", "BEST TIMES", font, 0.95f, new Vector3(0, 0.21f, -0.012f), new Vector2(0.7f, 0.1f), TextAlignmentOptions.Center);
        Cube(root.transform, "Underline", chalkMat, new Vector3(0, 0.165f, -0.012f), new Vector3(0.42f, 0.005f, 0.002f), 0);

        var starMesh = StarMesh();
        var lines = new List<TMP_Text>();
        var stars = new List<GameObject>();
        for (int i = 0; i < BestTimes.Count; i++)
        {
            float y = 0.105f - i * 0.08f;
            lines.Add(Text(root.transform, $"Line {i + 1}", $"{i + 1}.  -:--", font, 0.8f,
                           new Vector3(-0.04f, y, -0.012f), new Vector2(0.5f, 0.08f), TextAlignmentOptions.Left));
            var star = new GameObject($"Star {i + 1}");
            star.transform.SetParent(root.transform, false);
            star.transform.localPosition = new Vector3(0.24f, y, -0.013f);
            star.transform.localScale = Vector3.one * 0.028f;
            star.AddComponent<MeshFilter>().sharedMesh = starMesh;
            star.AddComponent<MeshRenderer>().sharedMaterial = starMat;
            stars.Add(star);
        }

        var board = root.AddComponent<Chalkboard>();
        board.lines = lines.ToArray();
        board.stars = stars.ToArray();

        var gm = Object.FindFirstObjectByType<GameManager>();
        if (gm != null) { Undo.RecordObject(gm, "Chalkboard"); gm.chalkboard = board; }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Chalkboard built. Re-bake lighting so it picks up the candlelight.");
    }

    static void Cube(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale, StaticEditorFlags flags)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, flags);
    }

    static TMP_Text Text(Transform parent, string name, string text, TMP_FontAsset font, float size, Vector3 pos, Vector2 box, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var tmp = go.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = new Color(0.93f, 0.93f, 0.88f);
        tmp.characterSpacing = 4f;  // a little airier, more hand-written
        tmp.rectTransform.sizeDelta = box;
        return tmp;
    }

    // A flat five-pointed star (radius 1), drawn from both sides
    static Mesh StarMesh()
    {
        const string path = "Assets/Models/Generated/ChalkStar.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var verts = new List<Vector3> { Vector3.zero };
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? 1f : 0.42f;
            verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
        }
        var tris = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % 10;
            tris.AddRange(new[] { 0, a, b, 0, b, a }); // both windings = visible from both sides
        }
        var mesh = new Mesh { name = "ChalkStar" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Material Mat(string name, Color color, bool lit)
    {
        string path = $"Assets/Materials/Shop/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        if (lit) mat.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
