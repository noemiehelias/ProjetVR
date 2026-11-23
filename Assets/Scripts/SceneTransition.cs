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

    [Header("Changement automatique")]
    [SerializeField] private bool autoChange = true;
    [SerializeField] private float autoChangeDelay = 60f; // secondes

    private Collider zone;
    private bool hasTransitioned = false;
    private float timer = 0f;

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
        if (hasTransitioned)
            return;

        // 1) Changement automatique après le délai
        if (autoChange)
        {
            timer += Time.deltaTime;
            if (timer >= autoChangeDelay)
            {
                StartTransition();
                return;
            }
        }

        // 2) Changement si la tête entre dans la zone
        if (head == null)
            return;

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