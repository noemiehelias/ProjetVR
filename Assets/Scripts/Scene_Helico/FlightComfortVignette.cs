using Oculus.Interaction;
using UnityEngine;

// Confort (anti-cinétose) : assombrit les bords de la vue pendant les rotations
// et, plus légèrement, pendant les accélérations et les freinages.
// La vue se rouvre quand l'appareil vole droit à vitesse stable.
// Utilise l'effet de vignette (TunnelingEffect) fourni par le rig d'interaction Meta.
public class FlightComfortVignette : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;
    [SerializeField] private TunnelingEffect tunneling;

    [Header("Champ de vision (degrés)")]
    [Tooltip("Champ de vision au tout début de l'effet. Le Quest 3 voit environ 110° : au-delà, la vignette est invisible.")]
    [SerializeField, Range(60f, 180f)] private float fovWithoutEffect = 110f;
    [Tooltip("Champ de vision quand l'effet est au maximum (plus petit = vignette plus forte).")]
    [SerializeField, Range(30f, 180f)] private float fovAtFullEffect = 70f;

    [Header("Déclencheurs")]
    [Tooltip("Part de l'effet pendant une rotation à pleine vitesse (0 = aucune vignette en rotation).")]
    [SerializeField, Range(0f, 1f)] private float turnWeight = 1f;
    [Tooltip("Part de l'effet pendant une accélération forte (0 = aucune vignette en ligne droite).")]
    [SerializeField, Range(0f, 1f)] private float accelerationWeight = 0.6f;
    [Tooltip("Accélération (m/s²) considérée comme forte.")]
    [SerializeField] private float accelerationForFullEffect = 12f;

    [Header("Transitions")]
    [SerializeField] private float fadeInSpeed = 4f;
    [SerializeField] private float fadeOutSpeed = 1.5f;

    private Vector3 lastVelocity;
    private float strength;

    private void Start()
    {
        if (flight == null || tunneling == null)
        {
            enabled = false;
            return;
        }
        lastVelocity = flight.Velocity;
        tunneling.UseAimingTarget = false;
        tunneling.UserFOV = 360f;
        tunneling.enabled = false;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        Vector3 accelerationVector = (flight.Velocity - lastVelocity) / dt;
        lastVelocity = flight.Velocity;

        float accelerationPart = Mathf.Clamp01(accelerationVector.magnitude / accelerationForFullEffect) * accelerationWeight;
        float turnPart = flight.TurnRate01 * turnWeight;
        float target = Mathf.Max(accelerationPart, turnPart);

        float speed = target > strength ? fadeInSpeed : fadeOutSpeed;
        strength = Mathf.MoveTowards(strength, target, speed * dt);

        if (strength > 0.01f)
        {
            tunneling.enabled = true;
            tunneling.AlphaStrength = 1f;
            tunneling.UserFOV = Mathf.Lerp(fovWithoutEffect, fovAtFullEffect, strength);
        }
        else if (tunneling.enabled)
        {
            tunneling.UserFOV = 360f;
            tunneling.enabled = false;
        }
    }

    private void OnDisable()
    {
        if (tunneling != null)
        {
            tunneling.UserFOV = 360f;
            tunneling.enabled = false;
        }
    }
}
