using UnityEngine;

public class PotionBottle : MonoBehaviour
{
    public Color bottleColor = Color.white;

    void Awake()
    {
        GetComponent<Renderer>().material.color = bottleColor;

        Vector3 offset = new Vector3(
            Random.Range(-0.12f, 0.12f),
            0f,
            Random.Range(-0.08f, 0.08f)
        );
        transform.position += offset;

        transform.rotation = Quaternion.Euler(
            Random.Range(-12f, 12f),
            Random.Range(0f, 360f),
            Random.Range(-12f, 12f)
        );
    }
}
