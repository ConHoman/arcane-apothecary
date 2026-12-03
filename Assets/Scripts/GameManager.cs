using System.Collections.Generic;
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
    [Tooltip("Text on the win panel; filled in with your time and best time.")]
    public TMP_Text winText;
    [Tooltip("Pip flies back in to celebrate and announce your time before the win panel appears.")]
    public FairyGuide fairy;

    // PlayerPrefs is a small key-value store Unity saves on the computer between sessions
    const string BestTimeKey = "BestTime";

    bool won;
    int lastFilled = -1;
    bool timing;
    float startTime;

    void Start()
    {
        // Auto-find every slot so adding shelves/slots needs no manual wiring
        if (slots == null || slots.Length == 0)
            slots = FindObjectsByType<PotionSlot>(FindObjectsSortMode.None);

        // Start the clock the first time any potion is picked up (so Pip's intro doesn't count)
        PotionBottle.AnyGrabbed += StartTimer;
    }

    void OnDestroy() => PotionBottle.AnyGrabbed -= StartTimer;

    void StartTimer()
    {
        if (timing || won) return;
        timing = true;
        startTime = Time.time;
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
        float time = timing ? Time.time - startTime : 0f;
        timing = false;

        // Compare against (and maybe replace) the saved best time
        float best = PlayerPrefs.GetFloat(BestTimeKey, float.MaxValue);
        bool newRecord = time < best;
        if (newRecord)
        {
            best = time;
            PlayerPrefs.SetFloat(BestTimeKey, best);
            PlayerPrefs.Save();
        }

        if (progressText != null)
            progressText.text = "All potions sorted!";
        if (winText != null)
            winText.text = $"The apothecary is restored!\n<size=80%>Time: {Format(time)}   " +
                           (newRecord ? "<color=#FFD24A>New record!</color>" : $"Best: {Format(best)}") + "</size>";

        Celebrate(PanelSpot());
        Debug.Log($"You Win! Time {Format(time)}");

        if (fairy != null)
        {
            // Pip first, then the win panel once she's done talking
            var lines = new List<string>
            {
                "Wow! It's all cleaned up!",
                "The apothecary looks brand new!",
                $"You did it in {Format(time)}!",
                newRecord ? "That's a new record!" : $"Your best is {Format(best)}.",
                "Thank you so much!",
            };
            fairy.PlayOutro(lines, ShowWinPanel);
        }
        else
        {
            ShowWinPanel();
        }
    }

    // 154.3 seconds -> "2:34"
    static string Format(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }

    // Sparkles and a chime the moment the last potion goes in
    void Celebrate(Vector3 position)
    {
        if (winParticles != null)
        {
            winParticles.transform.position = position;
            winParticles.Play();
        }

        if (winSound != null)
            AudioSource.PlayClipAtPoint(winSound, position);
    }

    // Put the win panel in front of wherever the player is looking right now
    void ShowWinPanel()
    {
        if (winIndicator == null) return;
        Vector3 forward = FlatForward();
        winIndicator.transform.SetPositionAndRotation(PanelSpot(), Quaternion.LookRotation(forward));
        winIndicator.SetActive(true);
    }

    Vector3 PanelSpot()
    {
        Transform head = Camera.main.transform;
        Vector3 forward = FlatForward();

        // Don't put the panel inside a wall or shelf: stop 15cm short of whatever is in front of you
        float distance = winPanelDistance;
        if (Physics.Raycast(head.position, forward, out RaycastHit hit, winPanelDistance, ~0, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0.5f, hit.distance - 0.15f);

        return head.position + forward * distance + Vector3.down * 0.1f; // slightly below eye level
    }

    // "Flat" forward: where you're facing, ignoring looking up/down, so the panel stays upright
    static Vector3 FlatForward()
    {
        Transform head = Camera.main.transform;
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up).normalized; // looking straight down
        return forward;
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
