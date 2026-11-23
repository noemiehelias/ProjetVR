using UnityEngine;

public class SpaceFlight : MonoBehaviour
{
    [SerializeField] Transform playerEyes;
    [SerializeField] float speed = 30f;
    [SerializeField] float ascendDescendSpeed = 20f;
    [SerializeField] float boostMultiplier = 3f;
    [SerializeField] float accelerationSmoothness = 3f;
    [SerializeField] float snapTurnAngle = 45f;
    [SerializeField] float snapThreshold = 0.8f;
    [SerializeField] float resetThreshold = 0.3f;
    [SerializeField] float snapDuration = 0.1f;

    private Rigidbody _rb;
    private Vector2 _leftStick;
    private Vector2 _rightStick;
    private bool _isBoosting;

    // Variables pour le Snap Turn.
    private bool _hasSnapped = false;
    private bool _isSnapping = false;
    private float _currentYaw = 0f;
    private float _targetYaw = 0f;

    public bool IsBoosting => _isBoosting;
    public bool IsMoving => _leftStick.magnitude > 0.1f || Mathf.Abs(_rightStick.y) > 0.1f || Mathf.Abs(_rightStick.x) > 0.1f;

    // Ajouts pour la vignette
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

        _leftStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        _rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
        _isBoosting = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger);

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

        Vector3 horizontalDir = (playerEyes.forward * _leftStick.y) + (playerEyes.right * _leftStick.x);
        Vector3 verticalDir = Vector3.up * _rightStick.y;
        Vector3 finalDirection = horizontalDir + verticalDir;
        Vector3 targetVelocity = Vector3.zero;

        if (finalDirection.magnitude > 0.1f)
        {
            float currentSpeed = _isBoosting ? speed * boostMultiplier : speed;

            if (Mathf.Abs(_rightStick.y) > 0.1f && Mathf.Abs(_leftStick.magnitude) < 0.1f)
            {
                currentSpeed = ascendDescendSpeed;
            }

            targetVelocity = finalDirection.normalized * currentSpeed;
        }

        _rb.linearVelocity = Vector3.Lerp(_rb.linearVelocity, targetVelocity, Time.fixedDeltaTime * accelerationSmoothness);
        _rb.MoveRotation(Quaternion.Euler(0f, _currentYaw, 0f));
    }
}
