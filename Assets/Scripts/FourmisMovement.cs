
using UnityEngine;

public class FourmisMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float speed = 2f;
    [SerializeField] private float rotationSpeed = 120f;

    [Header("Environment")]
    [SerializeField] private Collider groundCollider;
    [SerializeField] private float boundaryMargin = 2f;

    [Header("Sol")]
    [Tooltip("Hauteur au-dessus de la fourmi d'où part le rayon vers le sol")]
    [SerializeField] private float rayHeight = 50f;

    [Header("Obstacles")]
    [Tooltip("Combien de secondes à l'avance la fourmi regarde devant elle")]
    [SerializeField] private float lookAheadTime = 0.5f;
    [Tooltip("Calques considérés comme obstacles (par défaut : tout)")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    private Vector3 direction;
    private float pivotToFeet; // distance entre le pivot et le bas du modèle

    void Start()
    {
        // Si le sol n'est pas assigné dans l'Inspector, on prend le collider juste en dessous
        if (groundCollider == null)
        {
            // Premier collider sous la fourmi (en ignorant ses propres colliders)
            RaycastHit[] hits = Physics.RaycastAll(transform.position + Vector3.up * 0.5f, Vector3.down, rayHeight);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.collider.isTrigger) continue;
                groundCollider = h.collider;
                break;
            }
            if (groundCollider == null)
            {
                Debug.LogWarning($"{name} : aucun sol trouvé, assigne groundCollider dans l'Inspector.", this);
                enabled = false;
                return;
            }
        }

        // On garde la hauteur au-dessus du sol telle que placée dans l'éditeur :
        // pose bien la fourmi sur le sol dans la scène, elle gardera cette hauteur en jouant.
        // (La boîte englobante du modèle animé est trop grande pour calculer où sont les pattes.)
        Ray startRay = new Ray(transform.position + Vector3.up * rayHeight, Vector3.down);
        if (groundCollider.Raycast(startRay, out RaycastHit startHit, rayHeight * 2f))
            pivotToFeet = transform.position.y - startHit.point.y;

        // Direction horizontale seulement, sinon la fourmi monte/descend
        direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (direction == Vector3.zero) direction = Vector3.forward;
    }

    // Colle la fourmi sur le collider du sol, juste en dessous d'elle
    private void SnapToGround()
    {
        Vector3 p = transform.position;
        Ray ray = new Ray(p + Vector3.up * rayHeight, Vector3.down);
        if (groundCollider.Raycast(ray, out RaycastHit hit, rayHeight * 2f))
        {
            p.y = hit.point.y + pivotToFeet;
            transform.position = p;
        }
    }

    // Y a-t-il un obstacle (roche, plante, souris...) devant la fourmi dans cette direction ?
    private bool IsBlocked(Vector3 dir, out RaycastHit obstacle)
    {
        float radius = Mathf.Max(pivotToFeet * 0.5f, 0.01f);   // à peu près la largeur du corps
        float distance = speed * lookAheadTime + radius;
        // Le rayon part du pivot (dans le corps) mais reculé, pour détecter même un obstacle déjà très proche
        Vector3 origin = transform.position - dir * radius;

        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, distance + radius,
                                                  obstacleLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider == groundCollider) continue;                          // le sol
            if (h.collider.transform.IsChildOf(transform)) continue;             // elle-même
            if (h.collider.GetComponentInParent<FourmisMovement>() != null) continue; // les autres fourmis
            if (h.distance <= 0f) continue;                                      // déjà à l'intérieur : on laisse sortir
            obstacle = h;
            return true;
        }
        obstacle = default;
        return false;
    }

    // Choisit une nouvelle direction libre en s'écartant de l'obstacle
    private void AvoidObstacle(RaycastHit obstacle)
    {
        // D'abord : "rebondir" sur la surface de l'obstacle, avec un peu d'aléatoire
        Vector3 normal = Vector3.ProjectOnPlane(obstacle.normal, Vector3.up).normalized;
        Vector3 bounce = normal == Vector3.zero ? -direction : Vector3.Reflect(direction, normal);
        bounce = Quaternion.Euler(0, Random.Range(-30f, 30f), 0) * bounce;

        // Puis on essaie d'autres angles si ce n'est pas libre
        float side = Random.value < 0.5f ? 1f : -1f;
        float[] angles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
        foreach (float a in angles)
        {
            Vector3 candidate = Quaternion.Euler(0, a * side, 0) * bounce;
            candidate = Vector3.ProjectOnPlane(candidate, Vector3.up).normalized;
            if (!IsBlocked(candidate, out _))
            {
                direction = candidate;
                return;
            }
        }
        direction = -direction; // complètement entourée : demi-tour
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

        // Contourner les obstacles devant elle
        if (IsBlocked(direction, out RaycastHit obstacle))
            AvoidObstacle(obstacle);

        // Orienter progressivement la fourmi
        Quaternion targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );

        // Avancer
        transform.position += direction * speed * Time.deltaTime;
        SnapToGround();
    }
}
