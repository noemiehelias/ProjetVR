using UnityEngine;
using Oculus.Interaction;

public class CinetoseController : MonoBehaviour
{
    // Référence à SpaceFlight.cs.
    [SerializeField] SpaceFlight spaceFlight;
    // Référence à TunnelingEffect.
    [SerializeField] TunnelingEffect tunnelingEffect;

    // FOV au repos (aucune vignette).
    [SerializeField] float fovWithoutEffect = 110f;

    // FOV au maximum de l'effet.
    [SerializeField] float fovAtFullEffect = 70f;
    // Poids du virage (Snap Turn) dans l'effet.
    [SerializeField, Range(0f, 1f)] float turnWeight = 1f;

    // Poids de l'accélération dans l'effet.
    [SerializeField, Range(0f, 1f)] float accelerationWeight = 0.6f;

    // Accélération (m/s²) pour déclencher l'effet maximum.
    [SerializeField] float accelerationForFullEffect = 12f;

    // Poids du Boost dans l'effet.
    [SerializeField, Range(0f, 1f)] float boostWeight = 1f;

    // Transitions.
    [SerializeField] float fadeInSpeed = 4f;
    [SerializeField] float fadeOutSpeed = 1.5f;

    private float _currentStrength = 0f;
    private Vector3 _lastVelocity;

    void Start()
    {
        if (spaceFlight == null || tunnelingEffect == null)
        {
            Debug.LogError("CinetoseController: Références manquantes !");
            enabled = false;
            return;
        }

        _lastVelocity = spaceFlight.CurrentVelocity;
        tunnelingEffect.UseAimingTarget = false;
        tunnelingEffect.UserFOV = 360f;
        tunnelingEffect.enabled = false;
    }

    void Update()
    {
        if (spaceFlight == null || tunnelingEffect == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // 1. Calcul de l'accélération.
        Vector3 currentVelocity = spaceFlight.CurrentVelocity;
        Vector3 accelerationVector = (currentVelocity - _lastVelocity) / dt;
        _lastVelocity = currentVelocity;

        float accelerationPart = Mathf.Clamp01(accelerationVector.magnitude / accelerationForFullEffect) * accelerationWeight;

        // 2. Calcul du Snap Turn.
        float turnPart = spaceFlight.IsSnapping ? turnWeight : 0f;

        // 3. Calcul du Boost.
        float boostPart = spaceFlight.IsBoosting ? boostWeight : 0f;
        
        // 4. On prend le maximum des trois.
        float targetStrength = Mathf.Max(accelerationPart, turnPart, boostPart);

        // 5. Transition douce.
        float speed = targetStrength > _currentStrength ? fadeInSpeed : fadeOutSpeed;
        _currentStrength = Mathf.MoveTowards(_currentStrength, targetStrength, speed * dt);

        // 6. Application sur le composant de Meta.
        if (_currentStrength > 0.01f)
        {
            tunnelingEffect.enabled = true;
            tunnelingEffect.AlphaStrength = 1f;
            tunnelingEffect.UserFOV = Mathf.Lerp(fovWithoutEffect, fovAtFullEffect, _currentStrength);
        }
        else if (tunnelingEffect.enabled)
        {
            tunnelingEffect.UserFOV = 360f;
            tunnelingEffect.enabled = false;
        }
    }
}
