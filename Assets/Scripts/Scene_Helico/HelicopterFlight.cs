using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Déplacement libre en 3D façon hélicoptère, à placer sur le Camera Rig.
//   Joystick gauche  : avancer / reculer / aller sur les côtés (dans la direction du regard, à l'horizontale)
//   Joystick droit   : haut / bas = monter / descendre, gauche / droite = tourner (en continu)
//   Gâchette (index) : turbo
// Clavier (test dans l'éditeur) : ZQSD/WASD, Espace = monter, Shift gauche = descendre,
//   flèches gauche/droite = tourner, Ctrl gauche = turbo.
// L'appareil ne traverse ni les bâtiments ni le sol (collisions avec la boîte "hull")
// et reste dans la zone de la ville.
public class HelicopterFlight : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Caméra du joueur (CenterEyeAnchor) : donne la direction du regard.")]
    [SerializeField] private Transform head;
    [Tooltip("Boîte englobant l'hélicoptère, utilisée pour les collisions (enfant du rig, en trigger).")]
    [SerializeField] private BoxCollider hull;
    [Tooltip("Ville : sert à limiter la zone de vol (optionnel).")]
    [SerializeField] private CityLayout city;

    [Header("Vitesses (m/s)")]
    [SerializeField] private float horizontalSpeed = 14f;
    [SerializeField] private float verticalSpeed = 7f;
    [SerializeField] private float boostMultiplier = 2.5f;
    [Tooltip("Accélération en m/s² : plus c'est bas, plus l'hélicoptère a d'inertie.")]
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float deceleration = 14f;
    [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.15f;

    [Header("Rotation")]
    [Tooltip("Vitesse de rotation (degrés par seconde) avec le joystick droit poussé à fond.")]
    [SerializeField] private float turnSpeed = 60f;
    [Tooltip("Accélération de la rotation (degrés/s²) : la rotation démarre et s'arrête en douceur.")]
    [SerializeField] private float turnAcceleration = 240f;

    [Header("Limites")]
    [Tooltip("Altitude minimale du plancher de l'hélicoptère (sécurité, le sol a aussi une collision).")]
    [SerializeField] private float minAltitude = 0.1f;
    [SerializeField] private float maxAltitude = 220f;
    [Tooltip("Distance de vol autorisée au-delà du bord de la ville.")]
    [SerializeField] private float boundsMargin = 60f;

    [Header("Collisions")]
    [SerializeField] private float skinWidth = 0.05f;

    // Lu par le son, les instruments, la vignette et les voitures.
    public BoxCollider Hull => hull;
    public Vector3 Velocity => velocity;
    public float Speed01 => Mathf.Clamp01(velocity.magnitude / (horizontalSpeed * boostMultiplier));
    public float Altitude => transform.position.y;
    // 0 = pas de rotation, 1 = rotation à pleine vitesse.
    public float TurnRate01 => turnSpeed > 0f ? Mathf.Clamp01(Mathf.Abs(turnVelocity) / turnSpeed) : 0f;

    private const int MaxCollisionIterations = 4;

    private Vector3 velocity;
    private float turnVelocity;
    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly Collider[] overlaps = new Collider[32];

    private void Start()
    {
        if (head == null)
        {
            OVRCameraRig rig = GetComponent<OVRCameraRig>();
            head = rig != null ? rig.centerEyeAnchor : Camera.main != null ? Camera.main.transform : transform;
        }
        if (hull == null)
        {
            Debug.LogWarning("HelicopterFlight : aucune boîte de collision (hull), les collisions sont désactivées.", this);
        }
        else
        {
            hull.isTrigger = true;
        }
    }

    // Arrête net l'hélicoptère (à appeler après avoir déplacé le rig par code, par ex. lors d'une transition).
    public void ResetMotion()
    {
        velocity = Vector3.zero;
        turnVelocity = 0f;
    }

    private void Update()
    {
        ReadInputs(out Vector2 move, out Vector2 rightStick, out bool boost);
        Simulate(move, rightStick, boost, Time.deltaTime);
    }

    // Avance la simulation de vol d'un pas de temps (séparé de la lecture des manettes pour pouvoir le tester).
    public void Simulate(Vector2 move, Vector2 rightStick, bool boost, float dt)
    {
        if (dt <= 0f)
        {
            return;
        }
        move = Vector2.ClampMagnitude(move, 1f);
        rightStick = Vector2.ClampMagnitude(rightStick, 1f);

        HandleTurn(rightStick.x, dt);

        // Direction horizontale du regard : l'hélicoptère reste à plat même si on regarde vers le bas.
        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = head.up;
            forward.y = 0f;
        }
        forward.Normalize();
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);

        move = ApplyRadialDeadZone(move);
        float lift = ApplyAxisDeadZone(rightStick.y);
        float speedFactor = boost ? boostMultiplier : 1f;

        Vector3 targetVelocity = (forward * move.y + right * move.x) * (horizontalSpeed * speedFactor)
                                 + Vector3.up * (lift * verticalSpeed * (boost ? 1.5f : 1f));

        // Accélération / freinage progressifs (inertie de l'hélicoptère).
        float rate = targetVelocity.sqrMagnitude >= velocity.sqrMagnitude ? acceleration : deceleration;
        velocity = Vector3.MoveTowards(velocity, targetVelocity, rate * speedFactor * dt);

        // Les limites de zone bloquent le mouvement AVANT les collisions : elles ne peuvent jamais
        // pousser l'appareil dans un obstacle (ce que ferait une correction de position après coup).
        Depenetrate();
        Vector3 delta = LimitToBounds(velocity * dt);
        Vector3 before = transform.position;
        transform.position += MoveWithCollisions(delta);

        // Sécurité : si le déplacement finit malgré tout dans un obstacle impossible à quitter, on l'annule.
        if (HasPenetration() && !Depenetrate())
        {
            transform.position = before;
            velocity = Vector3.zero;
        }
    }

    private void ReadInputs(out Vector2 move, out Vector2 rightStick, out bool boost)
    {
        move = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
        boost = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > 0.5f
                || OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > 0.5f;

#if ENABLE_INPUT_SYSTEM
        // Clavier pour tester sans casque (touches physiques : ZQSD sur AZERTY = WASD sur QWERTY).
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            move.y += (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            move.x += (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            rightStick.y += (keyboard.spaceKey.isPressed ? 1f : 0f) - (keyboard.leftShiftKey.isPressed ? 1f : 0f);
            rightStick.x += (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f);
            boost |= keyboard.leftCtrlKey.isPressed;
        }
#endif
    }

    // Rotation continue autour de la tête du joueur, proportionnelle à la poussée du joystick,
    // avec un démarrage et un arrêt progressifs. Si la queue ou le rotor n'ont pas la place
    // de pivoter (coincés entre deux obstacles), la rotation est bloquée.
    private void HandleTurn(float input, float dt)
    {
        float targetTurn = ApplyAxisDeadZone(input) * turnSpeed;
        turnVelocity = Mathf.MoveTowards(turnVelocity, targetTurn, turnAcceleration * dt);
        if (Mathf.Abs(turnVelocity) <= 0.01f)
        {
            return;
        }

        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        transform.RotateAround(head.position, Vector3.up, turnVelocity * dt);

        if (HasPenetration() && !Depenetrate())
        {
            transform.SetPositionAndRotation(position, rotation);
            turnVelocity = 0f;
        }
    }

    private Vector2 ApplyRadialDeadZone(Vector2 input)
    {
        float magnitude = input.magnitude;
        if (magnitude <= deadZone)
        {
            return Vector2.zero;
        }
        return input / magnitude * ((magnitude - deadZone) / (1f - deadZone));
    }

    private float ApplyAxisDeadZone(float input)
    {
        float magnitude = Mathf.Abs(input);
        if (magnitude <= deadZone)
        {
            return 0f;
        }
        return Mathf.Sign(input) * (magnitude - deadZone) / (1f - deadZone);
    }

    private void GetHullPose(out Vector3 center, out Vector3 halfExtents, out Quaternion orientation)
    {
        Transform t = hull.transform;
        center = t.TransformPoint(hull.center);
        Vector3 scale = t.lossyScale;
        halfExtents = new Vector3(
            Mathf.Abs(hull.size.x * scale.x),
            Mathf.Abs(hull.size.y * scale.y),
            Mathf.Abs(hull.size.z * scale.z)) * 0.5f;
        orientation = t.rotation;
    }

    // Les collisions du joueur lui-même (mains, contrôleurs...) sont ignorées.
    private bool IsOwnCollider(Collider other)
    {
        return other == hull || other.transform.IsChildOf(transform);
    }

    private const int DepenetrationPasses = 4;
    private const float PenetrationTolerance = 0.01f;

    // Si l'hélicoptère se retrouve dans un obstacle (joueur qui marche vers un mur, rotation...),
    // on l'en sort. Plusieurs passes : sortir d'un obstacle peut faire entrer dans un autre.
    // Renvoie false s'il reste coincé (pas de place).
    private bool Depenetrate()
    {
        if (hull == null)
        {
            return true;
        }

        for (int pass = 0; pass < DepenetrationPasses; pass++)
        {
            bool moved = false;
            GetHullPose(out Vector3 center, out Vector3 halfExtents, out Quaternion orientation);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, orientation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (IsOwnCollider(other))
                {
                    continue;
                }

                Transform hullTransform = hull.transform;
                if (Physics.ComputePenetration(
                        hull, hullTransform.position, hullTransform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 direction, out float distance) && distance > 0.001f)
                {
                    transform.position += direction * (distance + skinWidth);
                    moved = true;
                    float into = Vector3.Dot(velocity, direction);
                    if (into < 0f)
                    {
                        velocity -= direction * into;
                    }
                }
            }

            if (!moved)
            {
                return true;
            }
        }
        return !HasPenetration();
    }

    // Vrai si la boîte de l'hélicoptère est enfoncée dans un obstacle (au-delà d'1 cm).
    private bool HasPenetration()
    {
        if (hull == null)
        {
            return false;
        }

        GetHullPose(out Vector3 center, out Vector3 halfExtents, out Quaternion orientation);
        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, orientation, ~0, QueryTriggerInteraction.Ignore);
        Transform hullTransform = hull.transform;
        for (int i = 0; i < count; i++)
        {
            Collider other = overlaps[i];
            if (!IsOwnCollider(other) && Physics.ComputePenetration(
                    hull, hullTransform.position, hullTransform.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out _, out float distance) && distance > PenetrationTolerance)
            {
                return true;
            }
        }
        return false;
    }

    // Déplace la boîte de l'hélicoptère et glisse le long des obstacles rencontrés.
    private Vector3 MoveWithCollisions(Vector3 delta)
    {
        if (hull == null)
        {
            return delta;
        }

        GetHullPose(out Vector3 center, out Vector3 halfExtents, out Quaternion orientation);
        Vector3 total = Vector3.zero;

        for (int iteration = 0; iteration < MaxCollisionIterations; iteration++)
        {
            float distance = delta.magnitude;
            if (distance < 1e-5f)
            {
                break;
            }

            Vector3 direction = delta / distance;
            int count = Physics.BoxCastNonAlloc(center + total, halfExtents, direction, hits, orientation,
                distance + skinWidth, ~0, QueryTriggerInteraction.Ignore);

            bool found = false;
            RaycastHit nearest = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                // distance 0 = déjà en contact au départ : géré par Depenetrate().
                if (hit.distance <= 0f || IsOwnCollider(hit.collider))
                {
                    continue;
                }
                if (!found || hit.distance < nearest.distance)
                {
                    nearest = hit;
                    found = true;
                }
            }

            if (!found)
            {
                total += delta;
                break;
            }

            float allowed = Mathf.Max(0f, nearest.distance - skinWidth);
            total += direction * allowed;
            delta = Vector3.ProjectOnPlane(delta - direction * allowed, nearest.normal);

            float into = Vector3.Dot(velocity, nearest.normal);
            if (into < 0f)
            {
                velocity -= nearest.normal * into;
            }
        }

        return total;
    }

    // Réduit le déplacement prévu pour ne pas sortir de la zone de vol (ville + marge, plancher, plafond).
    // Si l'appareil est déjà dehors (repoussé par un obstacle), il peut revenir mais pas s'éloigner.
    private Vector3 LimitToBounds(Vector3 delta)
    {
        Vector3 position = transform.position;

        if (city != null)
        {
            Bounds bounds = city.GroundBounds;
            Vector3 min = bounds.min - new Vector3(boundsMargin, 0f, boundsMargin);
            Vector3 max = bounds.max + new Vector3(boundsMargin, 0f, boundsMargin);
            delta.x = LimitAxis(position.x, delta.x, min.x, max.x, ref velocity.x);
            delta.z = LimitAxis(position.z, delta.z, min.z, max.z, ref velocity.z);
        }

        delta.y = LimitAxis(position.y, delta.y, minAltitude, maxAltitude, ref velocity.y);
        return delta;
    }

    private static float LimitAxis(float position, float delta, float min, float max, ref float speed)
    {
        if (delta > 0f && position + delta > max)
        {
            speed = Mathf.Min(0f, speed);
            return Mathf.Max(0f, max - position);
        }
        if (delta < 0f && position + delta < min)
        {
            speed = Mathf.Max(0f, speed);
            return Mathf.Min(0f, min - position);
        }
        return delta;
    }
}
