using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class FollowFeet : MonoBehaviour
{
    public float playerHeight = 0f;
    [Range(-1.0f, 0.0f)]
    public float heightMult = -0.4f;
    public float followSpeed = 10f;
    public float crouchSpeed = 1.5f;
    public float crouchAmount = 0.5f;
    private Transform skull;
    private Transform feet;
    private string feetName = "PlayerLocoball";
    private Vector3 followOffset;
    private float crouchOffset;

    // Start is called before the first frame update
    void Start()
    {
        skull = transform;
        Transform[] candidates = skull.root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].name == feetName)
            {
                feet = candidates[i];
                break;
            }
        }

        if (feet == null)
        {
            enabled = false;
            return;
        }

        followOffset = transform.localPosition - feet.localPosition;
        if (playerHeight == 0f) playerHeight = Mathf.Abs(feet.localPosition.y - transform.localPosition.y);
    }

    // Update is called once per frame
    void Update()
    {
        if (feet == null) return;
        InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        Vector2 stick;
        if (device.isValid && device.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick) && Mathf.Abs(stick.y) > 0.15f)
            crouchOffset = Mathf.Clamp(crouchOffset + stick.y * crouchSpeed * Time.deltaTime, -crouchAmount, 0f);

        Vector3 target = feet.localPosition + followOffset;
        target.y += crouchOffset;
        transform.localPosition = Vector3.Lerp(transform.localPosition, target, followSpeed * Time.deltaTime);
    }
}
