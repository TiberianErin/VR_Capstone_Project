using UnityEngine;
using UnityEngine.XR;

public class VRPlayer : MonoBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;

    void Update()
    {
        // Head tracking
        UpdateNode(head, XRNode.Head);

        // Controller tracking
        UpdateNode(leftHand, XRNode.LeftHand);
        UpdateNode(rightHand, XRNode.RightHand);
    }

    void UpdateNode(Transform target, XRNode node)
    {
        if (target == null)
            return;

        VRHandGrabber handGrabber = target.GetComponent<VRHandGrabber>();
        if (handGrabber != null && handGrabber.IsHandLockedToItem)
            return;

        InputDevice device = InputDevices.GetDeviceAtXRNode(node);

        if (!device.isValid)
            return;

        // Position
        if (device.TryGetFeatureValue(
            CommonUsages.devicePosition,
            out Vector3 position))
        {
            target.localPosition = position;
        }

        // Rotation
        if (device.TryGetFeatureValue(
            CommonUsages.deviceRotation,
            out Quaternion rotation))
        {
            target.localRotation = rotation;
        }
    }

}
