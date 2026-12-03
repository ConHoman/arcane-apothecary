using UnityEngine;

// Dusk turns to night as the shop gets sorted: the sun sinks and dims, the sky and fog deepen to
// night blue, stars fade in, fireflies multiply, and when you win a big moon rises.
// GameManager calls SetProgress(0..1) as potions are sorted and RiseMoon() on win.
//
// Everything changes smoothly: the "shown" progress drifts toward the real progress over a few
// seconds, so each sorted potion nudges the evening along instead of jumping.
public class DayNightCycle : MonoBehaviour
{
    [Header("Lights")]
    public Light sun;
    [Tooltip("Soft blue light that fades in as the sun goes down.")]
    public Light moonlight;

    [Header("Night sky")]
    public Mesh moonMesh;
    [Tooltip("Arcane/SkyObject material: draws the moon 'infinitely far away', behind all scenery.")]
    public Material moonMaterial;
    [Tooltip("Arcane/SkyObject material in glow mode, for the soft halo.")]
    public Material moonGlowMaterial;
    [Tooltip("Compass direction of the moon in degrees (0 = +X, 90 = +Z). 186 = a valley between mountains, seen through the left window.")]
    public float moonAzimuth = 186f;
    [Tooltip("Height above the horizon in degrees: where it starts (below the tree line) and ends.")]
    public float moonStartElevation = -3f, moonEndElevation = 6f;
    [Tooltip("Seconds the moonrise takes.")]
    public float moonRiseSeconds = 10f;
    public Material starMaterial;
    public ParticleSystem fireflies;
    [Tooltip("How quickly the sky catches up with your progress (higher = faster).")]
    public float easeSpeed = 0.25f;

    // Dusk (start) and night (end) settings
    static readonly Color DuskSkyTint = new Color(0.541f, 0.525f, 0.784f), NightSkyTint = new Color(0.10f, 0.13f, 0.32f);
    static readonly Color DuskGround = new Color(0.227f, 0.18f, 0.165f), NightGround = new Color(0.03f, 0.035f, 0.06f);
    static readonly Color DuskFog = new Color(0.42f, 0.33f, 0.34f), NightFog = new Color(0.07f, 0.08f, 0.15f);
    static readonly Color DuskAmbSky = new Color(0.416f, 0.416f, 0.549f), NightAmbSky = new Color(0.16f, 0.19f, 0.32f);
    static readonly Color DuskAmbEq = new Color(0.478f, 0.369f, 0.275f), NightAmbEq = new Color(0.14f, 0.13f, 0.18f);
    static readonly Color DuskAmbGround = new Color(0.227f, 0.165f, 0.125f), NightAmbGround = new Color(0.06f, 0.05f, 0.06f);
    static readonly Color DuskSun = new Color(1f, 0.698f, 0.478f), NightSun = new Color(1f, 0.35f, 0.2f);

    float target, shown, lastApplied = -1f;
    float duskSunPitch, duskSunIntensity, duskFireflyRate;
    Material skybox, stars;
    Transform moon, moonGlow;
    float moonRiseStart;
    bool moonRising;
    float nextEnvUpdate;

    void Start()
    {
        // Work on a COPY of the sky material: changing the original asset during Play mode would
        // permanently change the project file
        if (RenderSettings.skybox != null)
        {
            skybox = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skybox;
        }
        if (sun != null)
        {
            duskSunPitch = sun.transform.eulerAngles.x;
            duskSunIntensity = sun.intensity;
        }
        if (fireflies != null) duskFireflyRate = fireflies.emission.rateOverTime.constant;

        BuildStars();
        BuildMoon();
        Apply(0f);
    }

    public void SetProgress(float progress) => target = Mathf.Clamp01(progress);

    public void RiseMoon()
    {
        target = 1f;
        if (moon != null) { moon.gameObject.SetActive(true); moonRiseStart = Time.time; moonRising = true; }
    }

    void Update()
    {
        shown = Mathf.MoveTowards(shown, target, easeSpeed * Time.deltaTime);
        if (Mathf.Abs(shown - lastApplied) > 0.002f) Apply(shown);

        if (moonRising)
        {
            // Rise from behind the tree line, easing out
            float k = Mathf.Clamp01((Time.time - moonRiseStart) / moonRiseSeconds);
            k = 1f - (1f - k) * (1f - k);
            PlaceMoon(Mathf.Lerp(moonStartElevation, moonEndElevation, k));
        }

        // The glow is a flat quad, so keep it turned toward the viewer
        if (moonGlow != null && Camera.main != null)
            moonGlow.rotation = Quaternion.LookRotation(moonGlow.position - Camera.main.transform.position);
    }

