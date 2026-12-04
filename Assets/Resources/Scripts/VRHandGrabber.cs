using UnityEngine;
using UnityEngine.XR;

/// <summary>Legacy-XR hand interaction for objects marked with Item.</summary>
public class VRHandGrabber : MonoBehaviour
{
    public XRNode controller = XRNode.RightHand;
    public float grabRadius = 0.18f;
    [Min(0f), Tooltip("Maximum distance for long-distance item grabbing.")]
    public float distanceGrabRange = 5f;
    [Tooltip("Radius around a ray hit to search for a nearby grabbable item.")]
    public float rayAssistRadius = 0.2f;
    public float rayWidth = 0.008f;
    public Color highlightColor = Color.yellow;
    public float highlightOutlineWidth = 0.02f;
    [Tooltip("Ray origin offset in this hand's local space.")]
    public Vector3 rayStartPosition;
    [Tooltip("Ray direction rotation offset relative to this hand's forward direction.")]
    public Vector3 rayStartRotation;
    public LayerMask itemLayers = ~0;
    public bool useGrip = true;
    public bool useTrigger = true;
    [Tooltip("Smoothing time for grip and trigger Animator values, in seconds.")]
    public float animatorParameterDampTime = 0.12f;
    [Tooltip("Maximum hand displacement while tugging an immovable item.")]
    public float immovableWiggleDistance = 0.035f;
    [Tooltip("Maximum hand rotation while tugging an immovable item.")]
    public float immovableWiggleAngle = 8f;
    [Tooltip("How quickly the hand eases toward the tugging offset.")]
    public float immovableWiggleSmoothing = 12f;
    [Tooltip("Time in seconds for a hand or item to ease between controller and held pose.")]
    public float holdTransitionDuration = 0.25f;

    private Item heldItem;
    private Rigidbody heldBody;
    private Transform heldGrabPoint;
    private bool isSecondaryHold;
    private bool heldAsStaticTarget;
    private CollisionDetectionMode heldBodyPreviousCollisionMode;
    private enum HoldTransition { None, ItemToHand, HandToItem, HandToController, HandReturnToController }
    private HoldTransition holdTransition;
    private float holdTransitionElapsed;
    private Vector3 transitionStartHandPosition;
    private Quaternion transitionStartHandRotation;
    private Vector3 transitionStartItemPosition;
    private Quaternion transitionStartItemRotation;
    private Vector3 lockedHandWigglePosition;
    private Quaternion lockedHandWiggleRotation = Quaternion.identity;
    private Vector3 appliedHoldPositionOffset;
    private Vector3 appliedHoldRotationOffset;
    private Rigidbody handBody;
    private Transform physicalHand;
    private Rigidbody trackedBody;
    private ConfigurableJoint handFollowJoint;
    private Collider physicalCollider;
    private Collider[] handColliders;
    private Collider[] playerColliders;
    private Vector3 trackedPosition;
    private Quaternion trackedRotation;
    private FixedJoint holdJoint;
    private Vector3 previousPosition;
    private Vector3 handVelocity;
    private bool wasPressed;
    private bool gripWasHeld;
    private bool triggerWasHeld;
    private Animator handAnimator;
    private LineRenderer grabRay;
    private Item rayTarget;
    private Vector3 rayTargetPoint;
    private Renderer[] highlightOutlines;
    private Material outlineMaterial;
    private static readonly int OutlineColorProperty = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineWidthProperty = Shader.PropertyToID("_OutlineWidth");

    public bool IsHandLockedToItem
    {
        get
        {
            if (heldItem == null)
                return holdTransition == HoldTransition.HandReturnToController;
            return heldItem != null &&
                   (UsesPhysicalHandPhysics || heldAsStaticTarget ||
                    holdTransition == HoldTransition.HandToItem ||
                    holdTransition == HoldTransition.HandToController ||
                    holdTransition == HoldTransition.HandReturnToController);
        }
    }

    public bool TriggerHeld { get; private set; }

    bool UsesPhysicalHandPhysics
    {
        get
        {
            return heldItem != null &&
                   (heldItem.HolderCount > 1 ||
                    (heldItem.IsMovable && heldItem.allowTwoHanded && heldItem.physicalHandsWhenPulled));
        }
    }

    static readonly int GripParameter = Animator.StringToHash("grip");
    static readonly int TriggerParameter = Animator.StringToHash("trigger");

