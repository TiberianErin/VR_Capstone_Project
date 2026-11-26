using UnityEngine;
using UnityEngine.XR;

/// <summary>Moves the player CharacterController using the left thumbstick and head direction.</summary>
[RequireComponent(typeof(CharacterController))]
public class VRLocomotion : MonoBehaviour
{
    public Transform cameraTransform;
    public float moveSpeed = 2f;
    public float deadZone = 0.15f;
    public float gravity = 9.81f;
    public float crouchSpeed = 1.5f;
    public float crouchAmount = 0.5f;
    public float crouchSmoothingSpeed = 10f;
    public float turnSpeed = 90f;
    public float turnSmoothingTime = 0.12f;

    private CharacterController characterController;
    private float verticalVelocity;
    private float standingHeight;
    private Vector3 standingCenter;
    private float crouchOffset;
    private float smoothedTurnInput;
    private float turnInputVelocity;

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        standingHeight = characterController.height;
        standingCenter = characterController.center;
    }

    void Update()
    {
        Vector2 rightStick = ReadThumbstick(XRNode.RightHand);
        UpdateCrouch(rightStick);
        UpdateTurn(rightStick.x);

        Vector2 stick = ReadThumbstick(XRNode.LeftHand);

        Transform view = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
        Vector3 horizontalMove = Vector3.zero;
        if (view != null && stick.sqrMagnitude >= deadZone * deadZone)
        {
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector2 movementInput = Vector2.ClampMagnitude(stick, 1f);
            horizontalMove = (right * movementInput.x + forward * movementInput.y) * moveSpeed;
        }

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity -= gravity * Time.deltaTime;

        Vector3 movement = horizontalMove + Vector3.up * verticalVelocity;
        characterController.Move(movement * Time.deltaTime);
    }

    Vector2 ReadThumbstick(XRNode hand)
    {
        Vector2 stick = Vector2.zero;
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid)
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick);
        return stick;
    }

    void UpdateCrouch(Vector2 stick)
    {

        if (Mathf.Abs(stick.y) > deadZone)
            crouchOffset = Mathf.Clamp(crouchOffset - stick.y * crouchSpeed * Time.deltaTime, 0f, crouchAmount);

        float targetHeight = Mathf.Max(characterController.radius * 2f, standingHeight - crouchOffset);
        float blend = Mathf.Clamp01(crouchSmoothingSpeed * Time.deltaTime);
        characterController.height = Mathf.Lerp(characterController.height, targetHeight, blend);
        Vector3 targetCenter = standingCenter - Vector3.up * (crouchOffset * 0.5f);
        characterController.center = Vector3.Lerp(characterController.center, targetCenter, blend);
    }

    void UpdateTurn(float turnInput)
    {
        if (Mathf.Abs(turnInput) < deadZone) turnInput = 0f;
        float smoothTime = Mathf.Max(0.0001f, turnSmoothingTime);
        smoothedTurnInput = Mathf.SmoothDamp(smoothedTurnInput, turnInput, ref turnInputVelocity, smoothTime);
        transform.Rotate(Vector3.up, smoothedTurnInput * turnSpeed * Time.deltaTime, Space.World);
    }
}
