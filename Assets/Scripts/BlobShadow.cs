using UnityEngine;

// Cheap dark patch under the car for Lite/Low tiers, where real shadows are off.
public class BlobShadow : MonoBehaviour
{
    public static bool On = true;   // set by TierManager
    public Transform car;
    Renderer rend;

    void Awake() => rend = GetComponent<Renderer>();

    void LateUpdate()
    {
        bool hit = Physics.Raycast(car.position + Vector3.up, Vector3.down, out RaycastHit h, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        rend.enabled = On && hit;
        if (!rend.enabled) return;
        transform.SetPositionAndRotation(h.point + h.normal * 0.03f,
            Quaternion.LookRotation(Vector3.ProjectOnPlane(car.forward, h.normal), h.normal));
    }
}
