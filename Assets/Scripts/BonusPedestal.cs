using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

// The little stand on the table where Pip's golden potion belongs. A gold "?" floats above it as a
// hint; bring the golden potion here and it snaps in, the "?" shrinks away, and Pip celebrates.
// It's a bonus: not needed to win. Built by Tools > Arcane > Build Bonus Pedestal.
public class BonusPedestal : MonoBehaviour
{
    public PotionSlot slot;
    public Transform questionMark;
    public ParticleSystem celebrate;
    public AudioClip returnedSound;
    public FairyGuide fairy;

    public static bool ReturnedThisRound { get; private set; }

    Vector3 markBase, markScale;
    float shrinkStart = -1f;

    void Awake() => ReturnedThisRound = false;

    void Start()
    {
        if (questionMark != null) { markBase = questionMark.localPosition; markScale = questionMark.localScale; }
    }

    void OnEnable() { if (slot != null) slot.selectEntered.AddListener(OnPlaced); }
    void OnDisable() { if (slot != null) slot.selectEntered.RemoveListener(OnPlaced); }

    void OnPlaced(SelectEnterEventArgs args)
    {
        if (ReturnedThisRound || args.interactableObject.transform.GetComponent<GoldenPotion>() == null) return;
        ReturnedThisRound = true;
        shrinkStart = Time.time;

        if (celebrate != null) celebrate.Play();
        if (returnedSound != null) AudioSource.PlayClipAtPoint(returnedSound, transform.position, 1f);
        if (fairy != null) fairy.React("My lucky potion is home! Thank you!", important: true);
    }

    void Update()
    {
        if (questionMark == null) return;
        float t = Time.time;

        // Gentle bob, and always turned toward the player (3D text reads mirrored from behind)
        questionMark.localPosition = markBase + Vector3.up * Mathf.Sin(t * 1.8f) * 0.02f;
        if (Camera.main != null)
        {
            Vector3 away = questionMark.position - Camera.main.transform.position;
            away.y = 0;
            if (away.sqrMagnitude > 0.0001f) questionMark.rotation = Quaternion.LookRotation(away);
        }

        // Once the potion is home, shrink the "?" away over half a second
        if (shrinkStart >= 0f)
        {
            float k = Mathf.Clamp01((t - shrinkStart) / 0.5f);
            questionMark.localScale = markScale * (1f - k * k);
            if (k >= 1f) questionMark.gameObject.SetActive(false);
        }
    }
}