    void OnEnable()
    {
        handAnimator = GetComponent<Animator>();
        if (handAnimator != null)
        {
            // The scene hand root owns the Animator parameters. Disable imported child
            // Animators so they cannot write competing poses to the same hand hierarchy.
            Animator[] childAnimators = GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < childAnimators.Length; i++)
            {
                if (childAnimators[i] != handAnimator && childAnimators[i].enabled)
                {
                    childAnimators[i].enabled = false;
                    Debug.Log(name + " disabled child Animator on " + childAnimators[i].name + " to avoid competing hand poses", this);
                }
            }
        }
        else
        {
            handAnimator = GetComponentInChildren<Animator>(true);
        }
        CreateGrabRay();
        previousPosition = transform.position;
        trackedPosition = transform.position;
        trackedRotation = transform.rotation;
        VRPlayer player = GetComponentInParent<VRPlayer>();
        if (player != null) playerColliders = player.GetComponentsInChildren<Collider>(true);
        handColliders = GetComponentsInChildren<Collider>(true);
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
        bool wasUsingPhysicalHandPhysics = UsesPhysicalHandPhysics;
        UpdateHeldItemMode();
        if (wasUsingPhysicalHandPhysics && heldItem != null && !UsesPhysicalHandPhysics &&
            !heldAsStaticTarget && holdTransition == HoldTransition.None)
            BeginHandReturnToController();

        if (holdTransition != HoldTransition.None)
            UpdateHoldTransition();
        else if (IsHandLockedToItem && !UsesPhysicalHandPhysics)
            UpdateLockedHandPose();

        if (holdTransition == HoldTransition.None && UsesPhysicalHandPhysics)
            GetControllerWorldPose(out trackedPosition, out trackedRotation);
        else if (holdTransition == HoldTransition.None)
        {
            trackedPosition = transform.position;
            trackedRotation = transform.rotation;
        }
        handVelocity = (transform.position - previousPosition) / Mathf.Max(Time.deltaTime, 0.0001f);
        previousPosition = transform.position;

        UpdateDistanceGrabRay();

