using UnityEngine;

public class GrabHintMarker : MonoBehaviour
{
    [SerializeField] private float bobHeight = 0.05f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private float spinSpeed = 90f;   // degrés par seconde
    [SerializeField] private float pulseAmount = 0.15f;

    private Vector3 startLocalPos;
    private Vector3 startScale;

    private void Awake()
    {
        startLocalPos = transform.localPosition;
        startScale = transform.localScale;
    }

    private void Update()
    {
        float s = Mathf.Sin(Time.time * bobSpeed);
        transform.localPosition = startLocalPos + Vector3.up * (s * bobHeight);
        transform.localScale = startScale * (1f + s * pulseAmount);
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
    }
}