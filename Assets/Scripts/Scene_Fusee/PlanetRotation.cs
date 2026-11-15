using UnityEngine;

public class PlanetRotation : MonoBehaviour
{
    // Durée d'une journée sur cet astre en heures. Ex: Terre = 23.93, Soleil = 609, Lune = 655.
    public float rotationPeriodInHours = 24f;

    // Multiplicateur pour accélérer le temps (doit être le même pour toutes les planètes pour être cohérent.
    public float timeScale = 1000f;

    // Vitesse de rotation.
    private float _degreesPerSecond;

    void Start()
    {
        float rotationPeriodInSeconds = rotationPeriodInHours * 3600f;
        if (rotationPeriodInSeconds > 0)
        {
            _degreesPerSecond = 360f / rotationPeriodInSeconds;
        }
    }

    void Update()
    {
        float rotationAmount = _degreesPerSecond * timeScale * Time.deltaTime;
        transform.Rotate(Vector3.up, rotationAmount, Space.Self);
    }
}
