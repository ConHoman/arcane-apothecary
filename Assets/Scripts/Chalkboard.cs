using TMPro;
using UnityEngine;

// The best-times chalkboard on the shop wall: shows the top 5 times, with a little chalk star next to
// runs where Pip's lucky potion was returned. The newest entry is written in gold right after you win.
// Built by Tools > Arcane > Build Chalkboard.
public class Chalkboard : MonoBehaviour
{
    public TMP_Text[] lines;     // one per place, top to bottom
    public GameObject[] stars;   // chalk star beside each line
    public Color chalk = new Color(0.92f, 0.93f, 0.88f);
    public Color highlight = new Color(1f, 0.82f, 0.35f);

    void Start() => Show(-1);

    // highlightRank: which line to write in gold (the run you just finished), or -1 for none
    public void Show(int highlightRank)
    {
        var times = BestTimes.Load();
        for (int i = 0; i < lines.Length; i++)
        {
            bool has = i < times.Count;
            lines[i].text = has ? $"{i + 1}.  {BestTimes.Format(times[i].seconds)}" : $"{i + 1}.  -:--";
            lines[i].color = i == highlightRank ? highlight : chalk * new Color(1, 1, 1, has ? 1f : 0.45f);
            if (i < stars.Length && stars[i] != null) stars[i].SetActive(has && times[i].luckyPotion);
        }
    }
}
