using UnityEngine;

public class ClampAboveGround : MonoBehaviour
{
    public float minY = 0.05f;

    void LateUpdate()
    {
        Vector3 p = transform.position;
        if (p.y < minY)
        {
            p.y = minY;
            transform.position = p;
        }
    }
}