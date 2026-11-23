using UnityEngine;

// Flèche au bord du champ de vision qui indique la direction de la fusée tant qu'elle n'est pas
// devant le joueur, avec la distance. Elle disparaît quand on regarde vers la fusée.
// À placer sur un objet enfant de la caméra (CenterEyeAnchor), sans décalage ni rotation.
// Le modèle de la flèche pointe vers +X.
public class TargetIndicator : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Caméra du joueur (CenterEyeAnchor).")]
    [SerializeField] private Transform head;
    [Tooltip("Ce que la flèche montre (la fusée).")]
    [SerializeField] private Transform target;
    [SerializeField] private Transform arrow;
    [SerializeField] private TextMesh label;

    [Header("Placement")]
    [Tooltip("Distance devant les yeux (m) : assez près pour ne pas être cachée par le cockpit.")]
    [SerializeField] private float distance = 0.6f;
    [Tooltip("Écart de la flèche par rapport au centre de la vue (degrés).")]
    [SerializeField, Range(5f, 40f)] private float edgeAngle = 25f;
    [Tooltip("Quand la cible est plus près que cet angle du centre de la vue, la flèche se cache.")]
    [SerializeField, Range(5f, 60f)] private float hideAngle = 30f;
    [Tooltip("Rapidité avec laquelle la flèche suit la direction de la cible.")]
    [SerializeField] private float turnSmoothing = 12f;
    [Tooltip("Vitesse d'apparition et de disparition.")]
    [SerializeField] private float popSpeed = 6f;

    [Header("Texte")]
    [SerializeField] private string targetName = "Fusée";
    [Tooltip("Écart (m) entre le texte et la flèche, vers le centre de la vue.")]
    [SerializeField] private float labelOffset = 0.09f;

    private float currentAngle;
    private float visibility;
    private Vector3 arrowScale;
    private Vector3 labelScale;
    private bool initialized;
    private float nextLabelUpdate;

    private void LateUpdate()
    {
        Refresh(Time.deltaTime);
    }

    // Met à jour la flèche (public pour pouvoir la vérifier dans l'éditeur).
    public void Refresh(float dt)
    {
        if (head == null || target == null || arrow == null)
        {
            return;
        }

        Vector3 toTarget = target.position - head.position;
        Vector3 local = head.InverseTransformDirection(toTarget.normalized);
        bool show = Vector3.Angle(Vector3.forward, local) > hideAngle;

        // Direction de la cible projetée dans le plan de la vue (droite = 0°, haut = 90°).
        Vector2 screenDirection = new Vector2(local.x, local.y);
        if (local.z < 0f)
        {
            // Cible derrière le joueur : la flèche indique de quel côté se tourner (jamais vers le ciel).
            float side = Mathf.Abs(local.x) < 0.01f ? 1f : Mathf.Sign(local.x);
            screenDirection = new Vector2(side, Mathf.Clamp(local.y, -0.3f, 0.3f));
        }
        float targetAngle = Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg;

        if (!initialized)
        {
            arrowScale = arrow.localScale;
            labelScale = label != null ? label.transform.localScale : Vector3.one;
            currentAngle = targetAngle;
            initialized = true;
        }

        currentAngle = Mathf.LerpAngle(currentAngle, targetAngle, 1f - Mathf.Exp(-turnSmoothing * dt));
        visibility = Mathf.MoveTowards(visibility, show ? 1f : 0f, popSpeed * dt);

        float radians = currentAngle * Mathf.Deg2Rad;
        Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        float radius = distance * Mathf.Tan(edgeAngle * Mathf.Deg2Rad);

        arrow.localPosition = new Vector3(direction.x * radius, direction.y * radius, distance);
        arrow.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
        arrow.localScale = arrowScale * visibility;

        if (label != null)
        {
            float labelRadius = Mathf.Max(0f, radius - labelOffset);
            label.transform.localPosition = new Vector3(direction.x * labelRadius, direction.y * labelRadius, distance);
            label.transform.localRotation = Quaternion.identity;
            label.transform.localScale = labelScale * visibility;
            if (Time.unscaledTime >= nextLabelUpdate || dt >= 0.5f)
            {
                nextLabelUpdate = Time.unscaledTime + 0.1f;
                label.text = $"{targetName}\n{toTarget.magnitude:0} m";
            }
        }
    }
}
