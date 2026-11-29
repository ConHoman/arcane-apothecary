using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;
    public Renderer liquidRenderer;

    [Tooltip("If a dropped bottle ends up farther than this from the room center, it respawns.")]
    public float maxDistanceFromCenter = 12f;

    Vector3 spawnPosition;
    Quaternion spawnRotation;
    XRGrabInteractable grab;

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
    }

    void Update()
    {
        if (grab != null && grab.isSelected) return;

        bool fellOut = transform.position.y < -0.5f;
        bool tooFar = Vector3.Distance(transform.position, Vector3.zero) > maxDistanceFromCenter;

        if (fellOut || tooFar)
            Respawn();
    }

    void Respawn()
    {
        var rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        transform.position = spawnPosition;
        transform.rotation = spawnRotation;
    }
}
