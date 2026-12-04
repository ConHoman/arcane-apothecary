using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Pip's lucky golden potion: hidden in one of several hand-picked spots (a random one each round).
// You don't need it to win, but finding it gets a reaction from Pip and a mention on the win screen.
public class GoldenPotion : MonoBehaviour
{
    [Tooltip("Hiding spots. Each one's position and rotation is exactly how the bottle rests there " +
             "(some lie on their side to fit).")]
    public Transform[] hidingSpots;
    public ParticleSystem sparkleBurst;
    public AudioClip foundSound;
    public FairyGuide fairy;

    public static bool FoundThisRound { get; private set; }

    XRGrabInteractable grab;
    Rigidbody rb;

    void Awake()
    {
        FoundThisRound = false;
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();

        // Pick this round's hiding spot. Done in Awake, before PotionBottle.Start remembers
        // where to respawn, so a lost golden potion goes back to its hiding spot.
        if (hidingSpots != null && hidingSpots.Length > 0)
        {
            var spot = hidingSpots[Random.Range(0, hidingSpots.Length)];
            transform.SetPositionAndRotation(spot.position, spot.rotation);
        }

        // Frozen in place until a hand comes near, so it can't roll out of its nook before it's found
        if (rb != null) rb.isKinematic = true;
    }

    void OnEnable()
    {
        grab = grab != null ? grab : GetComponent<XRGrabInteractable>();
        grab.hoverEntered.AddListener(OnHover);
        grab.selectEntered.AddListener(OnGrab);
    }

    void OnDisable()
    {
        grab.hoverEntered.RemoveListener(OnHover);
        grab.selectEntered.RemoveListener(OnGrab);
    }

    void OnHover(HoverEnterEventArgs args)
    {
        // Unfreeze before the grab (the grab remembers whether the bottle was frozen, and would
        // freeze it again when you let go)
        if (rb != null && args.interactorObject is XRBaseInputInteractor) rb.isKinematic = false;
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        if (FoundThisRound || !(args.interactorObject is XRBaseInputInteractor)) return;
        FoundThisRound = true;

        if (sparkleBurst != null) sparkleBurst.Emit(60);
        if (foundSound != null) AudioSource.PlayClipAtPoint(foundSound, transform.position, 0.9f);
        if (fairy != null)
        {
            fairy.React("My lucky potion! You found it!", important: true);
            fairy.React("It goes on the little stand on the table!", important: true);
        }
    }
}
