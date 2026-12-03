using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;
    public Renderer liquidRenderer;

    [Tooltip("If a dropped bottle ends up farther than this from where it spawned, it respawns.")]
    public float maxDistanceFromCenter = 12f;

    [Tooltip("If a bottle drops this far below where it spawned (e.g. through the floor), it respawns.")]
    public float maxFallBelowSpawn = 2f;

    [Header("Wrong Shelf Rejection")]
    [Tooltip("Seconds the bottle takes to fly back to you. Lower = faster, flatter throw.")]
    public float rejectFlightTime = 0.7f;
    [Tooltip("How far below your eyes to aim (meters). ~0.4 = chest height, easy to catch.")]
    public float aimBelowHead = 0.4f;
    public AudioClip rejectSound;

    Vector3 spawnPosition;
    Quaternion spawnRotation;
    XRGrabInteractable grab;
    Rigidbody rb;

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

        // Get notified whenever something lets go of this bottle
        grab.selectExited.AddListener(OnReleased);
    }

    void OnDestroy()
    {
        if (grab != null)
            grab.selectExited.RemoveListener(OnReleased);
    }

    void OnReleased(SelectExitEventArgs args)
    {
        // Ignore when a slot lets go (e.g. you pulled the bottle out of a shelf) - only care about hands
        if (args.interactorObject is PotionSlot) return;

        // Which slots are "sensing" this bottle right now?
        bool nearWrongSlot = false;
        foreach (var interactor in grab.interactorsHovering)
        {
            if (interactor is PotionSlot slot)
            {
                if (slot.acceptedTag == tag) return; // a correct slot is here - let it snap
                nearWrongSlot = true;
            }
        }

        if (nearWrongSlot)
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
    }

    void Update()
    {
        if (grab != null && grab.isSelected) return;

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
            trapped = IsTrappedInsideMesh();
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
