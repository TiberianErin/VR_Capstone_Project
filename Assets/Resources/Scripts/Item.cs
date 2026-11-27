using System.Collections.Generic;
using UnityEngine;

/// <summary>Marks a physics object as grabbable by a VRHandGrabber.</summary>
[RequireComponent(typeof(Rigidbody))]
public class Item : MonoBehaviour
{
    public enum IntendedHand
    {
        Left,
        Right
    }

    [Header("Grab points")]
    [Tooltip("Legacy single point. New items can use the grab point list below.")]
    [System.NonSerialized] public Transform grabPoint;

    [Tooltip("Optional extra grab points. The closest point to the hand or ray hit is selected.")]
    public List<Transform> grabPoints = new List<Transform>();

    [Tooltip("When false, the item stays fixed and a grabbing hand locks to it instead.")]
    public bool IsMovable = true;

    [Header("Immovable constraints")]
    [Tooltip("When enabled, this item is immovable while any listed Rigidbody is kinematic. Non-kinematic or missing entries are removed automatically.")]
    public bool useHoldInPlaceConstraints;
    public List<Rigidbody> holdInPlaceConstraints = new List<Rigidbody>();

    [Tooltip("Allow a second hand to grab this item.")]
    public bool allowTwoHanded;
    [Tooltip("Make the hand's physics body dynamic while pulling this immovable item.")]
    public bool physicalHandsWhenPulled;

    [Header("Held hand alignment")]
    [Tooltip("Hand whose hold offsets are used without mirroring.")]
    public IntendedHand intendedHand = IntendedHand.Right;
    [Tooltip("Position offset of the item's grab point in hand-local space while held.")]
    public Vector3 holdPositionOffset;
    [Tooltip("Rotation offset of the item relative to the hand while held.")]
    public Vector3 holdRotationOffset;

    [Tooltip("Creates one short-range, shadow-free realtime point light for a candle or similar handheld light source.")]
    public bool emitHandheldLight;
    public Vector3 lightLocalPosition = new Vector3(0f, 0.25f, 0f);
    public Color lightColor = new Color(1f, 0.58f, 0.28f, 1f);
    [Min(0f)] public float lightRange = 3.5f;
    [Min(0f)] public float lightIntensity = 1.4f;
    [Range(0f, 0.25f)] public float lightFlickerAmount = 0.06f;
    [Min(0f)] public float lightFlickerSpeed = 7f;

    [Header("Hand pose overrides")]
    [Tooltip("When enabled, grip is constrained to this range while the item is held. Set both values equal to force one pose value.")]
    public bool overrideGrip;
    public float gripMin;
    public float gripMax = 1f;

    [Tooltip("When enabled, trigger is constrained to this range while the item is held. Set both values equal to force one pose value.")]
    public bool overrideTrigger;
    public float triggerMin;
    public float triggerMax = 1f;

    [HideInInspector] public Rigidbody Body { get; private set; }
    [HideInInspector] public VRHandGrabber HeldBy { get { return holders.Count > 0 ? holders[0] : null; } }
    private readonly List<VRHandGrabber> holders = new List<VRHandGrabber>(2);
    private Light handheldLight;
    private bool previousMovableState;
    private bool hadHoldConstraints;

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        previousMovableState = IsMovable;
        Body.isKinematic = !IsMovable;
        if (emitHandheldLight) CreateHandheldLight();
    }

    void Update()
    {
        if (useHoldInPlaceConstraints)
        {
            for (int i = holdInPlaceConstraints.Count - 1; i >= 0; i--)
            {
                Rigidbody constraint = holdInPlaceConstraints[i];
                if (constraint == null || !constraint.isKinematic)
                    holdInPlaceConstraints.RemoveAt(i);
            }

            hadHoldConstraints = holdInPlaceConstraints.Count > 0;
            IsMovable = !hadHoldConstraints;
        }

        if (previousMovableState != IsMovable)
        {
            if (holders.Count == 0) Body.isKinematic = !IsMovable;
            previousMovableState = IsMovable;
        }

        if (handheldLight == null) return;
        float flicker = Mathf.Sin(Time.time * lightFlickerSpeed) * 0.65f +
                        Mathf.Sin(Time.time * lightFlickerSpeed * 2.37f) * 0.35f;
        handheldLight.intensity = lightIntensity * (1f + flicker * lightFlickerAmount);
    }

    public void AddHoldInPlaceConstraint(Rigidbody constraint)
    {
        if (constraint == null) return;
        useHoldInPlaceConstraints = true;
        if (!holdInPlaceConstraints.Contains(constraint)) holdInPlaceConstraints.Add(constraint);
        hadHoldConstraints = true;
        IsMovable = false;
        if (Body != null && holders.Count == 0) Body.isKinematic = true;
    }

    void CreateHandheldLight()
    {
        GameObject lightObject = new GameObject(name + " Handheld Light");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = lightLocalPosition;

        handheldLight = lightObject.AddComponent<Light>();
        handheldLight.type = LightType.Point;
        handheldLight.color = lightColor;
        handheldLight.range = lightRange;
        handheldLight.intensity = lightIntensity;
        handheldLight.shadows = LightShadows.None;
        handheldLight.renderMode = LightRenderMode.ForceVertex;
    }

    public Transform AttachTransform
    {
        get { return grabPoint != null ? grabPoint : transform; }
    }

    public int HolderCount { get { return holders.Count; } }

    public bool CanBeGrabbedBy(VRHandGrabber hand)
    {
        if (holders.Contains(hand)) return true;
        return holders.Count == 0 || (allowTwoHanded && holders.Count < 2);
    }

    public Transform GetClosestGrabPoint(Vector3 referencePosition)
    {
        Transform closest = null;
        float closestDistance = float.PositiveInfinity;
        if (grabPoints != null)
        {
            for (int i = 0; i < grabPoints.Count; i++)
            {
                Transform point = grabPoints[i];
                if (point == null) continue;
                float distance = (point.position - referencePosition).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closest = point;
                    closestDistance = distance;
                }
            }
        }

        if (closest != null) return closest;
        return AttachTransform;
    }

    public bool TryClaim(VRHandGrabber hand)
    {
        if (holders.Contains(hand)) return true;
        if (!CanBeGrabbedBy(hand)) return false;
        holders.Add(hand);
        return true;
    }

    public void Release(VRHandGrabber hand)
    {
        holders.Remove(hand);
    }
}
