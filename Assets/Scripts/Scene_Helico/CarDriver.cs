using UnityEngine;

// Fait rouler une voiture dans les rues de la ville : elle va de carrefour en carrefour
// sur la voie de droite et choisit une nouvelle direction au hasard à chaque carrefour.
// La voiture est solide (l'hélicoptère ne la traverse pas) et s'arrête si l'hélicoptère
// se trouve juste devant elle, au lieu de rentrer dedans.
public class CarDriver : MonoBehaviour
{
    [Header("Ville")]
    [SerializeField] private CityLayout city;

    [Header("Déplacement")]
    [SerializeField] private float speed = 11f;
    [Tooltip("Décalage vers la droite par rapport à l'axe de la rue (voie de droite).")]
    [SerializeField] private float laneOffset = 2.5f;
    [SerializeField] private float rotationSpeed = 240f;

    [Header("Obstacles")]
    [Tooltip("La voiture s'arrête si l'hélicoptère se trouve à moins de cette distance devant elle (m).")]
    [SerializeField] private float stopDistance = 3f;

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
    };

    // Boîte de collision de l'hélicoptère du joueur, partagée par toutes les voitures.
    private static BoxCollider playerHull;
    private static float nextPlayerSearch;

    private Vector2Int currentNode;
    private Vector2Int direction;
    private Vector3 target;
    private readonly Collider[] nearby = new Collider[16];
    private BoxCollider body;
    private float nextBlockCheck;
    private bool blocked;

    private void Awake()
    {
        EnsureSolid();
    }

    // Sécurité : si le prefab n'a pas encore de collision, on en ajoute une à la volée.
    // Un Rigidbody cinématique est la bonne pratique pour un objet qui bouge par script et a une collision.
    private void EnsureSolid()
    {
        body = GetComponent<BoxCollider>();
        if (body == null)
        {
            body = gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.78f, 0f);
            body.size = new Vector3(1.9f, 1.56f, 4.4f);
        }
        Rigidbody rigidBody = GetComponent<Rigidbody>();
        if (rigidBody == null)
        {
            rigidBody = gameObject.AddComponent<Rigidbody>();
        }
        rigidBody.isKinematic = true;
        rigidBody.useGravity = false;
    }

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
        // L'hélicoptère est-il juste devant ? (vérifié 10 fois par seconde)
        if (Time.time >= nextBlockCheck)
        {
            nextBlockCheck = Time.time + 0.1f;
            blocked = IsBlockedByPlayer();
        }
        if (blocked)
        {
            return;
        }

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

    // Vrai si l'hélicoptère du joueur occupe la zone qui va de la voiture jusqu'à stopDistance devant elle.
    public bool IsBlockedByPlayer()
    {
        if (playerHull == null)
        {
            if (Time.unscaledTime < nextPlayerSearch)
            {
                return false;
            }
            nextPlayerSearch = Time.unscaledTime + 1f;
            HelicopterFlight flight = FindFirstObjectByType<HelicopterFlight>();
            playerHull = flight != null ? flight.Hull : null;
            if (playerHull == null)
            {
                return false;
            }
        }

        float halfLength = body != null ? body.size.z * 0.5f : 2.2f;
        float reach = halfLength + stopDistance;
        Vector3 center = transform.TransformPoint(new Vector3(0f, 0.8f, reach * 0.5f));
        Vector3 halfExtents = new Vector3(1.1f, 0.9f, reach * 0.5f);
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, nearby, transform.rotation, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            if (nearby[i] == playerHull)
            {
                return true;
            }
        }
        return false;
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
