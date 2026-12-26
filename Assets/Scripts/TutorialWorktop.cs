using System;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class TutorialWorktop : MonoBehaviour
{
    public static event Action<GrabbingItem> ItemPlaced;
    private BoxCollider surface;

    private void Awake() => surface = GetComponent<BoxCollider>();

    private void OnCollisionEnter(Collision collision) => CheckPlacement(collision);

    private void OnCollisionStay(Collision collision) => CheckPlacement(collision);

    private void CheckPlacement(Collision collision)
    {
        if (TutorialManager.Instance == null || !TutorialManager.Instance.IsRunning || collision.rigidbody == null)
            return;

        var item = collision.rigidbody.GetComponent<GrabbingItem>();
        if (item == null || (Grab.Instance != null && Grab.Instance.Item == item))
            return;

        float top = surface.center.y + surface.size.y * 0.5f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 point = transform.InverseTransformPoint(collision.GetContact(i).point);
            if (point.y >= top - 0.08f)
            {
                ItemPlaced?.Invoke(item);
                return;
            }
        }
    }
}
