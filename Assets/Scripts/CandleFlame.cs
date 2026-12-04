using UnityEngine;

// A tiny candle flame that flickers: it stretches, shrinks and sways a little at random.
// Perlin noise gives smooth randomness (unlike Random.value, which jumps), so it looks like a flame
// in a gentle draft rather than a strobe. Each flame gets its own seed so they don't flicker in sync.
public class CandleFlame : MonoBehaviour
{
    public float flickerSpeed = 7f;
    [Range(0, 0.5f)] public float flickerAmount = 0.25f;
    public float swayDegrees = 6f;

    Vector3 baseScale;
    float seed;

    void Start()
    {
        baseScale = transform.localScale;
        seed = Random.Range(0f, 100f);
    }

    void Update()
    {
        float t = Time.time * flickerSpeed;
        float n = Mathf.PerlinNoise(seed, t) - 0.5f;          // -0.5 .. 0.5, smoothly changing
        float tall = 1f + n * flickerAmount * 2f;
        float wide = 1f - n * flickerAmount;                   // taller = thinner, like a real flame
        transform.localScale = new Vector3(baseScale.x * wide, baseScale.y * tall, baseScale.z * wide);

        float swayX = (Mathf.PerlinNoise(seed + 10f, t * 0.6f) - 0.5f) * 2f * swayDegrees;
        float swayZ = (Mathf.PerlinNoise(seed + 20f, t * 0.6f) - 0.5f) * 2f * swayDegrees;
        transform.localRotation = Quaternion.Euler(swayX, 0, swayZ);
    }
}
