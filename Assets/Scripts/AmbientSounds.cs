using UnityEngine;

// Background atmosphere: crickets outside the windows, candles crackling, and now and then an owl.
// The looping sounds are AudioSources placed around the scene (children of this object); this
// script starts each loop at a random point so they don't line up, and schedules the owl.
public class AmbientSounds : MonoBehaviour
{
    public AudioClip owl;
    [Tooltip("If set, a random one of these is used instead of Owl.")]
    public AudioClip[] owlVariations;
    [Tooltip("Seconds between owl hoots (random within this range).")]
    public Vector2 owlInterval = new Vector2(25f, 60f);
    [Tooltip("Owls hoot from a random point this far from the shop (meters).")]
    public float owlDistance = 12f;
    [Range(0, 1)] public float owlVolume = 0.35f;

    float nextOwl;
    AudioSource owlSource;

    void Start()
    {
        // The owl's own 3D sound source: "min distance" is how far it stays at full volume,
        // so a far-away owl is still clearly audible (just from the right direction)
        owlSource = new GameObject("Owl").AddComponent<AudioSource>();
        owlSource.transform.SetParent(transform, false);
        owlSource.spatialBlend = 1f;
        owlSource.minDistance = 10f;
        owlSource.maxDistance = 40f;
        owlSource.playOnAwake = false;

        foreach (var source in GetComponentsInChildren<AudioSource>())
        {
            if (source.clip == null || !source.loop) continue;
            source.time = Random.Range(0f, source.clip.length); // desync identical loops
            source.Play();
        }
        nextOwl = Time.time + Random.Range(owlInterval.x * 0.5f, owlInterval.y * 0.5f);
    }

    void Update()
    {
        AudioClip clip = owlVariations != null && owlVariations.Length > 0
            ? owlVariations[Random.Range(0, owlVariations.Length)]
            : owl;
        if (clip == null || Time.time < nextOwl) return;
        nextOwl = Time.time + Random.Range(owlInterval.x, owlInterval.y);

        // Somewhere out in the forest, a bit up in the trees
        float angle = Random.Range(0f, Mathf.PI * 2f);
        owlSource.transform.position = new Vector3(Mathf.Cos(angle) * owlDistance, 4f, Mathf.Sin(angle) * owlDistance);
        owlSource.pitch = Random.Range(0.92f, 1.05f);
        owlSource.PlayOneShot(clip, owlVolume);
    }
}
