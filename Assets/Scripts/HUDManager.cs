using UnityEngine;

public class HUDManager : MonoBehaviour
{
    // Le Canvas Group de la main gauche.
    public CanvasGroup leftHandHUD;
    // Le Canvas Group de la main droite.
    public CanvasGroup rightHandHUD;
    // Délai avant que le canvas disparait après le premier mouvement.
    public float hideDelay = 3f;
    // Vitesse du fondu.
    public float fadeSpeed = 2f;
    // Seuil de détection du premier mouvement.
    public float movementThreshold = 0.2f;

    // État Main Gauche.
    private bool _leftHasStarted = false;
    private float _leftTimer = 0f;
    private bool _leftIsHidden = false;

    // État Main Droite.
    private bool _rightHasStarted = false;
    private float _rightTimer = 0f;
    private bool _rightIsHidden = false;

    void Update()
    {
        // Main gauche.
        if (!_leftIsHidden)
        {
            if (!_leftHasStarted)
            {
                // Lecture du joystick gauche.
                if (OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick).magnitude > movementThreshold)
                {
                    _leftHasStarted = true;
                }
            }
            else
            {
                _leftTimer += Time.deltaTime;
                if (_leftTimer >= hideDelay)
                {
                    _leftIsHidden = true;
                }
            }
        }

        // Application du fondu pour la main gauche.
        if (leftHandHUD != null)
        {
            float leftTargetAlpha = _leftIsHidden ? 0f : 1f;
            leftHandHUD.alpha = Mathf.Lerp(leftHandHUD.alpha, leftTargetAlpha, Time.deltaTime * fadeSpeed);
        }

        // Main droite.
        if (!_rightIsHidden)
        {
            if (!_rightHasStarted)
            {
                // Lecture du joystick droit.
                if (OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).magnitude > movementThreshold)
                {
                    _rightHasStarted = true;
                }
            }
            else
            {
                _rightTimer += Time.deltaTime;
                if (_rightTimer >= hideDelay)
                {
                    _rightIsHidden = true;
                }
            }
        }

        // Application du fondu pour la main droite.
        if (rightHandHUD != null)
        {
            float rightTargetAlpha = _rightIsHidden ? 0f : 1f;
            rightHandHUD.alpha = Mathf.Lerp(rightHandHUD.alpha, rightTargetAlpha, Time.deltaTime * fadeSpeed);
        }
    }
}
