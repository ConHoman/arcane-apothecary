using UnityEngine;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;

    void Awake()
    {
        GetComponent<Renderer>().material.color = bottleColor;
    }
}
