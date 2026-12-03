using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public PotionSlot[] slots;
    public GameObject winIndicator;

    [Tooltip("HUD text that shows how many potions are sorted.")]
    public TMP_Text progressText;

    [Header("Win Moment")]
    public AudioClip winSound;
    public ParticleSystem winParticles;
    [Tooltip("How far in front of the player the win panel appears (meters).")]
    public float winPanelDistance = 1.5f;

    bool won;
    int lastFilled = -1;

    void Start()
    {
        // Auto-find every slot so adding shelves/slots needs no manual wiring
        if (slots == null || slots.Length == 0)
            slots = FindObjectsByType<PotionSlot>(FindObjectsSortMode.None);
    }

    void Update()
    {
        if (won) return;

        int filled = 0;
        foreach (var slot in slots)
            if (slot.hasSelection) filled++;

        // Only touch the text when the number changes
        if (filled != lastFilled)
        {
            lastFilled = filled;
            if (progressText != null)
                progressText.text = $"Potions sorted: {filled} / {slots.Length}";
        }

        if (filled < slots.Length) return;

        won = true;
        if (progressText != null)
            progressText.text = "All potions sorted!";
        ShowWin();
        Debug.Log("You Win!");
    }

    // Put the win panel in front of wherever the player is looking, then celebrate
    void ShowWin()
    {
        Transform head = Camera.main.transform;

        // "Flat" forward: where you're facing, ignoring looking up/down, so the panel stays upright
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up).normalized; // looking straight down

        // Don't put the panel inside a wall or shelf: stop 15cm short of whatever is in front of you
        float distance = winPanelDistance;
        if (Physics.Raycast(head.position, forward, out RaycastHit hit, winPanelDistance, ~0, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0.5f, hit.distance - 0.15f);

        Vector3 position = head.position + forward * distance + Vector3.down * 0.1f; // slightly below eye level

        if (winIndicator != null)
        {
            // A world-space canvas reads correctly when its forward points away from the viewer
            winIndicator.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            winIndicator.SetActive(true);
        }

        if (winParticles != null)
        {
            winParticles.transform.position = position;
            winParticles.Play();
        }

        if (winSound != null)
            AudioSource.PlayClipAtPoint(winSound, position);
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
