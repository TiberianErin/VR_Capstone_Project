using UnityEngine;

/// <summary>Tracks screw rotation, its matching screw hole, and collider-based tool contact.</summary>
[RequireComponent(typeof(Rigidbody))]
public class ScrewHoldInPlace : MonoBehaviour
{
    public Item itemHeldInPlace;
    public Vector3 screwAxis = Vector3.forward;
    [Min(1f)] public float rotationSpeed = 180f;
    [Min(1f)] public float degreesToRelease = 360f;
    [Min(0f)] public float travelDistance = 0.04f;
    [Min(0f)] public float holeAttachDelay = 2f;

    Rigidbody screwBody;
    Item screwItem;
    Transform screwHole;
    Collider screwHoleCollider;
    Vector3 holePosition;
    Quaternion holeRotation;
    float rotatedDegrees;
    float holeTouchDuration;
    bool screwdriverContact;
    bool triggerHeld;
    bool affixedToHole = true;

    public bool IsBeingUnscrewed { get; private set; }
    public bool IsBeingScrewed { get; private set; }

    void Awake()
    {
        screwBody = GetComponent<Rigidbody>();
        screwItem = GetComponentInParent<Item>();
        screwBody.isKinematic = true;
        holePosition = transform.position;
        holeRotation = transform.rotation;
        CreateScrewHole();
    }

    void Start()
    {
        if (itemHeldInPlace != null) itemHeldInPlace.AddHoldInPlaceConstraint(screwBody);
    }

    void CreateScrewHole()
    {
        GameObject holeObject = new GameObject("Screwhole");
        screwHole = holeObject.transform;
        screwHole.SetParent(transform.parent, true);
        screwHole.SetPositionAndRotation(holePosition, holeRotation);

        Bounds bounds = default;
        Collider[] colliders = GetComponentsInChildren<Collider>();
        bool hasBounds = false;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null || !colliders[i].enabled) continue;
            if (!hasBounds)
            {
                bounds = colliders[i].bounds;
                hasBounds = true;
            }
            else bounds.Encapsulate(colliders[i].bounds);
        }

        BoxCollider holeBox = holeObject.AddComponent<BoxCollider>();
        holeBox.isTrigger = true;
        if (hasBounds)
        {
            holeBox.center = screwHole.InverseTransformPoint(bounds.center);
            Vector3 localSize = screwHole.InverseTransformVector(bounds.size);
            holeBox.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
        }
        else
        {
            holeBox.size = Vector3.one * 0.05f;
        }
        screwHoleCollider = holeBox;
    }

    public void Unscrew()
    {
        if (screwBody != null)
        {
            affixedToHole = false;
            screwBody.isKinematic = false;
        }
    }

    public void SetScrewdriverContact(bool touching, bool trigger)
    {
        screwdriverContact = touching;
        triggerHeld = trigger;
    }

    void Update()
    {
        IsBeingUnscrewed = false;
        IsBeingScrewed = false;

        if (!affixedToHole)
        {
            bool isHeldAsItem = screwItem != null && screwItem.HolderCount > 0;
            if (isHeldAsItem && CollidersOverlapHole()) holeTouchDuration += Time.deltaTime;
            else holeTouchDuration = 0f;

            if (holeTouchDuration >= holeAttachDelay)
                AttachToHole();
        }

        if (!screwdriverContact || screwBody == null) return;

        float maxDegrees = Mathf.Max(1f, degreesToRelease);
        float step = Mathf.Min(Mathf.Max(0f, rotationSpeed) * Time.deltaTime, maxDegrees);
        if (triggerHeld && affixedToHole && rotatedDegrees < maxDegrees)
        {
            float appliedStep = Mathf.Min(step, maxDegrees - rotatedDegrees);
            rotatedDegrees += appliedStep;
            transform.Rotate(screwAxis.normalized, appliedStep, Space.Self);
            transform.position -= transform.TransformDirection(screwAxis.normalized) *
                                  (travelDistance * appliedStep / maxDegrees);
            IsBeingUnscrewed = true;
            if (rotatedDegrees >= maxDegrees)
                Unscrew();
        }
        else if (!triggerHeld && affixedToHole && rotatedDegrees > 0f)
        {
            float appliedStep = Mathf.Min(step, rotatedDegrees);
            rotatedDegrees -= appliedStep;
            transform.Rotate(screwAxis.normalized, -appliedStep, Space.Self);
            IsBeingScrewed = true;
            if (rotatedDegrees <= 0f)
            {
                rotatedDegrees = 0f;
                LockScrewAtHole();
            }
        }
    }

    void AttachToHole()
    {
        holeTouchDuration = 0f;
        affixedToHole = true;
        LockScrewAtHole();
        if (screwItem != null && screwItem.HeldBy != null)
            screwItem.HeldBy.ReleaseHeldItem(screwItem);
        // Reassert the attached state after ReleaseHeldItem updates Rigidbody state.
        screwBody.isKinematic = true;
        screwBody.velocity = Vector3.zero;
        screwBody.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(holePosition, holeRotation);
    }

    void LockScrewAtHole()
    {
        if (itemHeldInPlace != null) itemHeldInPlace.AddHoldInPlaceConstraint(screwBody);
        if (screwItem != null) screwItem.AddHoldInPlaceConstraint(screwBody);
        screwBody.isKinematic = true;
        screwBody.velocity = Vector3.zero;
        screwBody.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(holePosition, holeRotation);
    }

    bool CollidersOverlapHole()
    {
        if (screwHoleCollider == null || !screwHoleCollider.enabled) return false;
        Collider[] colliders = GetComponentsInChildren<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider screwCollider = colliders[i];
            if (screwCollider == null || !screwCollider.enabled || screwCollider == screwHoleCollider ||
                !screwCollider.bounds.Intersects(screwHoleCollider.bounds)) continue;

            if (Physics.ComputePenetration(
                screwCollider, screwCollider.transform.position, screwCollider.transform.rotation,
                screwHoleCollider, screwHoleCollider.transform.position, screwHoleCollider.transform.rotation,
                out _, out _))
                return true;

            if (IsNonConvexMesh(screwCollider)) return true;
        }
        return false;
    }

    static bool IsNonConvexMesh(Collider collider)
    {
        MeshCollider mesh = collider as MeshCollider;
        return mesh != null && !mesh.convex;
    }
}
