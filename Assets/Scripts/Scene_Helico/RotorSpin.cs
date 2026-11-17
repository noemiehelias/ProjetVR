using UnityEngine;

// Fait tourner un rotor (pales de l'hélicoptère) en continu autour d'un axe local.
public class RotorSpin : MonoBehaviour
{
    [SerializeField] private Vector3 axis = Vector3.up;
    [SerializeField] private float degreesPerSecond = 720f;

    private void Update()
    {
        transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
