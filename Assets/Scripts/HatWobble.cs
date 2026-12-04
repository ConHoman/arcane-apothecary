using UnityEngine;

// Makes Pip's hat sway when she flies: when she speeds up or turns, the hat leans back the other
// way and springs back, overshooting a little, like something loosely perched on her head.
// Same damped-spring idea as the potion liquid sloshing (LiquidWobble).
public class HatWobble : MonoBehaviour
{
    public float springFrequency = 3f;   // wobbles per second
    public float damping = 3.5f;         // how quickly it settles
    public float sensitivity = 1.5f;     // degrees of lean per (m/s^2) of acceleration
    public float maxLean = 30f;

    Quaternion restRotation;
    Vector3 lastPos, velocity;
    Vector2 lean, leanSpeed;             // lean around x and z, in degrees
    bool started;

    void Start()
    {
        restRotation = transform.localRotation;
        lastPos = transform.position;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // How fast the hat is moving, and how quickly that's changing (acceleration)
        Vector3 newVelocity = (transform.position - lastPos) / dt;
        Vector3 accel = started ? (newVelocity - velocity) / dt : Vector3.zero;
        velocity = Vector3.Lerp(velocity, newVelocity, 0.5f);
        lastPos = transform.position;
        started = true;

        // Convert to the hat's own left/right and forward/back, then lean against the push
        Vector3 local = transform.parent != null ? transform.parent.InverseTransformDirection(accel) : accel;
        Vector2 target = Vector2.ClampMagnitude(new Vector2(local.z, -local.x) * sensitivity, maxLean);

        float k = Mathf.Pow(2f * Mathf.PI * springFrequency, 2f);
        leanSpeed += (k * (target - lean) - 2f * damping * leanSpeed) * dt;
        lean += leanSpeed * dt;
        lean = Vector2.ClampMagnitude(lean, maxLean);

        transform.localRotation = restRotation * Quaternion.Euler(lean.x, 0f, lean.y);
    }
}
