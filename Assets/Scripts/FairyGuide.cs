using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Pip, the potion sprite: flies in through the window at the start, explains the game in a
// speech bubble, then flies away. Built by Tools > Arcane > Build Fairy Guide.
//
// The whole sequence is one coroutine (Run), which reads top to bottom like a script:
// wait -> fly in -> say each line -> fly out. A coroutine can pause ("yield") for a few seconds
// and pick up where it left off, which is perfect for timed sequences like this.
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

    Transform head;
    Vector3 followVelocity;
    bool talking;
    float wingTime;
    PotionSlot[] slots;

    void Start()
    {
        Init();
        if (introPlayed) { gameObject.SetActive(false); return; }
        introPlayed = true;

        if (entryPath.Length > 0) transform.position = entryPath[0].position;
        StartCoroutine(Run());
    }

    void Init()
    {
        if (head == null) head = Camera.main.transform;
        if (slots == null) slots = FindObjectsByType<PotionSlot>(FindObjectsSortMode.None);
        bubble.SetActive(false);
    }

    // Called by the GameManager when every potion is sorted: Pip flies back in, says the lines
    // (including your time), and calls onDone as she leaves so the win panel can appear.
    public void PlayOutro(IList<string> outroLines, System.Action onDone)
    {
        gameObject.SetActive(true); // she may have flown off after the intro
        Init();
        StopAllCoroutines();        // in case she's still finishing the intro
        talking = false;
        if (entryPath.Length > 0) transform.position = entryPath[0].position;
        StartCoroutine(Outro(outroLines, onDone));
    }

    IEnumerator Outro(IList<string> outroLines, System.Action onDone)
    {
        yield return new WaitForSeconds(0.6f); // let the win chime ring first
        if (twinkle != null) voice.PlayOneShot(twinkle, 0.7f);

        for (int i = 1; i < entryPath.Length; i++)
            yield return FlyTo(() => entryPath[i].position);
        yield return FlyTo(TalkSpot, 0.15f);

        talking = true;
        bubble.SetActive(true);
        foreach (var line in outroLines)
        {
            yield return Say(line);
            yield return new WaitForSeconds(1.0f + line.Length * 0.04f);
        }

        talking = false;
        bubble.SetActive(false);
        onDone?.Invoke(); // win panel appears as she says goodbye
        if (twinkle != null) voice.PlayOneShot(twinkle, 0.5f);
        for (int i = entryPath.Length - 1; i >= 0; i--)
            yield return FlyTo(() => entryPath[i].position);
        gameObject.SetActive(false);
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(startDelay);

        if (twinkle != null) voice.PlayOneShot(twinkle, 0.7f);

        // Fly in along the path, then to the spot in front of the player
        for (int i = 1; i < entryPath.Length; i++)
            yield return FlyTo(() => entryPath[i].position);
        yield return FlyTo(TalkSpot, 0.15f);

        talking = true;
        bubble.SetActive(true);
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

        // Goodbye: out the way we came
        talking = false;
        bubble.SetActive(false);
        if (twinkle != null) voice.PlayOneShot(twinkle, 0.5f);
        for (int i = entryPath.Length - 1; i >= 0; i--)
            yield return FlyTo(() => entryPath[i].position);
        gameObject.SetActive(false);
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

    // In front of the player, a little to the right, using only the horizontal part of where they face
    Vector3 TalkSpot()
    {
        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        return head.position + right * talkOffset.x + Vector3.up * talkOffset.y + fwd * talkOffset.z;
    }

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

        if (!talking || head == null) return;

        // While talking: drift lazily back in front of the player if they turn, and face them
        transform.position = Vector3.SmoothDamp(transform.position, TalkSpot(), ref followVelocity, 0.6f, 1.2f);
        Vector3 look = head.position - transform.position; look.y = 0;
        if (look.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 6f * Time.deltaTime);

        // Keep the speech bubble turned toward the player's eyes
        bubble.transform.rotation = Quaternion.LookRotation(bubble.transform.position - head.position);
    }
}
