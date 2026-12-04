using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Keeps the top 5 completion times, saved between sessions with PlayerPrefs (Unity's small
// key-value store on the computer). Each entry also remembers whether Pip's lucky potion was returned.
//
// Stored as one string, e.g. "154.30:1;160.25:0" = time in seconds : lucky potion returned (1/0).
public static class BestTimes
{
    public const int Count = 5;
    const string Key = "BestTimes";
    const string OldSingleKey = "BestTime"; // what earlier versions saved (just one best time)

    public struct Entry
    {
        public float seconds;
        public bool luckyPotion;
    }

    public static List<Entry> Load()
    {
        var list = new List<Entry>();
        string raw = PlayerPrefs.GetString(Key, "");
        foreach (var part in raw.Split(';'))
        {
            var bits = part.Split(':');
            if (bits.Length == 2 && float.TryParse(bits[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float s))
                list.Add(new Entry { seconds = s, luckyPotion = bits[1] == "1" });
        }

        // Carry over a best time saved by the older version, so nobody loses their record
        if (list.Count == 0 && PlayerPrefs.HasKey(OldSingleKey))
            list.Add(new Entry { seconds = PlayerPrefs.GetFloat(OldSingleKey) });
        return list;
    }

    // Adds a finished run. Returns where it placed (0 = new best), or -1 if it didn't make the top 5.
    public static int Add(float seconds, bool luckyPotion)
    {
        var list = Load();
        int rank = list.FindIndex(e => seconds < e.seconds);
        if (rank < 0) rank = list.Count;
        if (rank >= Count) return -1;

        list.Insert(rank, new Entry { seconds = seconds, luckyPotion = luckyPotion });
        if (list.Count > Count) list.RemoveRange(Count, list.Count - Count);
        Save(list);
        return rank;
    }

    static void Save(List<Entry> list)
    {
        var parts = new List<string>();
        foreach (var e in list)
            parts.Add(e.seconds.ToString("F2", CultureInfo.InvariantCulture) + ":" + (e.luckyPotion ? "1" : "0"));
        PlayerPrefs.SetString(Key, string.Join(";", parts));
        PlayerPrefs.DeleteKey(OldSingleKey); // now stored in the list
        PlayerPrefs.Save();
    }

    // 154.3 seconds -> "2:34"
    public static string Format(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }
}
