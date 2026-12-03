using System.Collections.Generic;
using UnityEngine;

// Brings the cauldron to life: a rippling brew surface, a pulsing glow, a flickering fire, and if a
// potion gets tossed in, a big BLORP, a puff of smoke in that potion's color, and the cauldron spits it
// back out. Built by Tools > Arcane > Build Cauldron.
public class Cauldron : MonoBehaviour
{
    [Header("Brew")]
    public MeshFilter brewSurface;
    [Tooltip("How tall the ripples are (meters).")]
    public float rippleHeight = 0.012f;
    public float rippleSpeed = 1.6f;
    [Tooltip("How much the brew's glow pulses (0 = steady).")]
    [Range(0, 1)] public float glowPulse = 0.2f;

    [Header("Fire")]
    public Light fireLight;
    public float fireIntensity = 1.2f;

    [Header("Toss a potion in")]
    public ParticleSystem splash;
    public ParticleSystem smokePuff;
    public AudioSource splashAudio;
    public AudioClip splashSound;
    public FairyGuide fairy;
    public string[] fairyLines =
    {
        "Hey! That's not soup!",
        "Bleh! The cauldron spat it out!",
        "No potions in the cauldron, silly!",
    };

    Mesh mesh;
    Vector3[] baseVerts, verts;
    Material brewMat;
    Color baseGlow;
    readonly Dictionary<Rigidbody, float> recentlySpat = new Dictionary<Rigidbody, float>();

    void Start()
    {
        if (brewSurface != null)
        {
            // .mesh (not .sharedMesh) gives this cauldron its own copy we can reshape every frame
            mesh = brewSurface.mesh;
            baseVerts = mesh.vertices;
            verts = new Vector3[baseVerts.Length];

            var r = brewSurface.GetComponent<Renderer>();
            brewMat = r.material;
            baseGlow = brewMat.GetColor("_EmissionColor");
        }
    }

    void Update()
    {
        float t = Time.time;

        if (mesh != null)
        {
            // Ripples: a few overlapping waves. Points nearer the edge move less, like a real liquid
            // held by the pot's rim.
            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 v = baseVerts[i];
                float r = new Vector2(v.x, v.z).magnitude;
                float edge = 1f - Mathf.Clamp01(r / 0.5f);
                float wave = Mathf.Sin(v.x * 9f + t * rippleSpeed * 2.1f) * 0.5f
                           + Mathf.Sin(v.z * 11f - t * rippleSpeed * 1.7f) * 0.35f
                           + Mathf.Sin(r * 18f - t * rippleSpeed * 3f) * 0.4f;
                // Divide by the parent's flattened scale so the ripple height is in real meters
                v.y += wave * edge * rippleHeight / Mathf.Max(0.0001f, brewSurface.transform.lossyScale.y);
                verts[i] = v;
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals(); // facets catch the light differently as they tilt
        }

        if (brewMat != null)
            brewMat.SetColor("_EmissionColor", baseGlow * (1f + glowPulse * Mathf.Sin(t * 1.3f)));

        if (fireLight != null)
            fireLight.intensity = fireIntensity * (0.75f + 0.5f * Mathf.PerlinNoise(t * 6f, 0.3f)); // random flicker
    }

    // The trigger box sits just above the brew: anything dropped in passes through it
    void OnTriggerEnter(Collider other)
    {
        var bottle = other.GetComponentInParent<PotionBottle>();
        var rb = other.attachedRigidbody;
        if (bottle == null || rb == null || rb.isKinematic) return; // held / shelved bottles are kinematic
        if (recentlySpat.TryGetValue(rb, out float when) && Time.time - when < 1f) return;
        recentlySpat[rb] = Time.time;

        Vector3 at = bottle.transform.position;
        if (splash != null) { splash.transform.position = at; splash.Play(); }
        if (smokePuff != null)
        {
            var main = smokePuff.main;
            main.startColor = Color.Lerp(bottle.bottleColor, Color.white, 0.35f); // smoke in the potion's color
            smokePuff.transform.position = at + Vector3.up * 0.1f;
            smokePuff.Play();
        }
        if (splashAudio != null && splashSound != null)
        {
            splashAudio.pitch = Random.Range(0.9f, 1.1f);
            splashAudio.PlayOneShot(splashSound, 0.9f);
        }

        // Spit it back out: up and toward the middle of the room, with a tumble
        Vector3 toRoom = Vector3.ProjectOnPlane(-transform.position, Vector3.up).normalized;
        rb.position = transform.position + Vector3.up * 0.85f;
        rb.linearVelocity = toRoom * Random.Range(1.3f, 1.8f) + Vector3.up * Random.Range(3.0f, 3.6f);
        rb.angularVelocity = Random.insideUnitSphere * 8f;

        if (fairy != null) fairy.React(fairyLines[Random.Range(0, fairyLines.Length)]);
    }
}
