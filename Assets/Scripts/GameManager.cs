using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public PotionSlot[] slots;
    public GameObject winIndicator;

    [Tooltip("HUD text that shows how many potions are sorted.")]
    public TMP_Text progressText;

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
        if (winIndicator != null)
            winIndicator.SetActive(true);
        Debug.Log("You Win!");
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
