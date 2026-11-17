using UnityEngine;

// Garde le joueur dans le cockpit quand il se déplace physiquement dans sa pièce.
// Le casque suit la tête du joueur dans la pièce réelle : sans ce script, faire quelques pas
// ferait sortir de l'hélicoptère. Ici, on peut se pencher librement dans la cabine
// (pour regarder en bas par exemple) ; si on va plus loin, le cockpit suit le joueur.
// Le cockpit se recentre aussi sous le joueur au lancement, quand on remet le casque
// et quand on recentre la vue (appui long sur le bouton Meta).
// À placer sur Cockpit_Helico, enfant direct du Camera Rig.
public class CockpitFollowHead : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Caméra du joueur (CenterEyeAnchor). Trouvée automatiquement si le champ est vide.")]
    [SerializeField] private Transform head;

    [Header("Zone libre dans la cabine (m, autour du centre du cockpit)")]
    [Tooltip("Distance autorisée vers la gauche et vers la droite.")]
    [SerializeField] private float halfWidth = 0.6f;
    [Tooltip("Distance autorisée vers l'avant (vers le tableau de bord).")]
    [SerializeField] private float frontLimit = 0.4f;
    [Tooltip("Distance autorisée vers l'arrière (vers la cloison).")]
    [SerializeField] private float backLimit = 0.5f;

    [Header("Recentrage")]
    [Tooltip("Durée (s) après le lancement pendant laquelle le cockpit se recentre sous le joueur.")]
    [SerializeField] private float initialRecenterDuration = 1f;

    private float recenterUntil;
    private bool listeningToRecenter;

    private void OnEnable()
    {
        recenterUntil = Time.time + initialRecenterDuration;
        OVRManager.HMDMounted += RequestRecenter;
    }

    private void OnDisable()
    {
        OVRManager.HMDMounted -= RequestRecenter;
        if (listeningToRecenter && OVRManager.display != null)
        {
            OVRManager.display.RecenteredPose -= RequestRecenter;
        }
        listeningToRecenter = false;
    }

    private void LateUpdate()
    {
        // OVRManager.display n'existe qu'une fois le casque initialisé.
        if (!listeningToRecenter && OVRManager.display != null)
        {
            OVRManager.display.RecenteredPose += RequestRecenter;
            listeningToRecenter = true;
        }

        if (Time.time < recenterUntil)
        {
            RecenterOnHead();
        }
        else
        {
            Follow();
        }
    }

    // Recentre le cockpit sous le joueur pendant un court instant (casque remis, vue recentrée).
    public void RequestRecenter()
    {
        recenterUntil = Time.time + 0.2f;
    }

    // Place le centre du cockpit exactement sous la tête du joueur.
    public void RecenterOnHead()
    {
        if (TryGetHeadInRig(out Vector3 headInRig))
        {
            transform.localPosition = new Vector3(headInRig.x, transform.localPosition.y, headInRig.z);
        }
    }

    // Si la tête sort de la zone libre, déplace le cockpit juste assez pour qu'elle y revienne.
    public void Follow()
    {
        if (!TryGetHeadInRig(out Vector3 headInRig))
        {
            return;
        }

        Vector3 position = transform.localPosition;
        float dx = headInRig.x - position.x;
        float dz = headInRig.z - position.z;
        position.x += dx - Mathf.Clamp(dx, -halfWidth, halfWidth);
        position.z += dz - Mathf.Clamp(dz, -backLimit, frontLimit);
        transform.localPosition = position;
    }

    // Position de la tête dans le repère du Camera Rig (le cockpit n'y est pas tourné).
    private bool TryGetHeadInRig(out Vector3 headInRig)
    {
        Transform rig = transform.parent;
        if (head == null)
        {
            // Champ vide : on prend la caméra du Camera Rig (disponible une fois le rig initialisé).
            OVRCameraRig cameraRig = GetComponentInParent<OVRCameraRig>();
            head = cameraRig != null ? cameraRig.centerEyeAnchor : null;
        }
        if (head == null || rig == null)
        {
            headInRig = Vector3.zero;
            return false;
        }
        headInRig = rig.InverseTransformPoint(head.position);
        return true;
    }
}
