using UnityEngine;

/// <summary>Use on a screw Rigidbody that keeps an Item immovable until unscrewed.</summary>
[RequireComponent(typeof(Rigidbody))]
public class ScrewHoldInPlace : MonoBehaviour
{
    public Item itemHeldInPlace;
    public Vector3 screwAxis = Vector3.forward;

    Rigidbody screwBody;

    void Awake()
    {
        screwBody = GetComponent<Rigidbody>();
        screwBody.isKinematic = true;
    }

    void Start()
    {
        if (itemHeldInPlace != null) itemHeldInPlace.AddHoldInPlaceConstraint(screwBody);
    }

    public void Unscrew()
    {
        if (screwBody != null) screwBody.isKinematic = false;
    }
}
