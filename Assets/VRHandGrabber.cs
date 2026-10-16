using UnityEngine;
using UnityEngine.XR;

/// <summary>Legacy-XR hand interaction for objects marked with Item.</summary>
public class VRHandGrabber : MonoBehaviour
{
    public XRNode controller = XRNode.RightHand;
    public float grabRadius = 0.18f;
    public LayerMask itemLayers = ~0;
    public bool useGrip = true;
    public bool useTrigger = true;

    private Item heldItem;
    private Rigidbody heldBody;
    private Rigidbody handBody;
    private Transform physicalHand;
    private Rigidbody trackedBody;
    private FixedJoint handFollowJoint;
    private Collider physicalCollider;
    private Collider[] playerColliders;
    private Vector3 trackedPosition;
    private Quaternion trackedRotation;
    private FixedJoint holdJoint;
    private Vector3 previousPosition;
    private Vector3 handVelocity;
    private bool wasPressed;

    void OnEnable()
    {
        previousPosition = transform.position;
        trackedPosition = transform.position;
        trackedRotation = transform.rotation;
        VRPlayer player = GetComponentInParent<VRPlayer>();
        if (player != null) playerColliders = player.GetComponentsInChildren<Collider>(true);
        GameObject target = new GameObject(name + " TrackedHandTarget");
        target.transform.SetParent(null, true);
        target.transform.SetPositionAndRotation(transform.position, transform.rotation);
        trackedBody = target.AddComponent<Rigidbody>();
        trackedBody.isKinematic = true;
        trackedBody.useGravity = false;
        GameObject proxy = new GameObject(name + " PhysicalHand");
        physicalHand = proxy.transform;
        physicalHand.SetParent(null, true);
        physicalHand.SetPositionAndRotation(transform.position, transform.rotation);
        handBody = proxy.AddComponent<Rigidbody>();
        handBody.isKinematic = true;
        handBody.useGravity = false;
        handBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        SphereCollider handCollider = proxy.AddComponent<SphereCollider>();
        handCollider.radius = 0.06f;
        physicalCollider = handCollider;
        if (playerColliders != null)
        {
            for (int i = 0; i < playerColliders.Length; i++)
                Physics.IgnoreCollision(physicalCollider, playerColliders[i], true);
        }
    }

    void Update()
    {
        trackedPosition = transform.position;
        trackedRotation = transform.rotation;
        handVelocity = (transform.position - previousPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        previousPosition = transform.position;

        bool pressed = IsGrabPressed();
        if (pressed && !wasPressed) TryGrab();
        else if (!pressed && wasPressed) Release();
        wasPressed = pressed;
    }

    void FixedUpdate()
    {
        if (handBody == null) return;
        trackedBody.MovePosition(trackedPosition);
        trackedBody.MoveRotation(trackedRotation);
        if (heldItem == null)
        {
            handBody.isKinematic = true;
            handBody.MovePosition(trackedPosition);
            handBody.MoveRotation(trackedRotation);
        }
    }

    bool IsGrabPressed()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(controller);
        if (!device.isValid) return false;

        bool value;
        if (useGrip && device.TryGetFeatureValue(CommonUsages.gripButton, out value) && value) return true;
        if (useTrigger && device.TryGetFeatureValue(CommonUsages.triggerButton, out value) && value) return true;
        return false;
    }

    void TryGrab()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius, itemLayers, QueryTriggerInteraction.Ignore);
        Item nearest = null;
        float nearestDistance = float.PositiveInfinity;

        for (int i = 0; i < hits.Length; i++)
        {
            Item item = hits[i].GetComponentInParent<Item>();
            if (item == null || item == heldItem || item.Body == null || (item.HeldBy != null && item.HeldBy != this)) continue;
            float distance = (item.AttachTransform.position - transform.position).sqrMagnitude;
            if (distance < nearestDistance) { nearest = item; nearestDistance = distance; }
        }

        if (nearest == null) return;
        if (!nearest.TryClaim(this)) return;
        heldItem = nearest;
        heldBody = nearest.Body;
        handBody.isKinematic = false;
        handBody.useGravity = false;
        handFollowJoint = physicalHand.gameObject.AddComponent<FixedJoint>();
        handFollowJoint.connectedBody = trackedBody;
        handFollowJoint.enableCollision = false;
        handFollowJoint.breakForce = Mathf.Infinity;
        handFollowJoint.breakTorque = Mathf.Infinity;
        heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        heldBody.velocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;
        holdJoint = physicalHand.gameObject.AddComponent<FixedJoint>();
        holdJoint.connectedBody = heldBody;
        holdJoint.autoConfigureConnectedAnchor = false;
        holdJoint.anchor = Vector3.zero;
        holdJoint.connectedAnchor = heldBody.transform.InverseTransformPoint(heldItem.AttachTransform.position);
        holdJoint.enableCollision = false;
        holdJoint.breakForce = Mathf.Infinity;
        holdJoint.breakTorque = Mathf.Infinity;
        Collider[] itemColliders = heldItem.GetComponentsInChildren<Collider>();
        for (int i = 0; i < itemColliders.Length; i++)
            Physics.IgnoreCollision(physicalCollider, itemColliders[i], true);
    }

    void Release()
    {
        if (heldBody == null) return;
        if (holdJoint != null) Destroy(holdJoint);
        if (handFollowJoint != null) Destroy(handFollowJoint);
        Collider[] itemColliders = heldItem.GetComponentsInChildren<Collider>();
        for (int i = 0; i < itemColliders.Length; i++)
            Physics.IgnoreCollision(physicalCollider, itemColliders[i], false);
        handBody.isKinematic = true;
        handBody.position = trackedPosition;
        handBody.rotation = trackedRotation;
        heldBody.velocity = handVelocity;
        heldBody.angularVelocity = Vector3.zero;
        heldItem.Release(this);
        heldItem = null;
        heldBody = null;
        holdJoint = null;
        handFollowJoint = null;
    }

    void OnDisable() { Release(); }

    void OnDestroy()
    {
        if (physicalHand != null) Destroy(physicalHand.gameObject);
        if (trackedBody != null) Destroy(trackedBody.gameObject);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
