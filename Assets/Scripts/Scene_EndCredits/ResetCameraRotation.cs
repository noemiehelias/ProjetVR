using UnityEngine;

[RequireComponent(typeof(OVRCameraRig))]
public class ResetCameraRotation : MonoBehaviour
{
    // Référence à CameraRig.
    private OVRCameraRig _cameraRig;
    // Direction originale de la caméra pour la scène.
    private Vector3 _desiredForward;
    // Si la caméra est alignée.
    private bool _hasAligned;

    private void Awake()
    {
        _cameraRig = GetComponent<OVRCameraRig>();

        Vector3 rawForward = transform.forward;
        rawForward.y = 0f;
        _desiredForward = rawForward.sqrMagnitude > 0.0001f ? rawForward.normalized : Vector3.forward;
    }

    private void OnEnable()
    {
        _hasAligned = false;
        if (_cameraRig != null)
        {
            _cameraRig.UpdatedAnchors += OnUpdatedAnchors;
        }
    }

    private void OnDisable()
    {
        if (_cameraRig != null)
        {
            _cameraRig.UpdatedAnchors -= OnUpdatedAnchors;
        }
    }

    private void OnUpdatedAnchors(OVRCameraRig rig)
    {
        if (_hasAligned || rig == null || rig.centerEyeAnchor == null)
        {
            return;
        }

        Vector3 currentForward = rig.centerEyeAnchor.forward;
        currentForward.y = 0f;

        if (currentForward.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float yawDelta = Vector3.SignedAngle(currentForward.normalized, _desiredForward, Vector3.up);
        transform.Rotate(0f, yawDelta, 0f, Space.World);
        _hasAligned = true;
    }
}
