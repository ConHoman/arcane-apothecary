using UnityEngine;

// Makes a potion's liquid stay level and slosh when the bottle moves.
// Works with the "Arcane/PotionLiquid" shader: this script decides where the liquid's surface is
// (a point + a direction, in world space) and the shader cuts the liquid off above it.
//
// The sloshing is a damped spring: moving the bottle pushes the surface out of level, and it
// swings back and forth a few times before settling, like real liquid.
[ExecuteAlways] // also runs in the editor, so the liquid looks right in the Scene view and prefabs
public class LiquidWobble : MonoBehaviour
{
    [Tooltip("The liquid's renderer (uses the Arcane/PotionLiquid shader).")]
    public Renderer liquid;

    [Tooltip("Liquid height when the bottle stands upright (meters above the bottle's bottom).")]
    public float fillHeight = 0.09f;

    [Tooltip("Top of the space inside the bottle (just under the cork).")]
    public float innerTop = 0.22f;

    [Tooltip("Where the surface sits (measured from the bottom) when the bottle is upside down, so the " +
             "same amount of liquid fills the neck end. Calculated by the Potion builder from the bottle's shape.")]
    public float invertedHeight = 0.15f;

    [Header("Slosh feel")]
    [Tooltip("How many times per second the liquid sways back and forth.")]
    public float wobbleFrequency = 1.6f;
    [Tooltip("How quickly the sway dies down. Higher = settles faster.")]
    public float damping = 2.2f;
    [Tooltip("How strongly moving the bottle tips the surface.")]
    public float sensitivity = 1.4f;
    [Tooltip("Maximum tilt of the surface, as a fraction of straight up (0.6 = about 35 degrees).")]
    public float maxTilt = 0.6f;
    [Tooltip("How much of each frame's new motion is used (0-1). Lower = calmer while holding still, " +
             "but slower to react. Raise it if sloshing feels sluggish, lower it if the liquid shimmers.")]
    [Range(0.05f, 1f)] public float inputSmoothing = 0.3f;

    [Header("Shake to fizz")]
    public ParticleSystem bubbles;
    public AudioSource fizzAudio;
    [Tooltip("Acceleration (m/s²) that counts as shaking. Normal handling stays below this.")]
    public float shakeThreshold = 12f;
    [Tooltip("How fast fizz builds while shaking.")]
    public float fizzBuild = 3f;
    [Tooltip("How fast fizz dies down (per second). 0.35 = about 3 seconds from full.")]
    public float fizzDecay = 0.35f;
    [Tooltip("Bubbles per second at full fizz.")]
    public float maxBubbleRate = 90f;
    [Tooltip("Fizz sound volume at full fizz.")]
    [Range(0, 1)] public float fizzVolume = 0.45f;

    float fizz; // 0 = calm, 1 = fully fizzing

    static readonly int FillPointId = Shader.PropertyToID("_FillPoint");
    static readonly int FillNormalId = Shader.PropertyToID("_FillNormal");

    MaterialPropertyBlock block;
    Vector3 lastPos, smoothedVelocity;
    Vector2 tilt, tiltVelocity; // sideways lean of the surface (x and z), and how fast it's changing
    bool hasLast;

    void OnEnable()
    {
        block ??= new MaterialPropertyBlock();
        hasLast = false;
        tilt = tiltVelocity = Vector2.zero;
    }

    void LateUpdate()
    {
        if (liquid == null) return;
        Transform t = liquid.transform; // the liquid mesh's space is in meters, bottom of bottle at y = 0

        Vector3 center = t.TransformPoint(0, fillHeight, 0);
        float dt = Time.deltaTime;

        if (Application.isPlaying && dt > 0f)
        {
            // How fast is the liquid moving, and how quickly is that changing (acceleration)?
            Vector3 velocity = hasLast ? (center - lastPos) / dt : Vector3.zero;
            Vector3 prevVelocity = smoothedVelocity;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, inputSmoothing); // smooth out hand-tracking jitter
            Vector3 accel = (smoothedVelocity - prevVelocity) / dt;

            // In a sloshing container, the surface leans toward where it's being accelerated.
            // (Gravity pulls down at 9.81; the bottle's acceleration adds a sideways "pull".)
            Vector2 target = new Vector2(accel.x, accel.z) * (sensitivity / 9.81f);
            target = Vector2.ClampMagnitude(target, maxTilt);

            // Damped spring toward that lean: overshoots and swings back and forth before settling
            float k = Mathf.Pow(2f * Mathf.PI * wobbleFrequency, 2f);
            tiltVelocity += (k * (target - tilt) - damping * 2f * tiltVelocity) * dt;
            tilt += tiltVelocity * dt;
            tilt = Vector2.ClampMagnitude(tilt, maxTilt);

            // Shaking hard builds up fizz. Each frame can only add a little, so a single jolt
            // (like snapping onto a shelf) gives a tiny fizz, but sustained shaking fills it up.
            float shake = Mathf.Max(0f, accel.magnitude - shakeThreshold) / 40f;
            fizz += Mathf.Min(shake * fizzBuild * dt, 0.25f);
            fizz = Mathf.Clamp01(fizz - fizzDecay * dt);
            UpdateFizz();
        }
        else if (!Application.isPlaying)
        {
            tilt = tiltVelocity = Vector2.zero;
        }

        lastPos = center;
        hasLast = true;

        // Surface direction: straight up, leaned by the slosh
        Vector3 normal = new Vector3(tilt.x, 1f, tilt.y).normalized;

        // Where the surface sits along the bottle depends on which way up the bottle is:
        // upright -> at fillHeight; upside down -> the liquid has run into the neck end.
        float upright = Vector3.Dot(t.up, Vector3.up);                  // 1 upright, 0 on its side, -1 upside down
        float axisHeight = Mathf.Lerp(invertedHeight, fillHeight, (upright + 1f) * 0.5f);
        Vector3 point = t.TransformPoint(0, axisHeight, 0);

        // Bubbles always come from the bottom of the liquid, wherever that is right now
        if (bubbles != null && Application.isPlaying)
            bubbles.transform.position = Vector3.Lerp(t.TransformPoint(0, axisHeight * 0.3f, 0), point, 0.1f) - Vector3.up * 0.02f;

        // A property block sets these values on just this one bottle, without touching the shared material
        liquid.GetPropertyBlock(block);
        block.SetVector(FillPointId, point);
        block.SetVector(FillNormalId, normal);
        liquid.SetPropertyBlock(block);
    }

    void UpdateFizz()
    {
        if (bubbles != null)
        {
            var emission = bubbles.emission;
            emission.rateOverTime = fizz * maxBubbleRate;
        }

        if (fizzAudio != null)
        {
            fizzAudio.volume = fizz * fizzVolume;
            if (fizz > 0.02f && !fizzAudio.isPlaying) fizzAudio.Play();
            else if (fizz < 0.01f && fizzAudio.isPlaying) fizzAudio.Stop(); // don't keep 25 silent loops running
        }
    }
}
