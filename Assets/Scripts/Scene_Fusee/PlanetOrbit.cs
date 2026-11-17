using UnityEngine;

public class PlanetOrbit : MonoBehaviour
{
    // Durée d'une orbite sur cet astre en heures. Ex: Terre = 8766, Lune = 655.
    public float orbitPeriodInHours = 8766f;

    // Multiplicateur pour accélérer le temps (doit être le même pour toutes les planètes pour être cohérent.
    public float timeScale = 1000f;

    // Vitesse de rotation.
    private float _degreesPerSecond;

    void Start()
    {
        float orbitPeriodInSeconds = orbitPeriodInHours * 3600f;
        if (orbitPeriodInSeconds > 0)
        {
            _degreesPerSecond = 360f / orbitPeriodInSeconds;
        }
    }

    void Update()
    {
        float rotationAmount = _degreesPerSecond * timeScale * Time.deltaTime;
        transform.Rotate(Vector3.up, rotationAmount, Space.Self);
    }
}