        bool gripHeld = false;
        bool triggerHeld = false;
        InputDevice device = InputDevices.GetDeviceAtXRNode(controller);
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.gripButton, out gripHeld);
            device.TryGetFeatureValue(CommonUsages.triggerButton, out triggerHeld);
        }
        TriggerHeld = triggerHeld;
        if (gripHeld != gripWasHeld)
        {
            Debug.Log(name + " grip " + (gripHeld ? "held" : "released"), this);
            gripWasHeld = gripHeld;
        }
        if (triggerHeld != triggerWasHeld)
        {
            Debug.Log(name + " trigger " + (triggerHeld ? "held" : "released"), this);
            triggerWasHeld = triggerHeld;
        }

        bool pressed = (useGrip && gripHeld) || (useTrigger && triggerHeld);
        if (pressed && !wasPressed) TryGrab();
        else if (!pressed && wasPressed) Release();
        wasPressed = pressed;

        UpdateHeldItemAlignment();
        UpdateHandAnimator();
    }

    void CreateGrabRay()
    {
        if (grabRay != null) return;
        GameObject rayObject = new GameObject(name + " Grab Ray");
        rayObject.transform.SetParent(transform, false);
        grabRay = rayObject.AddComponent<LineRenderer>();
        grabRay.useWorldSpace = true;
        grabRay.positionCount = 2;
        grabRay.startWidth = rayWidth;
        grabRay.endWidth = rayWidth;
        grabRay.startColor = highlightColor;
        grabRay.endColor = highlightColor;
        grabRay.enabled = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) grabRay.material = new Material(shader);
    }

    void UpdateDistanceGrabRay()
    {
        if (grabRay == null) return;

        Vector3 origin = transform.TransformPoint(rayStartPosition);
        Vector3 direction = transform.TransformDirection(Quaternion.Euler(rayStartRotation) * Vector3.forward);
        float range = Mathf.Max(0f, distanceGrabRange);
        RaycastHit hit;
        Item candidate = null;
        Vector3 endPoint = origin + direction * range;
        if (range > 0f && Physics.Raycast(origin, direction, out hit, range, itemLayers, QueryTriggerInteraction.Ignore))
        {
            endPoint = hit.point;
            Item item = hit.collider.GetComponentInParent<Item>();
            if (IsAvailableItem(item))
                candidate = item;
            else if (item == null)
                candidate = FindAvailableItemNear(hit.point, out endPoint);
        }

        if (candidate != null)
        {
            float maxRangeSquared = range * range;
            Vector3 grabPoint = candidate.GetClosestGrabPoint(origin).position;
            if ((grabPoint - origin).sqrMagnitude > maxRangeSquared)
                candidate = null;
        }

        SetRayTarget(candidate, candidate != null ? endPoint : Vector3.zero);
        grabRay.startWidth = rayWidth;
        grabRay.endWidth = rayWidth;
        grabRay.startColor = highlightColor;
        grabRay.endColor = highlightColor;
        grabRay.SetPosition(0, origin);
        grabRay.SetPosition(1, endPoint);
        grabRay.enabled = heldItem == null && rayTarget != null;
    }

    void SetRayTarget(Item item, Vector3 point)
    {
        if (rayTarget == item)
        {
            rayTargetPoint = point;
            return;
        }
        ClearRayTarget();
        rayTarget = item;
        rayTargetPoint = point;
        if (rayTarget == null) return;

        Shader shader = Resources.Load<Shader>("EmissiveOutline");
        if (shader == null)
        {
            Debug.LogError("Could not load Resources/EmissiveOutline.shader; item outline highlight is unavailable.", this);
            return;
        }

        if (outlineMaterial == null) outlineMaterial = new Material(shader);
        outlineMaterial.SetColor(OutlineColorProperty, highlightColor);
        outlineMaterial.SetFloat(OutlineWidthProperty, highlightOutlineWidth);

        Renderer[] sourceRenderers = rayTarget.GetComponentsInChildren<Renderer>();
        System.Collections.Generic.List<Renderer> outlines = new System.Collections.Generic.List<Renderer>();
        for (int i = 0; i < sourceRenderers.Length; i++)
        {
            Renderer source = sourceRenderers[i];
            if (source is SkinnedMeshRenderer skinnedSource)
            {
                GameObject outlineObject = new GameObject(source.name + " Outline");
                outlineObject.transform.SetParent(source.transform, false);
                SkinnedMeshRenderer outline = outlineObject.AddComponent<SkinnedMeshRenderer>();
                outline.sharedMesh = skinnedSource.sharedMesh;
                outline.bones = skinnedSource.bones;
                outline.rootBone = skinnedSource.rootBone;
                outline.localBounds = skinnedSource.localBounds;
                outline.quality = skinnedSource.quality;
                outline.updateWhenOffscreen = skinnedSource.updateWhenOffscreen;
                outline.sharedMaterial = outlineMaterial;
                outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outline.receiveShadows = false;
                outlines.Add(outline);
            }
            else if (source is MeshRenderer meshSource)
            {
                MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
                if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;
                GameObject outlineObject = new GameObject(source.name + " Outline");
                outlineObject.transform.SetParent(source.transform, false);
                MeshFilter outlineFilter = outlineObject.AddComponent<MeshFilter>();
                outlineFilter.sharedMesh = sourceFilter.sharedMesh;
                MeshRenderer outline = outlineObject.AddComponent<MeshRenderer>();
                outline.sharedMaterial = outlineMaterial;
                outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outline.receiveShadows = false;
                outlines.Add(outline);
            }
        }
        highlightOutlines = outlines.ToArray();
    }

    Item FindAvailableItemNear(Vector3 point, out Vector3 itemPoint)
    {
        itemPoint = point;
        Collider[] nearbyColliders = Physics.OverlapSphere(point, Mathf.Max(0f, rayAssistRadius), itemLayers, QueryTriggerInteraction.Ignore);
        Item nearestItem = null;
        float nearestDistance = float.PositiveInfinity;
        Vector3 nearestPoint = point;
        for (int i = 0; i < nearbyColliders.Length; i++)
        {
            Collider collider = nearbyColliders[i];
            Item item = collider.GetComponentInParent<Item>();
            if (!IsAvailableItem(item)) continue;

            Vector3 candidatePoint = collider.ClosestPoint(point);
            float distance = (candidatePoint - point).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestItem = item;
                nearestDistance = distance;
                nearestPoint = candidatePoint;
            }
        }

        if (nearestItem != null) itemPoint = nearestPoint;
        return nearestItem;
    }

    bool IsAvailableItem(Item item)
    {
        return item != null && item.Body != null && item.CanBeGrabbedBy(this) && heldItem == null;
    }

    void ClearRayTarget()
    {
        if (highlightOutlines != null)
            for (int i = 0; i < highlightOutlines.Length; i++)
                if (highlightOutlines[i] != null) Destroy(highlightOutlines[i].gameObject);
        highlightOutlines = null;
        rayTarget = null;
        rayTargetPoint = Vector3.zero;
    }

    void UpdateHandAnimator()
    {
        if (handAnimator == null) return;

        InputDevice device = InputDevices.GetDeviceAtXRNode(controller);
        float grip = 0f;
        float trigger = 0f;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.grip, out grip);
            device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
        }

        grip = Mathf.Clamp01(grip);
        trigger = Mathf.Clamp01(trigger);
        if (heldItem == null && HasGrabbableItemInReach())
        {
            grip = -1f;
            trigger = 0f;
        }
        else if (heldItem != null)
        {
            if (heldItem.overrideGrip)
                grip = Mathf.Lerp(heldItem.gripMin, heldItem.gripMax, grip);
            if (heldItem.overrideTrigger)
                trigger = Mathf.Lerp(heldItem.triggerMin, heldItem.triggerMax, trigger);
        }

        float dampTime = Mathf.Max(0f, animatorParameterDampTime);
        handAnimator.SetFloat(GripParameter, grip, dampTime, Time.deltaTime);
        handAnimator.SetFloat(TriggerParameter, trigger, dampTime, Time.deltaTime);
    }

    bool HasGrabbableItemInReach()
    {
        if (rayTarget != null && rayTarget.Body != null && rayTarget.CanBeGrabbedBy(this)) return true;

        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius, itemLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Item item = hits[i].GetComponentInParent<Item>();
            if (item != null && item.Body != null && item.CanBeGrabbedBy(this)) return true;
        }
        return false;
    }

    void FixedUpdate()
    {
        if (handBody == null) return;
        trackedBody.MovePosition(trackedPosition);
        trackedBody.MoveRotation(trackedRotation);
        bool preserveHandPhysics = heldItem != null && !heldAsStaticTarget && handFollowJoint != null;
        if (heldItem == null || (heldAsStaticTarget && !UsesPhysicalHandPhysics) ||
            (holdTransition != HoldTransition.None && !preserveHandPhysics))
        {
            handBody.isKinematic = true;
            handBody.MovePosition(trackedPosition);
            handBody.MoveRotation(trackedRotation);
        }
    }

    void LateUpdate()
    {
        if (holdTransition == HoldTransition.None && UsesPhysicalHandPhysics && physicalHand != null)
            transform.SetPositionAndRotation(physicalHand.position, physicalHand.rotation);
    }

    void TryGrab()
    {
        if (rayTarget != null && rayTarget.Body != null && rayTarget.CanBeGrabbedBy(this))
        {
            GrabItem(rayTarget);
            return;
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius, itemLayers, QueryTriggerInteraction.Ignore);
        Item nearest = null;
        float nearestDistance = float.PositiveInfinity;

        for (int i = 0; i < hits.Length; i++)
        {
            Item item = hits[i].GetComponentInParent<Item>();
            if (item == null || item.Body == null || !item.CanBeGrabbedBy(this)) continue;
            float distance = (item.GetClosestGrabPoint(transform.position).position - transform.position).sqrMagnitude;
            if (distance < nearestDistance) { nearest = item; nearestDistance = distance; }
        }

        if (nearest == null) return;
        GrabItem(nearest);
    }

    void GrabItem(Item nearest)
    {
        bool alreadyHeld = nearest.HolderCount > 0;
        Vector3 grabReference = nearest == rayTarget ? rayTargetPoint : transform.position;
        if (!nearest.TryClaim(this)) return;
        ClearRayTarget();
        heldItem = nearest;
        heldBody = nearest.Body;
        heldGrabPoint = nearest.GetClosestGrabPoint(grabReference);
        heldBodyPreviousCollisionMode = heldBody.collisionDetectionMode;
        heldAsStaticTarget = !heldItem.IsMovable;
        if (heldAsStaticTarget || alreadyHeld)
        {
            if (heldAsStaticTarget || !alreadyHeld)
            {
                heldBody.isKinematic = true;
                heldBody.velocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            if (heldAsStaticTarget) ResetLockedHandWiggle();
            BeginHoldTransition(HoldTransition.HandToItem);
        }
        else
        {
            // Keep the item in place until it has eased into the tracked hand pose.
            heldBody.isKinematic = true;
            heldBody.velocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            BeginHoldTransition(HoldTransition.ItemToHand);
        }

        IgnoreHeldItemHandCollisions(true);
        IgnoreHeldItemPlayerCollisions(true);
    }

    void BeginMovableHold()
    {
        heldAsStaticTarget = false;
        heldBody.isKinematic = !heldItem.allowTwoHanded;
        if (heldItem.allowTwoHanded)
            heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        heldBody.velocity = Vector3.zero;
        heldBody.angularVelocity = Vector3.zero;

        AlignHeldItemToConfiguredPose();
        if (heldItem.allowTwoHanded)
            BeginPhysicalHandLinks();
    }

    void BeginPhysicalHandLinks()
    {
        if (handFollowJoint != null || holdJoint != null) return;
        physicalHand.SetPositionAndRotation(transform.position, transform.rotation);
        handBody.position = transform.position;
        handBody.rotation = transform.rotation;
        handBody.isKinematic = false;
        handBody.useGravity = false;
        handFollowJoint = physicalHand.gameObject.AddComponent<ConfigurableJoint>();
        handFollowJoint.connectedBody = trackedBody;
        handFollowJoint.enableCollision = false;
        handFollowJoint.breakForce = Mathf.Infinity;
        handFollowJoint.breakTorque = Mathf.Infinity;
        handFollowJoint.xMotion = ConfigurableJointMotion.Free;
        handFollowJoint.yMotion = ConfigurableJointMotion.Free;
        handFollowJoint.zMotion = ConfigurableJointMotion.Free;
        handFollowJoint.angularXMotion = ConfigurableJointMotion.Free;
        handFollowJoint.angularYMotion = ConfigurableJointMotion.Free;
        handFollowJoint.angularZMotion = ConfigurableJointMotion.Free;
        JointDrive positionDrive = new JointDrive
        {
            positionSpring = 1800f,
            positionDamper = 100f,
            maximumForce = 10000f
        };
        handFollowJoint.xDrive = positionDrive;
        handFollowJoint.yDrive = positionDrive;
        handFollowJoint.zDrive = positionDrive;
        handFollowJoint.rotationDriveMode = RotationDriveMode.Slerp;
        handFollowJoint.slerpDrive = positionDrive;
        handFollowJoint.targetRotation = Quaternion.identity;

        holdJoint = physicalHand.gameObject.AddComponent<FixedJoint>();
        holdJoint.connectedBody = heldBody;
        holdJoint.autoConfigureConnectedAnchor = false;
        holdJoint.anchor = GetEffectiveHoldPositionOffset();
        holdJoint.connectedAnchor = GetEffectiveGrabPointLocalPosition();
        holdJoint.enableCollision = false;
        holdJoint.breakForce = Mathf.Infinity;
        holdJoint.breakTorque = Mathf.Infinity;
    }

    void IgnoreHeldItemHandCollisions(bool ignore)
    {
        Collider[] itemColliders = heldItem.GetComponentsInChildren<Collider>();
        for (int i = 0; i < itemColliders.Length; i++)
        {
            Collider itemCollider = itemColliders[i];
            if (itemCollider == null) continue;
            if (physicalCollider != null && physicalCollider != itemCollider)
                Physics.IgnoreCollision(physicalCollider, itemCollider, ignore);
            if (handColliders != null)
                for (int j = 0; j < handColliders.Length; j++)
                    if (handColliders[j] != null && handColliders[j] != itemCollider)
                        Physics.IgnoreCollision(handColliders[j], itemCollider, ignore);
        }
    }

    void IgnoreHeldItemPlayerCollisions(bool ignore)
    {
        Collider[] itemColliders = heldItem.GetComponentsInChildren<Collider>();
        if (playerColliders == null) return;
        for (int i = 0; i < itemColliders.Length; i++)
        {
            Collider itemCollider = itemColliders[i];
            if (itemCollider == null) continue;
            for (int j = 0; j < playerColliders.Length; j++)
                if (playerColliders[j] != null && playerColliders[j] != itemCollider)
                    Physics.IgnoreCollision(playerColliders[j], itemCollider, ignore);
        }
    }

    void Release()
    {
        if (heldBody == null) return;
        bool returnHandToController = UsesPhysicalHandPhysics || heldAsStaticTarget ||
                                      holdTransition == HoldTransition.HandToItem ||
                                      holdTransition == HoldTransition.HandToController;
        if (holdJoint != null) Destroy(holdJoint);
        if (handFollowJoint != null) Destroy(handFollowJoint);
        IgnoreHeldItemHandCollisions(false);
        handBody.isKinematic = true;
        handBody.position = trackedPosition;
        handBody.rotation = trackedRotation;
        bool movableHandedItem = heldItem.IsMovable;
        heldItem.Release(this);
        bool itemStillHeld = heldItem.HolderCount > 0;
        if (!itemStillHeld) IgnoreHeldItemPlayerCollisions(false);
        if (!itemStillHeld && movableHandedItem && !heldAsStaticTarget)
        {
            heldBody.velocity = handVelocity;
            heldBody.angularVelocity = Vector3.zero;
        }
        if (!itemStillHeld)
        {
            heldBody.isKinematic = !heldItem.IsMovable;
            heldBody.collisionDetectionMode = heldBodyPreviousCollisionMode;
        }
        heldItem = null;
        heldBody = null;
        heldGrabPoint = null;
        heldAsStaticTarget = false;
        holdTransition = HoldTransition.None;
        holdJoint = null;
        handFollowJoint = null;
        if (returnHandToController && isActiveAndEnabled)
            BeginHandReturnToController();
    }

    public void ReleaseHeldItem(Item item)
    {
        if (item != null && heldItem == item) Release();
    }

    void UpdateHeldItemMode()
    {
        if (heldItem == null || heldBody == null) return;
        bool shouldBeStatic = !heldItem.IsMovable;
        if (shouldBeStatic == heldAsStaticTarget)
        {
            if (heldAsStaticTarget && UsesPhysicalHandPhysics && holdJoint == null && holdTransition == HoldTransition.None)
                BeginPhysicalHandLinks();
            else if (heldAsStaticTarget && !UsesPhysicalHandPhysics && holdJoint != null)
            {
                if (holdJoint != null) Destroy(holdJoint);
                if (handFollowJoint != null) Destroy(handFollowJoint);
                holdJoint = null;
                handFollowJoint = null;
                handBody.isKinematic = true;
                AlignHandToHeldItem();
            }
            return;
        }

        if (shouldBeStatic)
        {
            if (holdJoint != null) Destroy(holdJoint);
            if (handFollowJoint != null) Destroy(handFollowJoint);
            holdJoint = null;
            handFollowJoint = null;
            heldAsStaticTarget = true;
            heldBody.isKinematic = true;
            heldBody.velocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            handBody.isKinematic = true;
            ResetLockedHandWiggle();
            BeginHoldTransition(HoldTransition.HandToItem);
        }
        else
        {
            // Let the hand return to the real controller while the item eases toward it.
            if (holdJoint != null) Destroy(holdJoint);
            if (handFollowJoint != null) Destroy(handFollowJoint);
            holdJoint = null;
            handFollowJoint = null;
            heldAsStaticTarget = false;
            heldBody.isKinematic = true;
            heldBody.velocity = Vector3.zero;
            heldBody.angularVelocity = Vector3.zero;
            handBody.isKinematic = true;
            BeginHoldTransition(HoldTransition.HandToController);
        }
    }

    void BeginHoldTransition(HoldTransition transition)
    {
        holdTransition = transition;
        holdTransitionElapsed = 0f;
        transitionStartHandPosition = transform.position;
        transitionStartHandRotation = transform.rotation;
        transitionStartItemPosition = heldBody.position;
        transitionStartItemRotation = heldBody.rotation;
    }

    void BeginHandReturnToController()
    {
        holdTransition = HoldTransition.HandReturnToController;
        holdTransitionElapsed = 0f;
        transitionStartHandPosition = transform.position;
        transitionStartHandRotation = transform.rotation;
        ResetLockedHandWiggle();
    }

    void UpdateHoldTransition()
    {
        holdTransitionElapsed += Time.deltaTime;
        float duration = Mathf.Max(0f, holdTransitionDuration);
        float t = duration <= 0f ? 1f : Mathf.Clamp01(holdTransitionElapsed / duration);

        if (holdTransition == HoldTransition.HandReturnToController)
        {
            GetControllerWorldPose(out Vector3 returnPosition, out Quaternion returnRotation);
            trackedPosition = returnPosition;
            trackedRotation = returnRotation;
            transform.SetPositionAndRotation(
                Vector3.Lerp(transitionStartHandPosition, returnPosition, t),
                Quaternion.Slerp(transitionStartHandRotation, returnRotation, t));
            if (t >= 1f)
            {
                transform.SetPositionAndRotation(returnPosition, returnRotation);
                holdTransition = HoldTransition.None;
            }
            return;
        }

        if (holdTransition == HoldTransition.HandToItem)
        {
            GetControllerWorldPose(out trackedPosition, out trackedRotation);
            GetLockedHandPose(out Vector3 targetPosition, out Quaternion targetRotation);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transitionStartHandPosition, targetPosition, t),
                Quaternion.Slerp(transitionStartHandRotation, targetRotation, t));

            // A second hand must ease onto the existing item pose. Moving the item
            // toward this hand here would pull it away from the first hand.
            if (!heldAsStaticTarget && heldItem.HolderCount <= 1)
            {
                GetHeldItemPose(transform.position, transform.rotation, out Vector3 itemTargetPosition, out Quaternion itemTargetRotation);
                heldBody.transform.SetPositionAndRotation(
                    Vector3.Lerp(transitionStartItemPosition, itemTargetPosition, t),
                    Quaternion.Slerp(transitionStartItemRotation, itemTargetRotation, t));
            }
        }
        else
        {
            Vector3 handTargetPosition;
            Quaternion handTargetRotation;
            if (holdTransition == HoldTransition.HandToController)
            {
                GetControllerWorldPose(out handTargetPosition, out handTargetRotation);
                trackedPosition = handTargetPosition;
                trackedRotation = handTargetRotation;
            }
            else if (holdTransition == HoldTransition.ItemToHand)
            {
                GetControllerWorldPose(out trackedPosition, out trackedRotation);
                handTargetPosition = transform.position;
                handTargetRotation = transform.rotation;
            }
            else
            {
                handTargetPosition = transform.position;
                handTargetRotation = transform.rotation;
            }

            if (holdTransition == HoldTransition.HandToController)
            {
                transform.SetPositionAndRotation(
                    Vector3.Lerp(transitionStartHandPosition, handTargetPosition, t),
                    Quaternion.Slerp(transitionStartHandRotation, handTargetRotation, t));
            }

            physicalHand.SetPositionAndRotation(transform.position, transform.rotation);
            if (holdTransition != HoldTransition.HandToController || heldItem.HolderCount <= 1)
            {
                GetHeldItemPose(transform.position, transform.rotation, out Vector3 itemTargetPosition, out Quaternion itemTargetRotation);
                heldBody.transform.SetPositionAndRotation(
                    Vector3.Lerp(transitionStartItemPosition, itemTargetPosition, t),
                    Quaternion.Slerp(transitionStartItemRotation, itemTargetRotation, t));
            }
        }

        if (t >= 1f)
        {
            if (heldItem.HolderCount > 1 && holdTransition == HoldTransition.HandToItem)
            {
                GetLockedHandPose(out Vector3 secondHandPosition, out Quaternion secondHandRotation);
                transform.SetPositionAndRotation(secondHandPosition, secondHandRotation);
                physicalHand.SetPositionAndRotation(secondHandPosition, secondHandRotation);
                handBody.position = secondHandPosition;
                handBody.rotation = secondHandRotation;
                holdTransition = HoldTransition.None;
                BeginPhysicalHandLinks();
                return;
            }

            if (heldItem.HolderCount > 1 &&
                (holdTransition == HoldTransition.HandToController || holdTransition == HoldTransition.ItemToHand))
            {
                Vector3 handTargetPosition;
                Quaternion handTargetRotation;
                if (holdTransition == HoldTransition.ItemToHand)
                    GetLockedHandPose(out handTargetPosition, out handTargetRotation);
                else
                    GetControllerWorldPose(out handTargetPosition, out handTargetRotation);

                transform.SetPositionAndRotation(handTargetPosition, handTargetRotation);
                GetControllerWorldPose(out trackedPosition, out trackedRotation);
                trackedBody.position = trackedPosition;
                trackedBody.rotation = trackedRotation;
                physicalHand.SetPositionAndRotation(handTargetPosition, handTargetRotation);
                handBody.position = handTargetPosition;
                handBody.rotation = handTargetRotation;
                holdTransition = HoldTransition.None;
                if (heldItem.IsMovable)
                {
                    heldBody.isKinematic = false;
                    heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                }
                BeginPhysicalHandLinks();
                return;
            }

            Vector3 targetPosition;
            Quaternion targetRotation;
            if (holdTransition == HoldTransition.HandToItem)
                GetLockedHandPose(out targetPosition, out targetRotation);
            else
            {
                if (holdTransition == HoldTransition.HandToController)
                    GetControllerWorldPose(out targetPosition, out targetRotation);
                else
                {
                    targetPosition = transform.position;
                    targetRotation = transform.rotation;
                }

                transform.SetPositionAndRotation(targetPosition, targetRotation);
                physicalHand.SetPositionAndRotation(targetPosition, targetRotation);
                GetHeldItemPose(targetPosition, targetRotation, out Vector3 itemPosition, out Quaternion itemRotation);
                heldBody.transform.SetPositionAndRotation(itemPosition, itemRotation);
                CompleteTransitionToMovable();
                return;
            }

            transform.SetPositionAndRotation(targetPosition, targetRotation);
            holdTransition = HoldTransition.None;
            if (heldAsStaticTarget)
            {
                if (UsesPhysicalHandPhysics) BeginPhysicalHandLinks();
            }
            else if (heldItem.HolderCount > 1)
            {
                BeginPhysicalHandLinks();
            }
            else
            {
                CompleteTransitionToMovable();
            }
        }
    }

    void CompleteTransitionToMovable()
    {
        holdTransition = HoldTransition.None;
        heldAsStaticTarget = false;
        trackedPosition = transform.position;
        trackedRotation = transform.rotation;
        trackedBody.position = trackedPosition;
        trackedBody.rotation = trackedRotation;
        physicalHand.SetPositionAndRotation(trackedPosition, trackedRotation);
        handBody.position = trackedPosition;
        handBody.rotation = trackedRotation;
        if (heldItem.IsMovable) heldBody.isKinematic = !heldItem.allowTwoHanded;
        if (heldItem.HolderCount > 1)
        {
            heldBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            BeginPhysicalHandLinks();
        }
        else
        {
            BeginMovableHold();
        }
    }

    void AlignHandToHeldItem()
    {
        GetLockedHandPose(out Vector3 handPosition, out Quaternion handRotation);
        transform.SetPositionAndRotation(handPosition, handRotation);
    }

    void GetLockedHandPose(out Vector3 handPosition, out Quaternion handRotation)
    {
        Vector3 rotationOffset = GetEffectiveHoldRotationOffset();
        handRotation = heldItem.transform.rotation * GetEffectiveGrabPointLocalRotation() * Quaternion.Inverse(Quaternion.Euler(rotationOffset));
        handPosition = GetEffectiveGrabPointWorldPosition() - handRotation * GetEffectiveHoldPositionOffset();
    }

    void GetControllerWorldPose(out Vector3 position, out Quaternion rotation)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(controller);
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 localPosition) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion localRotation))
        {
            Transform parent = transform.parent;
            position = parent != null ? parent.TransformPoint(localPosition) : localPosition;
            rotation = parent != null ? parent.rotation * localRotation : localRotation;
            return;
        }

        position = transform.position;
        rotation = transform.rotation;
    }

    void GetHeldItemPose(Vector3 handPosition, Quaternion handRotation, out Vector3 itemPosition, out Quaternion itemRotation)
    {
        itemRotation = handRotation * Quaternion.Euler(GetEffectiveHoldRotationOffset()) * Quaternion.Inverse(GetEffectiveGrabPointLocalRotation());
        Vector3 currentAttachOffset = GetEffectiveGrabPointWorldPosition() - heldBody.transform.position;
        Vector3 rotatedAttachOffset = itemRotation * Quaternion.Inverse(heldBody.rotation) * currentAttachOffset;
        itemPosition = handPosition + handRotation * GetEffectiveHoldPositionOffset() - rotatedAttachOffset;
    }

    Vector3 GetEffectiveGrabPointLocalPosition()
    {
        Vector3 localPosition = heldBody.transform.InverseTransformPoint(CurrentAttachTransform.position);
        if (!IsIntendedHand()) localPosition.x = -localPosition.x;
        return localPosition;
    }

    Quaternion GetEffectiveGrabPointLocalRotation()
    {
        Quaternion localRotation = Quaternion.Inverse(heldBody.transform.rotation) * CurrentAttachTransform.rotation;
        if (!IsIntendedHand())
            localRotation = new Quaternion(localRotation.x, -localRotation.y, -localRotation.z, localRotation.w);
        return localRotation;
    }

    Vector3 GetEffectiveGrabPointWorldPosition()
    {
        return heldBody.transform.TransformPoint(GetEffectiveGrabPointLocalPosition());
    }

    void UpdateLockedHandPose()
    {
        AlignHandToHeldItem();
        Vector3 lockedPosition = transform.position;
        Quaternion lockedRotation = transform.rotation;

        Vector3 targetPositionWiggle = Vector3.zero;
        Quaternion targetRotationWiggle = Quaternion.identity;
        InputDevice device = InputDevices.GetDeviceAtXRNode(controller);
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 controllerLocalPosition) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion controllerLocalRotation))
        {
            Transform parent = transform.parent;
            Vector3 controllerWorldPosition = parent != null ? parent.TransformPoint(controllerLocalPosition) : controllerLocalPosition;
            Quaternion controllerWorldRotation = parent != null ? parent.rotation * controllerLocalRotation : controllerLocalRotation;
            targetPositionWiggle = Vector3.ClampMagnitude(controllerWorldPosition - lockedPosition, Mathf.Max(0f, immovableWiggleDistance));

            Quaternion attemptedRotation = controllerWorldRotation * Quaternion.Inverse(lockedRotation);
            targetRotationWiggle = Quaternion.RotateTowards(
                Quaternion.identity,
                attemptedRotation,
                Mathf.Max(0f, immovableWiggleAngle));
        }

        float blend = 1f - Mathf.Exp(-Mathf.Max(0f, immovableWiggleSmoothing) * Time.deltaTime);
        lockedHandWigglePosition = Vector3.Lerp(lockedHandWigglePosition, targetPositionWiggle, blend);
        lockedHandWiggleRotation = Quaternion.Slerp(lockedHandWiggleRotation, targetRotationWiggle, blend);
        transform.SetPositionAndRotation(
            lockedPosition + lockedHandWigglePosition,
            lockedHandWiggleRotation * lockedRotation);
    }

    void ResetLockedHandWiggle()
    {
        lockedHandWigglePosition = Vector3.zero;
        lockedHandWiggleRotation = Quaternion.identity;
    }

    void UpdateHeldItemAlignment()
    {
        if (heldItem == null || heldBody == null || physicalHand == null) return;
        if (heldAsStaticTarget || holdTransition != HoldTransition.None) return;
        if (!heldItem.allowTwoHanded)
        {
            AlignHeldItemToConfiguredPose();
            return;
        }
        Vector3 positionOffset = GetEffectiveHoldPositionOffset();
        Vector3 rotationOffset = GetEffectiveHoldRotationOffset();
        if (appliedHoldPositionOffset == positionOffset &&
            appliedHoldRotationOffset == rotationOffset) return;

        AlignHeldItemToConfiguredPose();
        if (holdJoint != null)
        {
            holdJoint.anchor = positionOffset;
            holdJoint.connectedAnchor = GetEffectiveGrabPointLocalPosition();
        }
    }

    void AlignHeldItemToConfiguredPose()
    {
        Transform handPose = UsesPhysicalHandPhysics ? physicalHand : transform;
        GetHeldItemPose(handPose.position, handPose.rotation, out Vector3 itemPosition, out Quaternion itemRotation);
        heldBody.transform.SetPositionAndRotation(itemPosition, itemRotation);
        appliedHoldPositionOffset = GetEffectiveHoldPositionOffset();
        appliedHoldRotationOffset = GetEffectiveHoldRotationOffset();
    }

    Vector3 GetEffectiveHoldPositionOffset()
    {
        Vector3 offset = heldItem.holdPositionOffset;
        return IsIntendedHand() ? offset : new Vector3(-offset.x, offset.y, offset.z);
    }

    Transform CurrentAttachTransform
    {
        get { return heldGrabPoint != null ? heldGrabPoint : heldItem.AttachTransform; }
    }

    Vector3 GetEffectiveHoldRotationOffset()
    {
        Vector3 offset = heldItem.holdRotationOffset;
        return IsIntendedHand() ? offset : new Vector3(offset.x, -offset.y, -offset.z);
    }

    bool IsIntendedHand()
    {
        return (controller == XRNode.LeftHand && heldItem.intendedHand == Item.IntendedHand.Left) ||
               (controller == XRNode.RightHand && heldItem.intendedHand == Item.IntendedHand.Right);
    }

    void OnDisable()
    {
        Release();
        ClearRayTarget();
        if (grabRay != null) grabRay.enabled = false;
    }

    void OnDestroy()
    {
        ClearRayTarget();
        if (physicalHand != null) Destroy(physicalHand.gameObject);
        if (trackedBody != null) Destroy(trackedBody.gameObject);
        if (outlineMaterial != null) Destroy(outlineMaterial);
        if (grabRay != null)
        {
            if (grabRay.material != null) Destroy(grabRay.material);
            Destroy(grabRay.gameObject);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}
