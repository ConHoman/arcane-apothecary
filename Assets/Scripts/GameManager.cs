using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public PotionSlot[] slots;
    public GameObject winIndicator;

    bool won;

    void Start()
    {
        // Auto-find every slot so adding shelves/slots needs no manual wiring
        if (slots == null || slots.Length == 0)
            slots = FindObjectsByType<PotionSlot>(FindObjectsSortMode.None);
    }

    void Update()
    {
        if (won) return;

        foreach (var slot in slots)
        {
            if (!slot.hasSelection) return;
        }

        won = true;
        if (winIndicator != null)
            winIndicator.SetActive(true);
        Debug.Log("You Win!");
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
