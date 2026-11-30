using UnityEngine;

// Affiche sur le tableau de bord du cockpit : l'altitude, la vitesse et la distance à la fusée.
public class CockpitInstruments : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;
    [SerializeField] private TextMesh display;

    [Header("Objectif (optionnel)")]
    [Tooltip("La fusée : sa distance est affichée. Laisser vide pour ne pas afficher la ligne.")]
    [SerializeField] private Transform target;
    [SerializeField] private string targetName = "FUSÉE";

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

        display.text = text;
    }
}
