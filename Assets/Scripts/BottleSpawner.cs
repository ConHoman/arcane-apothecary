using System.Collections.Generic;
using UnityEngine;

// Spawns one bottle for every slot in the scene, scattered randomly inside "spawn areas".
// A spawn area is any child of spawnAreasParent with a BoxCollider (set to Is Trigger).
// Bottles drop onto whatever surface is inside the box (floor, table, crate...).
public class BottleSpawner : MonoBehaviour
{
    [Tooltip("One bottle prefab per color. Each prefab's Tag must match a slot's Accepted Tag.")]
    public GameObject[] bottlePrefabs;

    [Tooltip("Parent object whose children have BoxColliders marking where bottles can appear.")]
    public Transform spawnAreasParent;

    [Tooltip("How high above the surface bottles appear before falling (meters).")]
    public float dropHeight = 0.15f;

    [Tooltip("Minimum gap between bottles when spawning (meters).")]
    public float bottleSpacing = 0.12f;

    [Tooltip("If true, bottles spawn at fully random angles and tumble. If false, only spin around upright.")]
    public bool randomTilt = true;

    List<BoxCollider> areas = new List<BoxCollider>();
    float totalArea;

    void Start()
    {
        foreach (var box in spawnAreasParent.GetComponentsInChildren<BoxCollider>())
        {
            areas.Add(box);
            totalArea += FootprintArea(box);
        }

        if (areas.Count == 0)
        {
            Debug.LogError("BottleSpawner: no BoxColliders found under Spawn Areas Parent.");
            return;
        }

        // Bonus slots (the golden potion's stand) don't get a spawned bottle
        var slots = System.Array.FindAll(FindObjectsByType<PotionSlot>(FindObjectsSortMode.None), s => !s.isBonus);
        int total = 0;

        foreach (var prefab in bottlePrefabs)
        {
            int count = 0;
            foreach (var slot in slots)
                if (slot.acceptedTag == prefab.tag) count++;

            for (int n = 0; n < count; n++)
            {
                Vector3 pos = FindSpawnPosition();
                Quaternion rot = randomTilt
                    ? Random.rotation
                    : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                spawned.Add(Instantiate(prefab, pos, rot).GetComponent<PotionBottle>());
                Physics.SyncTransforms(); // let the next overlap check "see" this bottle
                total++;
            }
        }

        Debug.Log($"BottleSpawner: spawned {total} bottles for {slots.Length} slots across {areas.Count} areas.");
        StartCoroutine(FindLostBottles());
    }

    // ---------- making sure every potion can be found ----------

    readonly List<PotionBottle> spawned = new List<PotionBottle>();
    readonly List<Vector3> lookouts = new List<Vector3>(); // eye-height spots a player could stand at

    // A few seconds after spawning (once bottles have dropped and settled), any bottle that can't be
    // seen from ANY standing spot in the shop (it rolled behind or under furniture) is moved to a fresh
    // open spot. This is the safety net that guarantees every potion is findable.
    System.Collections.IEnumerator FindLostBottles()
    {
        yield return new WaitForSeconds(3f);
        BuildLookouts();
        int moved = 0;
        foreach (var bottle in spawned)
        {
            if (bottle == null) continue;
            var rb = bottle.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) continue; // held or already on a shelf
            if (CanBeSeen(bottle.transform.position)) continue;

            Vector3 pos = FindSpawnPosition();
            bottle.SetHome(pos, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            moved++;
        }
        if (moved > 0) Debug.Log($"BottleSpawner: moved {moved} hidden bottle(s) back into view.");
    }

    void BuildLookouts()
    {
        lookouts.Clear();
        foreach (var box in areas)
        {
            Bounds b = box.bounds;
            for (float x = b.min.x - 1f; x <= b.max.x + 1f; x += 0.5f)
                for (float z = b.min.z - 1f; z <= b.max.z + 1f; z += 0.5f)
                {
                    var eye = new Vector3(x, 1.6f, z);
                    if (PlayArea.Instance != null && !PlayArea.Instance.Contains(eye)) continue;
                    if (!Physics.CheckSphere(new Vector3(x, 0.5f, z), 0.2f, ~0, QueryTriggerInteraction.Ignore))
                        lookouts.Add(eye); // nothing standing there, so a player could too
                }
        }
    }

