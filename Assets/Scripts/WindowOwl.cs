using System.Collections;
using UnityEngine;

// A little owl that now and then flutters onto a random windowsill, looks around, blinks, hoots,
// and flies off again. Walk right up to it (or poke it) and it startles and leaves.
// Built by Tools > Arcane > Build Owl.
public class WindowOwl : MonoBehaviour
{
    [Header("Parts")]
    public GameObject model;          // everything visible (hidden while the owl is away)
    public Transform head;
    public Transform[] eyes;
    public Transform leftWing, rightWing;

    [Header("Where and when")]
    [Tooltip("Windowsill spots. Each one's forward (blue arrow) points into the room.")]
    public Transform[] sills;
    public Vector2 firstVisitAfter = new Vector2(25f, 45f);
    public Vector2 timeBetweenVisits = new Vector2(45f, 90f);
    public Vector2 stayFor = new Vector2(18f, 30f);
    [Tooltip("Gets startled and flies off if your head comes this close (meters).")]
    public float startleDistance = 0.9f;

    [Header("Sound")]
    public AudioSource voice;
    public AudioClip[] hoots;
    public FairyGuide fairy;
    public string[] fairyLines = { "Ooh, look! Mr. Hoots is visiting!", "Hoo's that? It's Mr. Hoots!" };

    Transform cam;
    UnityEngine.XR.Interaction.Toolkit.Interactors.XRPokeInteractor[] fingers;
    bool leaving;
    float flapUntil;

    void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        fingers = FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRPokeInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        model.SetActive(false);
        StartCoroutine(Life());
    }

    IEnumerator Life()
    {
        yield return new WaitForSeconds(Random.Range(firstVisitAfter.x, firstVisitAfter.y));
        while (true)
        {
            if (sills.Length > 0) yield return Visit(sills[Random.Range(0, sills.Length)]);
            yield return new WaitForSeconds(Random.Range(timeBetweenVisits.x, timeBetweenVisits.y));
        }
    }

    IEnumerator Visit(Transform sill)
    {
        // Come in from outside the window, a bit higher up, and land facing into the room
        Vector3 outside = sill.position - sill.forward * 2.5f + Vector3.up * 0.8f;
        transform.SetPositionAndRotation(outside, sill.rotation);
        model.SetActive(true);
        leaving = false;

        yield return Fly(outside, sill.position, 1.6f);
        if (fairy != null) fairy.React(fairyLines[Random.Range(0, fairyLines.Length)]);

        float stayUntil = Time.time + Random.Range(stayFor.x, stayFor.y);
        float nextLook = Time.time + 1f, nextBlink = Time.time + Random.Range(1f, 3f), nextHoot = Time.time + 1.2f;
        Quaternion headTarget = Quaternion.identity;

        while (Time.time < stayUntil && !leaving)
        {
            // Look around: sometimes a random direction with a curious head tilt, sometimes at you
            if (Time.time > nextLook)
            {
                nextLook = Time.time + Random.Range(1.2f, 3f);
                if (cam != null && Random.value < 0.4f)
                {
                    Vector3 local = transform.InverseTransformPoint(cam.position);
                    float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -110f, 110f);
                    headTarget = Quaternion.Euler(0, yaw, Random.Range(-15f, 15f));
                }
                else headTarget = Quaternion.Euler(Random.Range(-10f, 15f), Random.Range(-100f, 100f), Random.Range(-25f, 25f));
            }
            head.localRotation = Quaternion.Slerp(head.localRotation, headTarget, 6f * Time.deltaTime); // owls snap their heads around

            if (Time.time > nextBlink) { nextBlink = Time.time + Random.Range(2f, 5f); StartCoroutine(Blink()); }
            if (Time.time > nextHoot) { nextHoot = Time.time + Random.Range(6f, 11f); if (Random.value < 0.6f) Hoot(); }

            if (Startled()) { Hoot(); break; }
            yield return null;
        }

        // Off it goes: first a little hop to turn around and face the window, then out and up
        head.localRotation = Quaternion.identity;
        yield return TurnAround(sill, 0.35f);
        Vector3 away = sill.position - sill.forward * 4f + Vector3.up * 2.5f;
        yield return Fly(sill.position, away, 1.4f);
        model.SetActive(false);
    }

    // Spin 180 degrees with a small hop and a flutter, so it leaves head-first instead of backwards
    IEnumerator TurnAround(Transform sill, float seconds)
    {
        Quaternion from = transform.rotation;
        Quaternion to = Quaternion.LookRotation(-sill.forward); // facing out the window
        flapUntil = Time.time + seconds;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            transform.rotation = Quaternion.Slerp(from, to, k * k * (3f - 2f * k));
            transform.position = sill.position + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.06f;
            yield return null;
        }
        transform.SetPositionAndRotation(sill.position, to);
    }

    // Swoop between two points along a gentle arc, flapping
    IEnumerator Fly(Vector3 from, Vector3 to, float seconds)
    {
        flapUntil = Time.time + seconds;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            float ease = k * k * (3f - 2f * k);
            transform.position = Vector3.Lerp(from, to, ease) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.3f;

            // Always face the way it's flying (ignoring up/down, so it doesn't nose-dive)
            Vector3 heading = to - from; heading.y = 0;
            if (heading.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(heading), 10f * Time.deltaTime);
            yield return null;
        }
        transform.position = to;
    }

    IEnumerator Blink()
    {
        foreach (var e in eyes) e.localScale = new Vector3(e.localScale.x, e.localScale.x * 0.15f, e.localScale.z);
        yield return new WaitForSeconds(0.12f);
        foreach (var e in eyes) e.localScale = new Vector3(e.localScale.x, e.localScale.x, e.localScale.z);
    }

    void Hoot()
    {
        if (voice == null || hoots == null || hoots.Length == 0) return;
        voice.pitch = Random.Range(0.95f, 1.08f);
        voice.PlayOneShot(hoots[Random.Range(0, hoots.Length)], 0.8f);
    }

    bool Startled()
    {
        if (cam != null && Vector3.Distance(cam.position, head.position) < startleDistance) return true;
        if (fingers != null)
            foreach (var f in fingers)
                if (f != null && f.isActiveAndEnabled && f.attachTransform != null &&
                    Vector3.Distance(f.attachTransform.position, head.position) < 0.15f) return true;
        return false;
    }

    void Update()
    {
        // Wings: fast flapping while flying, folded (with a tiny ruffle) while perched
        float angle = Time.time < flapUntil ? Mathf.Sin(Time.time * 30f) * 55f + 20f
                                            : Mathf.Sin(Time.time * 1.3f) * 2f;
        if (leftWing != null) leftWing.localRotation = Quaternion.Euler(0, 0, angle);
        if (rightWing != null) rightWing.localRotation = Quaternion.Euler(0, 0, -angle);
    }
}

