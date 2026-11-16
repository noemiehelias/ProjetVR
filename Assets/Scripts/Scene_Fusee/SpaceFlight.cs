using UnityEngine;
// Test
public class SpaceFlight : MonoBehaviour
{
    public Transform playerEyes;
    public float speed = 50f;
    public float boostMultiplier = 5f;

    void Update()
    {
        // Lecture directe du joystick gauche via l'API Oculus
        Vector2 input = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);

        // Gâchette droite pour le boost
        bool boost = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger);

        if (input.magnitude > 0.1f)
        {
            // Direction : on avance dans le sens du regard + le côté du joystick
            Vector3 direction = playerEyes.forward * input.y + playerEyes.right * input.x;

            float currentSpeed = boost ? speed * boostMultiplier : speed;

            // Déplacer le Rig
            transform.position += direction.normalized * currentSpeed * Time.deltaTime;
        }
    }
}