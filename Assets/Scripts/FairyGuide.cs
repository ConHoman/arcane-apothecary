using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Pip, the potion sprite. Built by Tools > Arcane > Build Fairy Guide.
//   Intro:     flies in through the window, explains the game, then floats up to her perch.
//   Companion: hovers near the ceiling; when something happens (wrong shelf, a shelf finished,
//              halfway, a hint) she zips over, says a short line, and drifts back up.
//   Outro:     comes down to congratulate you and announce your time, then flies out the window.
//
// Each of those is a coroutine that reads top to bottom like a script. A coroutine can pause
// ("yield") for a few seconds and pick up where it left off, which suits timed sequences.
public class FairyGuide : MonoBehaviour
{
    [TextArea]
    public string[] lines =
    {
        "Oh! A visitor! I'm Pip, keeper of this apothecary.",
        "A storm blew my potions everywhere!",
        "Please put each potion on the shelf with the matching color.",
        "Squeeze the grip button to grab one, or point at it from afar.",
        "Each color has its own bottle shape. Good luck!",
    };
    public string skipLine = "You've got it!";

    [Header("Companion")]
    [Tooltip("Where Pip floats between comments (near the ceiling).")]
    public Transform perch;
    public string[] wrongShelfLines =
    {
        "Oops! Wrong shelf!",
        "Hee hee, not that one!",
        "Check the color!",
        "That one lives somewhere else!",
    };
    [Tooltip("Minimum seconds between casual comments (wrong shelf, hints). Milestones always get said.")]
    public float chatCooldown = 8f;

    [Header("Parts")]
    public Transform body;            // the glowing ball + halo (bobs up and down)
    public Transform[] leftWings, rightWings;
    public GameObject bubble;         // speech bubble canvas
    public TMP_Text text;
    public Light glow;

    [Header("Flight")]
    [Tooltip("Points to fly through on the way in (outside -> window -> inside). Reversed on the way out.")]
    public Transform[] entryPath;
    public float startDelay = 2f;
    public float flySpeed = 1.6f;
    [Tooltip("Where Pip hovers while talking, relative to your head: x = right, y = up, z = forward.")]
    public Vector3 talkOffset = new Vector3(0.22f, -0.05f, 0.85f);

    [Header("Voice")]
    public AudioSource voice;
    public AudioClip chirp, twinkle;
    public float lettersPerSecond = 32f;

    // A static field is shared by every FairyGuide and survives scene reloads, so after Restart
    // Pip doesn't explain everything again. Reset when you press Play, even with domain reload off.
    static bool introPlayed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetIntro() => introPlayed = false;

    enum State { Intro, Idle, Reacting, Outro }
    State state = State.Intro;

    readonly Queue<string> pending = new Queue<string>(); // lines waiting to be said
    float nextChatTime;

    Transform head;
    Vector3 followVelocity;
    bool talking;
    System.Func<Vector3> hoverTarget; // where to hover while talking
    float wingTime;
    PotionSlot[] slots;

    void OnEnable() => PotionBottle.WrongShelf += OnWrongShelf;
    void OnDisable() => PotionBottle.WrongShelf -= OnWrongShelf;

    void OnWrongShelf() => React(wrongShelfLines[Random.Range(0, wrongShelfLines.Length)]);

    void Start()
    {
        Init();
        if (introPlayed)
        {
            // After a Restart: skip the intro, she's already hanging around
            transform.position = PerchSpot();
            state = State.Idle;
            return;
        }
        introPlayed = true;

        if (entryPath.Length > 0) transform.position = entryPath[0].position;
        StartCoroutine(Intro());
    }

    void Init()
    {
        if (head == null) head = Camera.main.transform;
        if (slots == null) slots = FindObjectsByType<PotionSlot>(FindObjectsSortMode.None);
        bubble.SetActive(false);
    }

    // ---------------- Intro ----------------

