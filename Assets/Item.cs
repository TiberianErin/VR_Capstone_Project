using UnityEngine;

/// <summary>Marks a physics object as grabbable by a VRHandGrabber.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Item : MonoBehaviour
{
    [Tooltip("Optional point to align with the hand when grabbed.")]
    public Transform grabPoint;

    [HideInInspector] public Rigidbody Body { get; private set; }
    [HideInInspector] public VRHandGrabber HeldBy { get; private set; }

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
    }

    public Transform AttachTransform
    {
        get { return grabPoint != null ? grabPoint : transform; }
    }

    public bool TryClaim(VRHandGrabber hand)
    {
        if (HeldBy != null && HeldBy != hand) return false;
        HeldBy = hand;
        return true;
    }

    public void Release(VRHandGrabber hand)
    {
        if (HeldBy == hand) HeldBy = null;
    }
}
