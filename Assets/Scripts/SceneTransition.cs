using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public class SceneTransition : MonoBehaviour
{
    [SerializeField] private string nextSceneName;
    [SerializeField] private Transform head;           // optionnel : CenterEyeAnchor
    [SerializeField] private OVRScreenFade screenFade; // optionnel : auto-détecté
    [SerializeField] private float fadeDuration = 1f;

    private Collider zone;
    private bool hasTransitioned = false;

    // Pour le tableau de bord de l'hélico
    public float TimeRemaining => autoChange ? Mathf.Max(0f, autoChangeDelay - timer) : float.PositiveInfinity;
    public bool HasTransitioned => hasTransitioned;

    private void Awake()
    {
        zone = GetComponent<Collider>();

        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        if (screenFade == null)
            screenFade = FindFirstObjectByType<OVRScreenFade>();
    }

    private void Update()
    {
        if (hasTransitioned || head == null)
            return;

        // Changement si la tête entre dans la zone
        Vector3 p = head.position;
        if ((zone.ClosestPoint(p) - p).sqrMagnitude < 0.0001f)
            StartTransition();
    }

    private void StartTransition()
    {
        hasTransitioned = true;
        StartCoroutine(FadeAndLoad());
    }

    private IEnumerator FadeAndLoad()
    {
        if (screenFade != null)
        {
            screenFade.fadeTime = fadeDuration;
            screenFade.FadeOut();
            yield return new WaitForSeconds(fadeDuration);
        }
        else
        {
            Debug.LogWarning("OVRScreenFade introuvable : chargement sans fondu.");
        }

        yield return SceneManager.LoadSceneAsync(nextSceneName, LoadSceneMode.Single);
    }
}