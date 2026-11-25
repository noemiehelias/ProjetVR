using UnityEngine;

public class SpaceFlight : MonoBehaviour
{
    // Référence à la caméra du joueur (CenterEyeAnchor).
    [SerializeField] Transform playerEyes;

    // Vitesse de base du vaisseau (m/s).
    [SerializeField] float speed = 30f;
    // Vitesse appliquée lors d'une montée ou descente avec le joystick droit.
    [SerializeField] float ascendDescendSpeed = 20f;
    // Multiplicateur appliqué à la vitesse lorsque la gâchette (boost) est pressée.
    [SerializeField] float boostMultiplier = 3f;
    // Contrôle la douceur de l'accélération et de la décélération pour éviter la cinétose.
    [SerializeField] float accelerationSmoothness = 3f;

    [Header("Snap Turn")]
    // Angle de rotation (en degrés) appliqué lors d'un Snap Turn.
    [SerializeField] float snapTurnAngle = 45f;
    // Seuil (de 0 à 1) que le joystick doit atteindre pour déclencher la rotation.
    float snapThreshold = 0.8f;
    // Seuil sous lequel le joystick doit redescendre pour autoriser une nouvelle rotation.
    float resetThreshold = 0.3f;
    // Durée de l'animation de rotation (0.1 = rapide et fluide).
    float snapDuration = 0.1f;

    // Composant physique responsable du déplacement et des collisions.
    private Rigidbody _rb;
    // Valeur d'entrée du joystick gauche (déplacement horizontal).
    private Vector2 _leftStick;
    // Valeur d'entrée du joystick droit (montée/descente et rotation).
    private Vector2 _rightStick;
    // État indiquant si le bouton de boost (gâchette) est actuellement pressé.
    private bool _isBoosting;

    // Empêche le déclenchement de multiples rotations tant que le joystick n'est pas relâché.
    private bool _hasSnapped = false;
    // Indique si l'animation de rotation est en cours.
    private bool _isSnapping = false;
    // Angle de rotation actuel (axe Y) du vaisseau.
    private float _currentYaw = 0f;
    // Angle de rotation cible vers lequel le vaisseau doit se tourner.
    private float _targetYaw = 0f;

    // Propriétés publiques pour que d'autres scripts (comme le HUD ou la Vignette) puissent lire l'état.
    public bool IsBoosting => _isBoosting;
    public bool IsMoving => _leftStick.magnitude > 0.1f || Mathf.Abs(_rightStick.y) > 0.1f || Mathf.Abs(_rightStick.x) > 0.1f;
    public bool IsSnapping => _hasSnapped;
    public Vector3 CurrentVelocity => _rb != null ? _rb.linearVelocity : Vector3.zero;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        // On initialise l'angle actuel.
        _currentYaw = transform.eulerAngles.y;
        _targetYaw = _currentYaw;
    }

    void Update()
    {
        if (playerEyes == null) return;

        // Lecture des inputs VR.
        _leftStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        _rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
        _isBoosting = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > 0.1f ||
                      OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > 0.1f;

        // Gestion du Snap Turn avec le joystick droit.
        if (!_hasSnapped)
        {
            if (_rightStick.x > snapThreshold) // Droite.
            {
                _targetYaw += snapTurnAngle;
                _isSnapping = true;
                _hasSnapped = true;
            }
            else if (_rightStick.x < -snapThreshold) // Gauche.
            {
                _targetYaw -= snapTurnAngle;
                _isSnapping = true;
                _hasSnapped = true;
            }
        }
        else
        {
            if (Mathf.Abs(_rightStick.x) < resetThreshold)
            {
                _hasSnapped = false;
            }
        }

        // Animation fluide de la rotation.
        if (_isSnapping)
        {
            _currentYaw = Mathf.Lerp(_currentYaw, _targetYaw, Time.deltaTime / snapDuration);
            if (Mathf.Abs(_currentYaw - _targetYaw) < 0.1f)
            {
                _currentYaw = _targetYaw;
                _isSnapping = false;
            }
        }
    }

    void FixedUpdate()
    {
        if (playerEyes == null || _rb == null) return;

        // Calcul de la direction de déplacement basée sur le regard et les joysticks.
        Vector3 horizontalDir = (playerEyes.forward * _leftStick.y) + (playerEyes.right * _leftStick.x);
        Vector3 verticalDir = Vector3.up * _rightStick.y;
        Vector3 finalDirection = horizontalDir + verticalDir;
        Vector3 targetVelocity = Vector3.zero;

        if (finalDirection.magnitude > 0.1f)
        {
            float currentSpeed;

            // Si on utilise uniquement le joystick droit pour monter ou descendre.
            if (Mathf.Abs(_rightStick.y) > 0.1f && Mathf.Abs(_leftStick.magnitude) < 0.1f)
            {
                // Vitesse verticale (avec boost si pressé)
                currentSpeed = _isBoosting ? ascendDescendSpeed * boostMultiplier : ascendDescendSpeed;
            }
            else
            {
                // Vitesse horizontale (avec boost si pressé)
                currentSpeed = _isBoosting ? speed * boostMultiplier : speed;
            }

            targetVelocity = finalDirection.normalized * currentSpeed;
        }

        // Application de la vélocité avec lissage et mise à jour de la rotation via le Rigidbody.
        _rb.linearVelocity = Vector3.Lerp(_rb.linearVelocity, targetVelocity, Time.fixedDeltaTime * accelerationSmoothness);
        _rb.MoveRotation(Quaternion.Euler(0f, _currentYaw, 0f));
    }
}
