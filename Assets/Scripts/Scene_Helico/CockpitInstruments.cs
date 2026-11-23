using UnityEngine;

// Affiche sur le tableau de bord du cockpit : l'altitude, la vitesse, la distance à la fusée
// et le temps restant avant le départ automatique vers la scène suivante.
public class CockpitInstruments : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;
    [SerializeField] private TextMesh display;

    [Header("Objectif (optionnel)")]
    [Tooltip("La fusée : sa distance est affichée.")]
    [SerializeField] private Transform target;
    [SerializeField] private string targetName = "FUSÉE";
    [Tooltip("Transition vers la scène suivante : le temps restant est affiché.")]
    [SerializeField] private SceneTransition transition;
    [Tooltip("Sous ce temps (s), le texte passe en orange.")]
    [SerializeField] private float warningTime = 10f;
    [SerializeField] private Color normalColor = new Color(0.35f, 1f, 0.6f);
    [SerializeField] private Color warningColor = new Color(1f, 0.55f, 0.15f);

    [Header("Affichage")]
    [SerializeField] private float refreshInterval = 0.1f;

    private float nextRefresh;

    private void Update()
    {
        if (Time.time < nextRefresh)
        {
            return;
        }
        nextRefresh = Time.time + refreshInterval;
        Refresh();
    }

    // Met à jour le texte (public pour pouvoir le vérifier dans l'éditeur).
    public void Refresh()
    {
        if (flight == null || display == null)
        {
            return;
        }

        float altitude = Mathf.Max(0f, flight.Altitude);
        float speedKmh = flight.Velocity.magnitude * 3.6f;
        string text = $"ALT  {altitude,4:0} m\nVIT  {speedKmh,4:0} km/h";

        if (target != null)
        {
            float distance = Vector3.Distance(flight.transform.position, target.position);
            text += $"\n{targetName}  {distance,4:0} m";
        }

        Color color = normalColor;
        if (transition != null && !float.IsInfinity(transition.TimeRemaining))
        {
            float remaining = transition.TimeRemaining;
            int seconds = Mathf.CeilToInt(remaining);
            text += transition.HasTransitioned ? "\nDÉCOLLAGE !" : $"\nDÉPART  {seconds / 60}:{seconds % 60:00}";
            if (remaining <= warningTime)
            {
                color = warningColor;
            }
        }

        display.text = text;
        display.color = color;
    }
}
