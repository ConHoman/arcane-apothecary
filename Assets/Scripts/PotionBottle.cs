using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;
    public Renderer liquidRenderer;

    [Tooltip("If a dropped bottle ends up farther than this from where it spawned, it respawns.")]
    public float maxDistanceFromCenter = 12f;

    [Tooltip("If a bottle drops this far below where it spawned (e.g. through the floor), it respawns.")]
    public float maxFallBelowSpawn = 2f;

    [Tooltip("A special bottle (Pip's golden potion) that belongs on no shelf, so shelves never throw it back.")]
    public bool isTreasure;

    [Header("Wrong Shelf Rejection")]
    [Tooltip("Seconds the bottle takes to fly back to you. Lower = faster, flatter throw.")]
    public float rejectFlightTime = 0.7f;
    [Tooltip("How far below your eyes to aim (meters). ~0.4 = chest height, easy to catch.")]
    public float aimBelowHead = 0.4f;
    public AudioClip rejectSound;

    [Header("Hover Glow")]
    [Tooltip("Glow color when a hand or ray is pointing at this bottle. Brightness = how strong the glow is.")]
    public Color hoverGlowColor = new Color(0.45f, 0.38f, 0.25f);

    Vector3 spawnPosition;
    Quaternion spawnRotation;
    XRGrabInteractable grab;
    Rigidbody rb;

    // The controller that last held this bottle, so we can buzz it after it's let go
    XRBaseInputInteractor lastHand;

    // Fires whenever a hand picks up any bottle. "static" = one shared event for all bottles, so the
    // GameManager can listen once instead of hooking into each of the 25 bottles.
    public static event System.Action AnyGrabbed;

    // Fires when a bottle is thrown back from the wrong shelf (Pip reacts to it)
    public static event System.Action WrongShelf;

    [Header("Clink")]
    [Tooltip("Glass 'tink' when the bottle bumps into something.")]
    public AudioClip clinkSound;
    [Tooltip("If set, a random one of these is used instead of Clink Sound (more natural).")]
    public AudioClip[] clinkVariations;
    [Tooltip("Overall clink loudness.")]
    [Range(0, 2)] public float clinkVolume = 1f;
    AudioSource clinkSource;
    float quietUntil, nextClinkTime;

    readonly List<Material> glowMaterials = new List<Material>();
    readonly List<(bool on, Color color)> baseEmission = new List<(bool, Color)>(); // each material's own glow, to restore
    bool glowing;

    void Awake()
    {
        if (liquidRenderer != null)
            liquidRenderer.material.color = bottleColor;
        // Scattering is now handled by BottleSpawner
    }

    void Start()
    {
        // Remember where we were spawned so we can return here if lost
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();

        // .materials (not .sharedMaterials) gives this bottle its own copies,
        // so glowing one bottle doesn't light up every bottle that shares the material
        foreach (var rend in GetComponentsInChildren<Renderer>())
            if (rend.enabled) glowMaterials.AddRange(rend.materials);

        // Remember any glow a material already has (e.g. the potion liquid) so hover-off can put it back
        foreach (var mat in glowMaterials)
            baseEmission.Add((mat.IsKeywordEnabled("_EMISSION"),
                              mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black));

        // A 3D sound source on the bottle, so clinks come from where the bottle is
        clinkSource = gameObject.AddComponent<AudioSource>();
        clinkSource.playOnAwake = false;
        clinkSource.spatialBlend = 1f;
        clinkSource.minDistance = 0.3f;
        clinkSource.maxDistance = 8f;
        quietUntil = Time.time + 1.5f; // stay quiet while 25 bottles land at the start

        // Get notified about grabs, releases, and hands pointing at / away from this bottle
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
        grab.hoverEntered.AddListener(OnHoverChanged);
        grab.hoverExited.AddListener(OnHoverChanged);
    }

    void OnDestroy()
    {
        if (grab == null) return;
        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
        grab.hoverEntered.RemoveListener(OnHoverChanged);
        grab.hoverExited.RemoveListener(OnHoverChanged);
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        // Controllers are "input interactors"; shelf slots are not, so a slot never replaces the hand
        if (args.interactorObject is XRBaseInputInteractor hand)
        {
            lastHand = hand;
            AnyGrabbed?.Invoke(); // ?. = only if someone is listening
        }
        RefreshGlow();
    }

    void OnHoverChanged(BaseInteractionEventArgs args) => RefreshGlow();

    // Vibrate the controller that last held this bottle. amplitude 0-1, duration in seconds.
    public void Buzz(float amplitude, float duration)
    {
        if (lastHand != null)
            lastHand.SendHapticImpulse(amplitude, duration);
    }

    // Glow only while a hand/ray (not a shelf slot) is pointing at us and we're not already held
    void RefreshGlow()
    {
        bool handHovering = false;
        foreach (var interactor in grab.interactorsHovering)
        {
            if (interactor is XRSocketInteractor) continue;
            handHovering = true;
            break;
        }

        bool shouldGlow = handHovering && !grab.isSelected;
        if (shouldGlow == glowing) return;
        glowing = shouldGlow;

        for (int i = 0; i < glowMaterials.Count; i++)
        {
            var mat = glowMaterials[i];
            if (mat == null) continue;
            var original = baseEmission[i];
            if (glowing)
            {
                mat.EnableKeyword("_EMISSION"); // URP Lit only draws emission when this keyword is on
                mat.SetColor("_EmissionColor", original.color + hoverGlowColor);
            }
            else
            {
                mat.SetColor("_EmissionColor", original.color);
                if (!original.on) mat.DisableKeyword("_EMISSION");
            }
        }
    }

    void OnReleased(SelectExitEventArgs args)
    {
        RefreshGlow();

        // Ignore when a slot lets go (e.g. you pulled the bottle out of a shelf) - only care about hands
        if (args.interactorObject is PotionSlot) return;

        // Which slots are "sensing" this bottle right now?
        bool nearWrongSlot = false;
        foreach (var interactor in grab.interactorsHovering)
        {
            if (interactor is PotionSlot slot && !slot.isBonus) // the bonus stand never throws potions back
            {
                if (slot.acceptedTag == tag) return; // a correct slot is here - let it snap
                nearWrongSlot = true;
            }
        }

        if (nearWrongSlot && !isTreasure)
            StartCoroutine(ThrowBackAtPlayer());
    }

    IEnumerator ThrowBackAtPlayer()
    {
        // Wait one physics step so XRI finishes its own release (it sets the bottle's velocity on drop),
        // then override that velocity with ours.
        yield return new WaitForFixedUpdate();

        if (rb == null || grab.isSelected) yield break; // re-grabbed already

        Transform head = Camera.main.transform;
        Vector3 target = head.position + Vector3.down * aimBelowHead;

        // Projectile math: what starting velocity lands us on the target after t seconds?
        //   target = start + v*t + 0.5*g*t^2   ->   v = (target - start)/t - 0.5*g*t
        float t = rejectFlightTime;
        Vector3 velocity = (target - transform.position) / t - 0.5f * Physics.gravity * t;

        rb.linearVelocity = velocity;
        rb.angularVelocity = Random.insideUnitSphere * 6f; // a little tumble for flair

        if (rejectSound != null)
            AudioSource.PlayClipAtPoint(rejectSound, transform.position);

        WrongShelf?.Invoke();

        // Two sharp buzzes = "nope"
        Buzz(1f, 0.06f);
        yield return new WaitForSeconds(0.1f);
        Buzz(1f, 0.06f);
    }

    // Unity calls this when our collider bumps into another one
    void OnCollisionEnter(Collision collision)
    {
        AudioClip clip = clinkVariations != null && clinkVariations.Length > 0
            ? clinkVariations[Random.Range(0, clinkVariations.Length)]
            : clinkSound;
        if (clip == null || clinkSource == null) return;
        if (Time.time < quietUntil || Time.time < nextClinkTime) return;

        float speed = collision.relativeVelocity.magnitude;
        if (speed < 0.35f) return; // ignore gentle rolling/settling

        nextClinkTime = Time.time + 0.08f; // don't machine-gun clinks while bouncing
        clinkSource.pitch = Random.Range(0.85f, 1.2f); // a bit different every time
        clinkSource.PlayOneShot(clip, Mathf.Clamp(speed * 0.18f, 0.1f, 0.7f) * clinkVolume); // harder hit = louder
    }

    void Update()
    {
        if (grab != null && grab.isSelected) return;
        if (rb != null && rb.isKinematic) return; // frozen in place (e.g. the hidden golden potion)

        // Measured from this bottle's own spawn point, so it works wherever the room is placed
        bool fellOut = transform.position.y < spawnPosition.y - maxFallBelowSpawn;
        bool tooFar = Vector3.Distance(transform.position, spawnPosition) > maxDistanceFromCenter;
        // Released inside/behind a wall, or out a window
        bool outsideRoom = PlayArea.Instance != null && !PlayArea.Instance.Contains(transform.position);

        // Released inside a barrel, table, etc. (checked twice a second - no need every frame)
        bool trapped = false;
        trappedCheckTimer -= Time.deltaTime;
        if (trappedCheckTimer <= 0f)
        {
            trappedCheckTimer = 0.5f;
            // The treasure's hiding spot is inside a chest, which this check would mistake for "trapped"
            trapped = !isTreasure && IsTrappedInsideMesh();
        }

        if (fellOut || tooFar || outsideRoom || trapped)
            Respawn();
    }

    float trappedCheckTimer;

    static readonly Vector3[] probeDirections =
        { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

    // A mesh collider is a hollow shell of faces. Your hand can push a bottle through that shell,
    // and once inside nothing pushes it back out. To detect that, fire rays in 6 directions:
    // a ray from OUTSIDE an object hits the front of a face (normal points back at us), but a ray
    // from INSIDE hits the back of a face (normal points the same way the ray travels).
    // If several rays hit back-faces, we're enclosed.
    bool IsTrappedInsideMesh()
    {
        bool previous = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true; // normally rays ignore back-faces entirely
        int insideHits = 0;

        foreach (var dir in probeDirections)
        {
            RaycastHit nearest = default;
            float nearestDist = float.PositiveInfinity;

            foreach (var hit in Physics.RaycastAll(transform.position, dir, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody == rb) continue; // skip our own collider
                if (hit.distance < nearestDist) { nearestDist = hit.distance; nearest = hit; }
            }

            if (nearestDist < float.PositiveInfinity && Vector3.Dot(nearest.normal, dir) > 0f)
                insideHits++;
        }

        Physics.queriesHitBackfaces = previous;
        return insideHits >= 3;
    }

    // Give the bottle a new "home" (where it respawns if lost) and move it there now.
    // Used by the spawner to rescue bottles that rolled out of sight.
    public void SetHome(Vector3 position, Quaternion rotation)
    {
        spawnPosition = position;
        spawnRotation = rotation;
        Respawn();
    }

    void Respawn()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        transform.position = spawnPosition;
        transform.rotation = spawnRotation;
    }
}
