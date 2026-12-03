using UnityEngine;

// Marks the inside of the room. Bottles that end up outside this box while nobody is
// holding them (e.g. pushed into a wall by your hand, or thrown out a window) respawn.
// Uses a plain Bounds instead of a trigger collider, so it can't interfere with XR sockets or physics.
public class PlayArea : MonoBehaviour
{
    // A "singleton": one shared instance any script can reach via PlayArea.Instance,
    // because spawned bottle prefabs can't hold a direct reference to an object in the scene.
    public static PlayArea Instance { get; private set; }

    [Tooltip("Size of the room's interior, in meters, centered on this object.")]
    public Vector3 size = new Vector3(6.28f, 3.5f, 6.28f);

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public bool Contains(Vector3 point) => new Bounds(transform.position, size).Contains(point);

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(transform.position, size);
    }
}
