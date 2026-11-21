using UnityEngine;
// Test.
public class CinetoseController : MonoBehaviour
{
    [SerializeField] Transform playerCamera;
    [SerializeField] SpaceFlight spaceFlight;
    [SerializeField] float maxAlpha = 0.85f;
    [SerializeField] float fadeSpeed = 8f;

    [Header("DEBUG")]
    [SerializeField] bool forceShow = false;

    private Material _material;
    private float _currentAlpha = 0f;

    void Start()
    {
        if (playerCamera == null) return;

        // 1. Création d'un GameObject vide.
        GameObject quadObj = new GameObject("VignetteQuad");
        quadObj.transform.SetParent(playerCamera, false);
        quadObj.transform.localPosition = new Vector3(0f, 0f, 1f); // 1 mètre devant.
        quadObj.transform.localRotation = Quaternion.identity;
        quadObj.transform.localScale = new Vector3(2f, 2f, 1f); // 2x2 mètres.

        // 2. Création manuelle du Mesh (Quad).
        MeshFilter meshFilter = quadObj.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = quadObj.AddComponent<MeshRenderer>();

        Mesh mesh = new Mesh();
        mesh.vertices = new Vector3[] {
            new Vector3(-0.5f, -0.5f, 0), new Vector3( 0.5f, -0.5f, 0),
            new Vector3(-0.5f,  0.5f, 0), new Vector3( 0.5f,  0.5f, 0)
        };
        mesh.uv = new Vector2[] {
            new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(0, 1), new Vector2(1, 1)
        };
        mesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        meshFilter.mesh = mesh;

        // 3. Création du matériau transparent.
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

        _material = new Material(shader);
        _material.mainTexture = GenerateVignetteTexture();
        meshRenderer.material = _material;

        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        // On commence invisible.
        _material.color = new Color(1f, 1f, 1f, 0f);
    }

    void Update()
    {
        if (_material == null || spaceFlight == null) return;

        bool shouldShow = spaceFlight.IsBoosting || forceShow;
        float targetAlpha = shouldShow ? maxAlpha : 0f;

        _currentAlpha = Mathf.Lerp(_currentAlpha, targetAlpha, Time.deltaTime * fadeSpeed);
        _material.color = new Color(1f, 1f, 1f, _currentAlpha);
    }

    private Texture2D GenerateVignetteTexture()
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float maxDist = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                // Centre transparent (alpha=0), bords opaques (alpha=1)
                float alpha = Mathf.SmoothStep(0f, 1f, (dist - 0.3f) / 0.7f);
                pixels[y * size + x] = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }
}
