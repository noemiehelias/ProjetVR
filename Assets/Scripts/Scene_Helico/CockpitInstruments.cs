using UnityEngine;

// Affiche l'altitude et la vitesse sur le tableau de bord du cockpit.
public class CockpitInstruments : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;
    [SerializeField] private TextMesh display;

    [Header("Affichage")]
    [SerializeField] private float refreshInterval = 0.1f;

    private float nextRefresh;

    private void Update()
    {
        if (flight == null || display == null || Time.time < nextRefresh)
        {
            return;
        }
        nextRefresh = Time.time + refreshInterval;

        float altitude = Mathf.Max(0f, flight.Altitude);
        float speedKmh = flight.Velocity.magnitude * 3.6f;
        display.text = $"ALT  {altitude,4:0} m\nVIT  {speedKmh,4:0} km/h";
    }
}
