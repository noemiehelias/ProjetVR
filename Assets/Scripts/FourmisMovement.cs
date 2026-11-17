
using UnityEngine;

public class FourmisMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float speed = 2f;
    [SerializeField] private float rotationSpeed = 120f;

    [Header("Environment")]
    [SerializeField] private Collider groundCollider;
    [SerializeField] private float boundaryMargin = 2f;

    private Vector3 direction;

    void Start()
    {
        direction = transform.forward;
    }

    void Update()
    {
        Bounds bounds = groundCollider.bounds;

        // Limites du terrain
        float minX = bounds.min.x + boundaryMargin;
        float maxX = bounds.max.x - boundaryMargin;
        float minZ = bounds.min.z + boundaryMargin;
        float maxZ = bounds.max.z - boundaryMargin;

        Vector3 nextPosition =
            transform.position + direction * speed * Time.deltaTime;

        // Vérifier si la fourmi approche d'une limite
        if (nextPosition.x < minX || nextPosition.x > maxX ||
            nextPosition.z < minZ || nextPosition.z > maxZ)
        {
            // Nouvelle direction vers l'intérieur du terrain
            Vector3 center = bounds.center;
            Vector3 inward = new Vector3(
                center.x - transform.position.x,
                0,
                center.z - transform.position.z
            ).normalized;

            float angle = Random.Range(-50f, 50f);

            direction = Quaternion.Euler(0, angle, 0) * inward;
        }

        // Orienter progressivement la fourmi
        Quaternion targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );

        // Avancer
        transform.position += direction * speed * Time.deltaTime;
    }
}
