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
    [Tooltip("Dusk turns to night as potions are sorted; the moon rises on win.")]
    public DayNightCycle dayNight;

    [Header("Progress Moments")]
    [Tooltip("Played when every slot of one color is filled.")]
    public AudioClip shelfChime;
    [Tooltip("Seconds without sorting anything before Pip offers a hint.")]
    public float hintAfterSeconds = 45f;

    // PlayerPrefs is a small key-value store Unity saves on the computer between sessions
    const string BestTimeKey = "BestTime";

    bool won;
    int lastFilled = -1;
    bool timing;
    float startTime;

    // Slots grouped by color (tag), to notice when a whole shelf is done
    readonly Dictionary<string, List<PotionSlot>> slotsByColor = new Dictionary<string, List<PotionSlot>>();
    readonly HashSet<string> completedColors = new HashSet<string>();
    bool saidHalfway;
    float lastProgressTime, lastHintTime;

    void Start()
    {
        // Auto-find every slot so adding shelves/slots needs no manual wiring
        if (slots == null || slots.Length == 0)
            slots = System.Array.FindAll(FindObjectsByType<PotionSlot>(FindObjectsSortMode.None), s => !s.isBonus);

        foreach (var slot in slots)
        {
            if (!slotsByColor.TryGetValue(slot.acceptedTag, out var list))
                slotsByColor[slot.acceptedTag] = list = new List<PotionSlot>();
            list.Add(slot);
        }

        // Start the clock the first time any potion is picked up (so Pip's intro doesn't count)
        PotionBottle.AnyGrabbed += StartTimer;
    }

    void OnDestroy() => PotionBottle.AnyGrabbed -= StartTimer;

    void StartTimer()
    {
        if (timing || won) return;
        timing = true;
        startTime = Time.time;
        lastProgressTime = lastHintTime = Time.time;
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
            if (filled > lastFilled && lastFilled >= 0)
            {
                lastProgressTime = Time.time;
                if (filled < slots.Length) CheckMilestones(filled);
            }
            lastFilled = filled;
            if (progressText != null)
                progressText.text = $"Potions sorted: {filled} / {slots.Length}";
            if (dayNight != null)
                dayNight.SetProgress((float)filled / slots.Length);
        }

        // Stuck for a while? Pip offers a hint (not more often than every hintAfterSeconds)
        if (timing && Time.time - lastProgressTime > hintAfterSeconds && Time.time - lastHintTime > hintAfterSeconds)
        {
            lastHintTime = Time.time;
            if (fairy != null) fairy.React("Psst! Match each bottle's color to its shelf!");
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
                           (newRecord ? "<color=#FFD24A>New record!</color>" : $"Best: {Format(best)}") + "</size>" +
                           (BonusPedestal.ReturnedThisRound ? "\n<size=70%><color=#FFD24A>+ Returned Pip's lucky potion!</color></size>"
                            : GoldenPotion.FoundThisRound ? "\n<size=70%><color=#FFD24A>+ Found Pip's lucky potion</color></size>" : "");

        Celebrate(PanelSpot());
        if (dayNight != null) dayNight.RiseMoon();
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
            };
            lines.Add(BonusPedestal.ReturnedThisRound ? "And my lucky potion is back where it belongs! Thank you so much!"
                    : GoldenPotion.FoundThisRound ? "Thank you so much! Don't forget my lucky potion's stand!"
                    : "Thank you so much! ...Hmm, where did my lucky potion go?"); // hints for next time
            fairy.PlayOutro(lines, ShowWinPanel);
        }
        else
        {
            ShowWinPanel();
        }
    }

    // Shelf finished? Halfway there? (The very last potion is handled by the win instead.)
    void CheckMilestones(int filled)
    {
        foreach (var pair in slotsByColor)
        {
            if (completedColors.Contains(pair.Key)) continue;
            bool full = true;
            Vector3 center = Vector3.zero;
            foreach (var s in pair.Value) { full &= s.hasSelection; center += s.transform.position; }
            if (!full) continue;

            completedColors.Add(pair.Key);
            center /= pair.Value.Count;

            if (shelfChime != null) AudioSource.PlayClipAtPoint(shelfChime, center, 0.8f);
            if (winParticles != null) // borrow the win sparkles for a small burst at this shelf
                winParticles.Emit(new ParticleSystem.EmitParams { position = center, applyShapeToPosition = true }, 40);

            string color = pair.Key.Replace("Potion", "").ToLower(); // "BluePotion" -> "blue"
            if (fairy != null) fairy.React($"The {color} shelf is full!", important: true);
        }

        if (!saidHalfway && filled >= Mathf.CeilToInt(slots.Length / 2f))
        {
            saidHalfway = true;
            if (fairy != null) fairy.React("Halfway there! Keep going!", important: true);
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
