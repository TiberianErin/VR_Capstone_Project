using UnityEngine;
using UnityEngine.XR;

/// <summary>Rolls the player's locomotion body using the left thumbstick.</summary>
[RequireComponent(typeof(Rigidbody))]
public class VRLocomotion : MonoBehaviour
{
    public Transform cameraTransform;
    public float rollTorque = 14f;
    public float deadZone = 0.15f;

    private Rigidbody body;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        Vector2 stick;
        if (!leftHand.isValid || !leftHand.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick)) return;
        if (stick.sqrMagnitude < deadZone * deadZone) return;

        Transform view = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
        if (view == null) return;

        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(view.right, Vector3.up).normalized;
        Vector3 direction = (right * stick.x + forward * stick.y);
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

        // A ball rolls in the direction of travel around the perpendicular horizontal axis.
        Vector3 rollAxis = Vector3.Cross(Vector3.up, direction);
        body.AddTorque(rollAxis * (rollTorque * Mathf.Clamp01(stick.magnitude)), ForceMode.Acceleration);
    }
}
