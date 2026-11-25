using UnityEngine;
using TMPro;

public class StarWarsCrawl : MonoBehaviour
{
    // Vitesse à laquelle le texte monte et s'éloigne.
    public float scrollSpeed = 2f;
    private float _startTime;

    void Start()
    {
        _startTime = Time.time;
    }

    void Update()
    {
        transform.Translate(Vector3.up * scrollSpeed * Time.deltaTime, Space.Self);

    }
}
