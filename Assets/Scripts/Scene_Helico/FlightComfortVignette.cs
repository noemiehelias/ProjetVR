using Oculus.Interaction;
using UnityEngine;

// Confort (anti-cinétose) : réduit le champ de vision périphérique pendant les accélérations,
// les freinages et les rotations par crans, puis le rouvre quand la vitesse est stable.
// Utilise l'effet de vignette (TunnelingEffect) fourni par le rig d'interaction Meta.
public class FlightComfortVignette : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;
    [SerializeField] private TunnelingEffect tunneling;

    [Header("Effet")]
    [Tooltip("Champ de vision (en degrés) quand l'effet est au maximum. 360 = pas d'effet.")]
    [SerializeField, Range(60f, 360f)] private float minimumFov = 120f;
    [Tooltip("Accélération (m/s²) qui déclenche l'effet maximum.")]
    [SerializeField] private float accelerationForFullEffect = 12f;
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

        float target = Mathf.Clamp01(accelerationVector.magnitude / accelerationForFullEffect);
        target = Mathf.Max(target, flight.TurnImpulse);

        float speed = target > strength ? fadeInSpeed : fadeOutSpeed;
        strength = Mathf.MoveTowards(strength, target, speed * dt);

        if (strength > 0.01f)
        {
            tunneling.enabled = true;
            tunneling.AlphaStrength = 1f;
            tunneling.UserFOV = Mathf.Lerp(360f, minimumFov, strength);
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
