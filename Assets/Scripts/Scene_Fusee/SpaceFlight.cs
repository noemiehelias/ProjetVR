using UnityEngine;
//Test.
public class SpaceFlight : MonoBehaviour
{
    [SerializeField] Transform playerEyes;
    [SerializeField] float speed = 30f;
    [SerializeField] float ascendDescendSpeed = 20f;
    [SerializeField] float boostMultiplier = 3f;
    [SerializeField] float accelerationSmoothness = 3f;

    private Rigidbody _rb;
    private Vector2 _leftStick;
    private Vector2 _rightStick;
    private bool _isBoosting;
    public bool IsBoosting => _isBoosting;
    // Ajout pour le HUD.
    public bool IsMoving => _leftStick.magnitude > 0.1f || Mathf.Abs(_rightStick.y) > 0.1f || Mathf.Abs(_rightStick.x) > 0.1f;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    void Update()
    {
        if (playerEyes == null) return;

        // Lecture des joysticks.
        _leftStick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        _rightStick = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
        _isBoosting = OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger);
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

            // Si on utilise uniquement le joystick droit.
            if (Mathf.Abs(_rightStick.y) > 0.1f && Mathf.Abs(_leftStick.magnitude) < 0.1f)
            {
                currentSpeed = ascendDescendSpeed;
            }

            targetVelocity = finalDirection.normalized * currentSpeed;
        }

        _rb.linearVelocity = Vector3.Lerp(_rb.linearVelocity, targetVelocity, Time.fixedDeltaTime * accelerationSmoothness);
    }
}