    IEnumerator Intro()
    {
        state = State.Intro;
        yield return new WaitForSeconds(startDelay);

        if (twinkle != null) voice.PlayOneShot(twinkle, 0.7f);

        // Fly in along the path, then to the spot in front of the player
        for (int i = 1; i < entryPath.Length; i++)
            yield return FlyTo(() => entryPath[i].position);
        yield return FlyTo(TalkSpot, 0.15f);

        StartTalking(TalkSpot);
        foreach (var line in lines)
        {
            if (PlayerHasStarted()) break;
            yield return Say(line);
            float readTime = 1.2f + line.Length * 0.045f; // longer lines stay up longer
            for (float t = 0; t < readTime && !PlayerHasStarted(); t += Time.deltaTime)
                yield return null;
        }

        if (PlayerHasStarted())
        {
            yield return Say(skipLine);
            yield return new WaitForSeconds(1.2f);
        }
        StopTalking();

        // Up to her perch to keep you company
        yield return FlyTo(PerchSpot, 0.15f);
        nextChatTime = Time.time + chatCooldown;
        state = State.Idle;
        if (pending.Count > 0) StartCoroutine(ReactRoutine()); // anything that happened meanwhile
    }

    // ---------------- Companion reactions ----------------

    // Ask Pip to say something. "Important" lines (milestones) are always said, queued if she's busy.
    // Casual ones (wrong shelf, hints) are skipped if she's busy or spoke very recently.
    public void React(string line, bool important = false)
    {
        if (state == State.Outro || !gameObject.activeInHierarchy) return;

        bool busy = state != State.Idle;
        if (!important && (busy || Time.time < nextChatTime)) return;

        pending.Enqueue(line);
        if (state == State.Idle) StartCoroutine(ReactRoutine());
    }

    IEnumerator ReactRoutine()
    {
        state = State.Reacting;
        yield return FlyTo(ReactSpot, 0.2f);

        StartTalking(ReactSpot);
        while (pending.Count > 0)
        {
            string line = pending.Dequeue();
            yield return Say(line);
            yield return new WaitForSeconds(1.3f + line.Length * 0.035f);
        }
        StopTalking();

        nextChatTime = Time.time + chatCooldown;
        yield return FlyTo(PerchSpot, 0.15f);
        state = State.Idle;
        if (pending.Count > 0) StartCoroutine(ReactRoutine());
    }

    // ---------------- Outro ----------------

    // Called by the GameManager when every potion is sorted: Pip comes to congratulate you, says
    // the lines (including your time), and calls onDone as she leaves so the win panel can appear.
    public void PlayOutro(IList<string> outroLines, System.Action onDone)
    {
        bool wasHere = gameObject.activeSelf;
        gameObject.SetActive(true);
        Init();
        StopAllCoroutines(); // whatever she was doing, this comes first
        pending.Clear();
        StopTalking();
        state = State.Outro;

        if (!wasHere && entryPath.Length > 0) transform.position = entryPath[0].position;
        StartCoroutine(Outro(outroLines, onDone, flyInFromOutside: !wasHere));
    }

    IEnumerator Outro(IList<string> outroLines, System.Action onDone, bool flyInFromOutside)
    {
        yield return new WaitForSeconds(0.6f); // let the win chime ring first
        if (twinkle != null) voice.PlayOneShot(twinkle, 0.7f);

        if (flyInFromOutside)
            for (int i = 1; i < entryPath.Length; i++)
                yield return FlyTo(() => entryPath[i].position);
        yield return FlyTo(TalkSpot, 0.15f);

        StartTalking(TalkSpot);
        foreach (var line in outroLines)
        {
            yield return Say(line);
            yield return new WaitForSeconds(1.0f + line.Length * 0.04f);
        }
        StopTalking();

        onDone?.Invoke(); // win panel appears as she says goodbye
        if (twinkle != null) voice.PlayOneShot(twinkle, 0.5f);
        for (int i = entryPath.Length - 1; i >= 0; i--)
            yield return FlyTo(() => entryPath[i].position);
        gameObject.SetActive(false);
    }

    // ---------------- Shared pieces ----------------

