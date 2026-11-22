using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;
    public Renderer liquidRenderer;

    Vector3 spawnPosition;
    Quaternion spawnRotation;
    XRGrabInteractable grab;

    void Awake()
    {
        if (liquidRenderer != null)
            liquidRenderer.material.color = bottleColor;

        transform.position += new Vector3(
            Random.Range(-0.12f, 0.12f),
            0f,
            Random.Range(-0.08f, 0.08f)
        );
        transform.rotation = Quaternion.Euler(
            Random.Range(-12f, 12f),
            Random.Range(0f, 360f),
            Random.Range(-12f, 12f)
        );
    }

    void Start()
    {
        // Save position after Awake randomization
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        grab = GetComponent<XRGrabInteractable>();
    }

    void Update()
    {
        if (grab != null && grab.isSelected) return;

        bool fellOut = transform.position.y < -0.5f;
        bool tooFar = Vector3.Distance(transform.position, Vector3.zero) > 4f;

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
