using UnityEngine;

/// <summary>Unscrews ScrewHoldInPlace components when a held screwdriver is twisted against them.</summary>
public class Screwdriver : MonoBehaviour
{
    [Min(1f)] public float degreesToUnscrew = 360f;

    Item screwdriverItem;
    ScrewHoldInPlace currentScrew;
    Quaternion previousRotation;
    float accumulatedTwist;

    void Awake()
    {
        screwdriverItem = GetComponentInParent<Item>();
    }

    void OnTriggerEnter(Collider other)
    {
        ScrewHoldInPlace screw = other.GetComponentInParent<ScrewHoldInPlace>();
        if (screw == null || currentScrew == screw) return;
        currentScrew = screw;
        previousRotation = transform.rotation;
        accumulatedTwist = 0f;
    }

    void OnTriggerStay(Collider other)
    {
        if (currentScrew == null || other.GetComponentInParent<ScrewHoldInPlace>() != currentScrew) return;
        if (screwdriverItem == null || screwdriverItem.HolderCount == 0)
        {
            previousRotation = transform.rotation;
            return;
        }

        Quaternion delta = transform.rotation * Quaternion.Inverse(previousRotation);
        delta.ToAngleAxis(out float angle, out Vector3 axis);
        Vector3 worldScrewAxis = currentScrew.transform.TransformDirection(currentScrew.screwAxis.normalized);
        float signedAngle = Vector3.Dot(axis, worldScrewAxis) < 0f ? -angle : angle;
        accumulatedTwist += signedAngle;
        previousRotation = transform.rotation;

        if (Mathf.Abs(accumulatedTwist) >= Mathf.Max(1f, degreesToUnscrew))
        {
            currentScrew.Unscrew();
            currentScrew = null;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (currentScrew != null && other.GetComponentInParent<ScrewHoldInPlace>() == currentScrew)
            currentScrew = null;
    }
}