    bool CanBeSeen(Vector3 target)
    {
        foreach (var eye in lookouts)
        {
            bool blocked = false;
            Vector3 d = target - eye;
            foreach (var hit in Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<PotionBottle>() == null) { blocked = true; break; } // other potions don't count
            if (!blocked) return true;
        }
        return false;
    }

    // Only open floor or the table top, with clear space around it (not on furniture, not tucked
    // beside a wall or into a gap where a bottle could roll out of sight)
    bool OpenSpot(Vector3 candidate)
    {
        if (!Physics.Raycast(candidate, Vector3.down, out RaycastHit ground, 1f, ~0, QueryTriggerInteraction.Ignore)) return false;
        bool onFloor = ground.point.y < 0.06f;
        bool onTable = ground.collider.name.ToLower().Contains("table");
        if (!onFloor && !onTable) return false;

        float y = ground.point.y;
        foreach (var c in Physics.OverlapCapsule(new Vector3(candidate.x, y + 0.25f, candidate.z),
                                                 new Vector3(candidate.x, y + 0.7f, candidate.z), 0.2f, ~0, QueryTriggerInteraction.Ignore))
            if (c != ground.collider && c.GetComponentInParent<PotionBottle>() == null) return false;
        return true;
    }

    Vector3 FindSpawnPosition()
    {
        Vector3 candidate = Vector3.zero;

        // Try several random spots; keep the first one that isn't crowded
        for (int attempt = 0; attempt < 80; attempt++)
        {
            candidate = RandomPointOnSurface(PickArea());
            if (NearCauldron(candidate)) continue; // it would just get spat back out
            if (!OpenSpot(candidate)) continue;    // keep potions out in the open
            if (!Physics.CheckSphere(candidate, bottleSpacing * 0.5f, ~0, QueryTriggerInteraction.Ignore))
                return candidate;
        }

        Debug.LogWarning("BottleSpawner: couldn't find an empty spot, areas may be too small/crowded.");
        return candidate;
    }

    Cauldron[] cauldrons;
    BonusPedestal[] pedestals;

    bool NearCauldron(Vector3 p)
    {
        cauldrons ??= FindObjectsByType<Cauldron>(FindObjectsSortMode.None);
        foreach (var c in cauldrons)
        {
            Vector3 d = p - c.transform.position; d.y = 0;
            if (d.magnitude < 0.5f) return true;
        }
        // Also keep the golden potion's stand clear
        pedestals ??= FindObjectsByType<BonusPedestal>(FindObjectsSortMode.None);
        foreach (var b in pedestals)
        {
            Vector3 d = p - b.transform.position; d.y = 0;
            if (d.magnitude < 0.2f) return true;
        }
        return false;
    }

    // Bigger areas are picked more often, so bottles spread evenly
    BoxCollider PickArea()
    {
        float r = Random.Range(0f, totalArea);
        foreach (var box in areas)
        {
            r -= FootprintArea(box);
            if (r <= 0f) return box;
        }
        return areas[areas.Count - 1];
    }

    // Random point inside the box, then drop a ray to find the surface below it
    Vector3 RandomPointOnSurface(BoxCollider box)
    {
        Vector3 half = box.size * 0.5f;
        Vector3 local = box.center + new Vector3(
            Random.Range(-half.x, half.x),
            half.y,
            Random.Range(-half.z, half.z));
        Vector3 top = box.transform.TransformPoint(local);

        float height = box.size.y * box.transform.lossyScale.y;
        if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, height + 0.5f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.up * dropHeight;

        return top - Vector3.up * (height - dropHeight);
    }

    static float FootprintArea(BoxCollider box)
    {
        Vector3 s = Vector3.Scale(box.size, box.transform.lossyScale);
        return Mathf.Abs(s.x * s.z);
    }

    // Draw the areas in the Scene view so you can see them while editing
    void OnDrawGizmos()
    {
        if (spawnAreasParent == null) return;
        foreach (var box in spawnAreasParent.GetComponentsInChildren<BoxCollider>())
        {
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.color = new Color(0.6f, 0.3f, 1f, 0.15f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.6f, 0.3f, 1f, 0.8f);
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
