using UnityEngine;

// Fait rouler une voiture dans les rues de la ville : elle va de carrefour en carrefour
// sur la voie de droite et choisit une nouvelle direction au hasard à chaque carrefour.
public class CarDriver : MonoBehaviour
{
    [Header("Ville")]
    [SerializeField] private CityLayout city;

    [Header("Déplacement")]
    [SerializeField] private float speed = 11f;
    [Tooltip("Décalage vers la droite par rapport à l'axe de la rue (voie de droite).")]
    [SerializeField] private float laneOffset = 2.5f;
    [SerializeField] private float rotationSpeed = 240f;

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
    };

    private Vector2Int currentNode;
    private Vector2Int direction;
    private Vector3 target;

    private void Start()
    {
        if (city == null)
        {
            city = FindFirstObjectByType<CityLayout>();
        }
        if (city == null)
        {
            enabled = false;
            return;
        }

        currentNode = city.ClosestNode(transform.position);
        direction = ChooseDirection(new Vector2Int(0, 0));
        transform.position = LanePoint(currentNode, direction);
        transform.rotation = Quaternion.LookRotation(ToWorld(direction));
        AdvanceTarget();
    }

    private void Update()
    {
        Vector3 toTarget = target - transform.position;
        float step = speed * Time.deltaTime;

        if (toTarget.magnitude <= step)
        {
            // Arrivée au carrefour suivant : choisir une nouvelle direction.
            transform.position = target;
            currentNode += direction;
            direction = ChooseDirection(direction);
            AdvanceTarget();
            return;
        }

        Vector3 moveDirection = toTarget.normalized;
        transform.position += moveDirection * step;

        // Orienter progressivement la voiture dans le sens de la marche.
        Quaternion targetRotation = Quaternion.LookRotation(new Vector3(moveDirection.x, 0f, moveDirection.z));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }

    private void AdvanceTarget()
    {
        target = LanePoint(currentNode + direction, direction);
    }

    // Choisit une direction valide en évitant le demi-tour (sauf impasse).
    private Vector2Int ChooseDirection(Vector2Int previous)
    {
        Vector2Int[] candidates = new Vector2Int[4];
        int count = 0;
        foreach (Vector2Int d in Directions)
        {
            if (d == -previous && previous != Vector2Int.zero)
            {
                continue;
            }
            if (city.IsValidNode(currentNode + d))
            {
                candidates[count++] = d;
            }
        }

        if (count == 0)
        {
            return -previous;
        }

        // Aller tout droit un peu plus souvent que tourner.
        if (previous != Vector2Int.zero && city.IsValidNode(currentNode + previous) && Random.value < 0.5f)
        {
            return previous;
        }
        return candidates[Random.Range(0, count)];
    }

    // Point sur la voie de droite au niveau d'un carrefour.
    private Vector3 LanePoint(Vector2Int node, Vector2Int dir)
    {
        Vector3 forward = ToWorld(dir);
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector3 point = city.NodePosition(node) + right * laneOffset;
        point.y = transform.position.y;
        return point;
    }

    private static Vector3 ToWorld(Vector2Int dir)
    {
        return new Vector3(dir.x, 0f, dir.y);
    }
}
