using UnityEngine;

public class BeamPulse : MonoBehaviour
{
    [SerializeField] private Color color = new Color(1f, 0.9f, 0.5f);
    [SerializeField] private float minAlpha = 0.15f;
    [SerializeField] private float maxAlpha = 0.5f;
    [SerializeField] private float speed = 2f;

    private Renderer rend;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        float t = (Mathf.Sin(Time.time * speed) + 1f) * 0.5f;
        Color c = color;
        c.a = Mathf.Lerp(minAlpha, maxAlpha, t);

        block.SetFloat("_Intensity", Mathf.Lerp(0.6f, 1.6f, t));
        rend.SetPropertyBlock(block);
    }
}