    // Position the moon by direction (compass angle + height above the horizon). Because its shader
    // draws it at "infinite" distance, the actual distance only affects how big it looks.
    const float MoonDistance = 150f;
    void PlaceMoon(float elevationDeg)
    {
        float az = moonAzimuth * Mathf.Deg2Rad, el = elevationDeg * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
        moon.position = new Vector3(0f, 1.6f, 0f) + dir * MoonDistance; // from the middle of the shop, at eye height
    }

    void Apply(float t)
    {
        lastApplied = t;
        float night = t * t * (3f - 2f * t); // smoothstep: gentle at both ends

        if (skybox != null)
        {
            skybox.SetColor("_SkyTint", Color.Lerp(DuskSkyTint, NightSkyTint, night));
            skybox.SetColor("_GroundColor", Color.Lerp(DuskGround, NightGround, night));
            skybox.SetFloat("_Exposure", Mathf.Lerp(0.85f, 0.22f, night));
            skybox.SetFloat("_AtmosphereThickness", Mathf.Lerp(1.6f, 0.7f, night));
        }

        RenderSettings.fogColor = Color.Lerp(DuskFog, NightFog, night);
        RenderSettings.fogEndDistance = Mathf.Lerp(110f, 300f, night); // clear night air: see the stars
        RenderSettings.ambientSkyColor = Color.Lerp(DuskAmbSky, NightAmbSky, night);
        RenderSettings.ambientEquatorColor = Color.Lerp(DuskAmbEq, NightAmbEq, night);
        RenderSettings.ambientGroundColor = Color.Lerp(DuskAmbGround, NightAmbGround, night);

        if (sun != null)
        {
            Vector3 e = sun.transform.eulerAngles;
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(duskSunPitch, 3f, night), e.y, e.z); // sink to the horizon
            sun.intensity = Mathf.Lerp(duskSunIntensity, 0.05f, night);
            sun.color = Color.Lerp(DuskSun, NightSun, night);
        }
        if (moonlight != null) moonlight.intensity = Mathf.Lerp(0f, 0.35f, night);

        if (stars != null) stars.SetColor("_BaseColor", new Color(1f, 1f, 1f, Mathf.Clamp01((night - 0.25f) / 0.75f)));

        if (fireflies != null)
        {
            var em = fireflies.emission;
            em.rateOverTime = Mathf.Lerp(duskFireflyRate, duskFireflyRate * 2.5f, night);
        }

        // Exterior objects take their light from the ambient colors; refresh them (not every frame)
        if (Time.time >= nextEnvUpdate) { DynamicGI.UpdateEnvironment(); nextEnvUpdate = Time.time + 0.5f; }
    }

    void BuildStars()
    {
        if (starMaterial == null) return;
        stars = new Material(starMaterial); // own copy, so fading stars doesn't affect anything else

        var go = new GameObject("Stars");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.startLifetime = 100000f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.9f, 1f), new Color(1f, 0.95f, 0.8f));
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 900) });

        // Scatter stars over the inside of a big dome above the forest
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = 95f;
        shape.radiusThickness = 0f;          // only on the dome's surface
        go.transform.rotation = Quaternion.Euler(-90f, 0, 0); // hemisphere points up

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = stars;
        ps.Play();
    }

    void BuildMoon()
    {
        if (moonMesh == null || moonMaterial == null) return;
        var go = new GameObject("Moon");
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * 6f; // ~4.5 degrees across at 150m: a nice big moon
        go.AddComponent<MeshFilter>().sharedMesh = moonMesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = moonMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        moon = go.transform;

        // Soft halo: a flat quad (built-in mesh) drawn with the glow version of the sky shader
        if (moonGlowMaterial != null)
        {
            var glow = new GameObject("Moon Glow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localScale = Vector3.one * 5f; // 5x the moon's size
            glow.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var gr = glow.AddComponent<MeshRenderer>();
            gr.sharedMaterial = moonGlowMaterial;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            moonGlow = glow.transform;
        }

        PlaceMoon(moonStartElevation);
        go.SetActive(false);
    }

}