    void StartTalking(System.Func<Vector3> spot)
    {
        hoverTarget = spot;
        talking = true;
        bubble.SetActive(true);
        text.text = "";
    }

    void StopTalking()
    {
        talking = false;
        bubble.SetActive(false);
    }

    // Typewriter effect: reveal the line a letter at a time, chirping as it goes
    IEnumerator Say(string line)
    {
        text.text = line;
        text.maxVisibleCharacters = 0;
        for (int i = 1; i <= line.Length; i++)
        {
            text.maxVisibleCharacters = i;
            char c = line[i - 1];
            if (chirp != null && char.IsLetter(c) && i % 2 == 0)
            {
                voice.pitch = Random.Range(1.1f, 1.6f); // random pitch per syllable = cute babble
                voice.PlayOneShot(chirp, 0.35f);
            }
            yield return new WaitForSeconds(1f / lettersPerSecond);
        }
        voice.pitch = 1f;
    }

    // Move toward a (possibly moving) target until we're close enough
    IEnumerator FlyTo(System.Func<Vector3> target, float arriveDistance = 0.08f)
    {
        while (Vector3.Distance(transform.position, target()) > arriveDistance)
        {
            Vector3 to = target() - transform.position;
            transform.position += Vector3.ClampMagnitude(to, flySpeed * Time.deltaTime);
            if (to.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(to.x, 0, to.z) + transform.forward * 0.01f), 8f * Time.deltaTime);
            yield return null;
        }
    }

    // Horizontal part of where the player faces, and the direction to their right
    void FlatAxes(out Vector3 fwd, out Vector3 right)
    {
        fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up).normalized;
        right = Vector3.Cross(Vector3.up, fwd);
    }

    // In front of the player, a little to the right (intro and outro)
    Vector3 TalkSpot()
    {
        FlatAxes(out var fwd, out var right);
        return head.position + right * talkOffset.x + Vector3.up * talkOffset.y + fwd * talkOffset.z;
    }

    // A bit further out and more to the side for quick comments, so she doesn't block your view
    Vector3 ReactSpot()
    {
        FlatAxes(out var fwd, out var right);
        return head.position + right * 0.4f + Vector3.up * 0.05f + fwd * 1.0f;
    }

    Vector3 PerchSpot() => perch != null ? perch.position : new Vector3(0f, 2.15f, 0.3f);

    bool PlayerHasStarted()
    {
        foreach (var s in slots)
            if (s != null && s.hasSelection) return true;
        return false;
    }

    void Update()
    {
        // Wings flap fast; the body bobs gently
        wingTime += Time.deltaTime;
        float flap = Mathf.Sin(wingTime * 38f) * 35f;
        foreach (var w in leftWings) w.localRotation = Quaternion.Euler(0, 0, flap);
        foreach (var w in rightWings) w.localRotation = Quaternion.Euler(0, 0, -flap);
        body.localPosition = new Vector3(0, Mathf.Sin(wingTime * 2.2f) * 0.02f, 0);
        if (glow != null) glow.intensity = 0.8f + Mathf.Sin(wingTime * 3.1f) * 0.15f;

        if (head == null) return;

        if (talking)
        {
            // Drift lazily back in front of the player if they turn while she's talking
            transform.position = Vector3.SmoothDamp(transform.position, hoverTarget(), ref followVelocity, 0.6f, 1.2f);
            bubble.transform.rotation = Quaternion.LookRotation(bubble.transform.position - head.position);
        }
        else if (state == State.Idle)
        {
            // Lazy figure-eight wander around her perch
            Vector3 drift = new Vector3(Mathf.Sin(wingTime * 0.5f) * 0.25f, Mathf.Sin(wingTime * 0.9f) * 0.08f, Mathf.Sin(wingTime * 0.4f) * 0.2f);
            transform.position = Vector3.SmoothDamp(transform.position, PerchSpot() + drift, ref followVelocity, 1.2f, 0.5f);
        }
        else return;

        // Face the player
        Vector3 look = head.position - transform.position; look.y = 0;
        if (look.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * Time.deltaTime);
    }
}
