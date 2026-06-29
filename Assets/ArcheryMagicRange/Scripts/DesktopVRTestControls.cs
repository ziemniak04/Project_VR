using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

public class DesktopVRTestControls : MonoBehaviour
{
    [SerializeField] private bool desktopModeEnabled = false;
    [SerializeField] private bool desktopFallbackWithoutTrackedXR = false;
    [SerializeField] private bool autoDisableWhenTrackedXR = true;
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float moveSpeed = 3.4f;
    [SerializeField] private float sprintMultiplier = 2.0f;
    [SerializeField] private float verticalSpeed = 2.0f;
    [SerializeField] private float bowForwardDistance = 1.65f;
    [SerializeField] private float bowHorizontalOffset = -0.78f;
    [SerializeField] private float bowVerticalOffset = -0.48f;
    [SerializeField] private float handSteerSpeed = 1.05f;
    [SerializeField] private float handDepthStep = 0.16f;
    [SerializeField] private float maxHandOffset = 0.85f;
    [SerializeField] private float drawSpeed = 1.35f;

    private Transform xrOrigin;
    private Transform cameraTransform;
    private Transform leftHand;
    private Transform rightHand;
    private Transform bowTransform;
    private VRBowShooter bowShooter;
    private XRInteractionSimulator interactionSimulator;

    private Transform originalBowParent;
    private Vector3 originalBowLocalPosition;
    private Quaternion originalBowLocalRotation;
    private bool cachedBowPose;

    private float yaw;
    private float pitch;
    private float drawAmount;
    private Vector3 handOffset;
    private bool wasDrawing;
    private bool hasInitializedView;
    private bool manualDesktopModeOverride;
    private float xrModePollTimer;
    private static readonly List<XRInputDevice> xrDevices = new List<XRInputDevice>();

    public bool DesktopModeEnabled => desktopModeEnabled;

    public void Configure(Transform origin, Transform camera, Transform leftController, Transform rightController, VRBowShooter shooter, XRInteractionSimulator simulator)
    {
        xrOrigin = origin;
        cameraTransform = camera;
        leftHand = leftController;
        rightHand = rightController;
        bowShooter = shooter;
        bowTransform = shooter != null ? shooter.transform : null;
        interactionSimulator = simulator;
        CacheBowPose();
        InitializeViewAngles();
        manualDesktopModeOverride = false;
        desktopFallbackWithoutTrackedXR = false;
        SetDesktopMode(false);
    }

    private void OnEnable()
    {
        SetDesktopMode(false);
    }

    private void Update()
    {
        if (!desktopModeEnabled || cameraTransform == null || xrOrigin == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            SetCursorState(true);
        }

        UpdateLook(mouse);
        UpdateMovement(keyboard);
        UpdateHandSteering(keyboard, mouse);
        UpdateDesktopDraw(mouse);
    }

    private void LateUpdate()
    {
        if (!desktopModeEnabled || cameraTransform == null)
        {
            return;
        }

        if (interactionSimulator != null && interactionSimulator.enabled)
        {
            interactionSimulator.enabled = false;
        }

        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        PlaceDesktopBowAndHands();
    }

    private void OnDisable()
    {
        bowShooter?.CancelDesktopPull();
        SetCursorState(false);
    }

    private void SetDesktopMode(bool enabled)
    {
        if (desktopModeEnabled == enabled)
        {
            if (interactionSimulator != null)
            {
                interactionSimulator.enabled = !enabled;
            }
            SetCursorState(enabled);
            return;
        }

        desktopModeEnabled = enabled;
        drawAmount = 0f;
        wasDrawing = false;
        bowShooter?.CancelDesktopPull();
        if (interactionSimulator != null)
        {
            interactionSimulator.enabled = !enabled;
        }
        if (!enabled)
        {
            RestoreBowPose();
        }
        SetCursorState(enabled);
    }

    private void RefreshDesktopModeForXR(bool immediate)
    {
        xrModePollTimer = immediate ? 0.25f : 1f;
        if (HasTrackedXRDevice())
        {
            SetDesktopMode(false);
        }
    }

    private static bool HasTrackedXRDevice()
    {
        xrDevices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted | InputDeviceCharacteristics.TrackedDevice, xrDevices);
        if (HasValidTrackedDevice())
        {
            return true;
        }

        xrDevices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.TrackedDevice, xrDevices);
        return HasValidTrackedDevice();
    }

    private static bool HasValidTrackedDevice()
    {
        for (int i = 0; i < xrDevices.Count; i++)
        {
            XRInputDevice device = xrDevices[i];
            if (!device.isValid)
            {
                continue;
            }

            if (device.TryGetFeatureValue(XRCommonUsages.isTracked, out bool isTracked))
            {
                if (isTracked)
                {
                    return true;
                }

                continue;
            }

            return true;
        }

        return false;
    }

    private void CacheBowPose()
    {
        if (cachedBowPose || bowTransform == null)
        {
            return;
        }

        originalBowParent = bowTransform.parent;
        originalBowLocalPosition = bowTransform.localPosition;
        originalBowLocalRotation = bowTransform.localRotation;
        cachedBowPose = true;
    }

    private void RestoreBowPose()
    {
        if (!cachedBowPose || bowTransform == null)
        {
            return;
        }

        if (bowTransform.parent != originalBowParent)
        {
            bowTransform.SetParent(originalBowParent, false);
        }
        bowTransform.localPosition = originalBowLocalPosition;
        bowTransform.localRotation = originalBowLocalRotation;
    }

    private void InitializeViewAngles()
    {
        if (hasInitializedView || cameraTransform == null || xrOrigin == null)
        {
            return;
        }

        yaw = xrOrigin.eulerAngles.y;
        pitch = NormalizePitch(cameraTransform.localEulerAngles.x);
        hasInitializedView = true;
    }

    private void UpdateLook(Mouse mouse)
    {
        if (mouse == null)
        {
            return;
        }

        Vector2 delta = mouse.delta.ReadValue();
        yaw += delta.x * lookSensitivity;
        pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -65f, 65f);
        xrOrigin.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void UpdateMovement(Keyboard keyboard)
    {
        if (keyboard == null)
        {
            return;
        }

        Vector3 localMove = Vector3.zero;
        if (keyboard.wKey.isPressed) localMove.z += 1f;
        if (keyboard.sKey.isPressed) localMove.z -= 1f;
        if (keyboard.dKey.isPressed) localMove.x += 1f;
        if (keyboard.aKey.isPressed) localMove.x -= 1f;
        if (keyboard.spaceKey.isPressed) localMove.y += 1f;
        if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) localMove.y -= 1f;

        if (localMove.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        localMove = Vector3.ClampMagnitude(localMove, 1f);
        float speed = moveSpeed * (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? sprintMultiplier : 1f);
        Vector3 horizontal = xrOrigin.TransformDirection(new Vector3(localMove.x, 0f, localMove.z));
        Vector3 vertical = Vector3.up * localMove.y * verticalSpeed;
        xrOrigin.position += (horizontal * speed + vertical) * Time.deltaTime;
    }

    private void UpdateHandSteering(Keyboard keyboard, Mouse mouse)
    {
        if (keyboard != null)
        {
            Vector3 handMove = Vector3.zero;
            if (keyboard.leftArrowKey.isPressed || keyboard.jKey.isPressed || keyboard.qKey.isPressed) handMove.x -= 1f;
            if (keyboard.rightArrowKey.isPressed || keyboard.lKey.isPressed || keyboard.eKey.isPressed) handMove.x += 1f;
            if (keyboard.upArrowKey.isPressed || keyboard.iKey.isPressed || keyboard.rKey.isPressed) handMove.y += 1f;
            if (keyboard.downArrowKey.isPressed || keyboard.kKey.isPressed || keyboard.fKey.isPressed) handMove.y -= 1f;

            if (handMove.sqrMagnitude > 0.0001f)
            {
                handOffset += Vector3.ClampMagnitude(handMove, 1f) * handSteerSpeed * Time.deltaTime;
            }

            if (keyboard.cKey.wasPressedThisFrame)
            {
                handOffset = Vector3.zero;
            }
        }

        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                handOffset.z += Mathf.Sign(scroll) * handDepthStep;
            }
        }

        handOffset.x = Mathf.Clamp(handOffset.x, -maxHandOffset, maxHandOffset);
        handOffset.y = Mathf.Clamp(handOffset.y, -maxHandOffset, maxHandOffset);
        handOffset.z = Mathf.Clamp(handOffset.z, -0.65f, maxHandOffset);
    }

    private void UpdateDesktopDraw(Mouse mouse)
    {
        bool drawing = mouse != null && mouse.leftButton.isPressed;
        if (drawing && !wasDrawing)
        {
            drawAmount = 0f;
            bowShooter?.BeginDesktopPull();
        }

        if (drawing)
        {
            float maxDraw = bowShooter != null ? bowShooter.MaxDrawDistance : 0.72f;
            drawAmount = Mathf.MoveTowards(drawAmount, maxDraw, drawSpeed * Time.deltaTime);
            bowShooter?.SetDesktopDraw(drawAmount);
        }
        else if (wasDrawing)
        {
            bowShooter?.ReleaseDesktopPull();
            drawAmount = 0f;
        }

        wasDrawing = drawing;
    }

    private void PlaceDesktopBowAndHands()
    {
        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        Vector3 up = cameraTransform.up;
        Vector3 bowPosition = cameraTransform.position
            + forward * (bowForwardDistance + handOffset.z)
            + right * (bowHorizontalOffset + handOffset.x)
            + up * (bowVerticalOffset + handOffset.y);
        Quaternion bowRotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, -7f, -8f);

        if (leftHand != null)
        {
            leftHand.position = bowPosition;
            leftHand.rotation = bowRotation;
        }

        if (bowTransform != null)
        {
            bowTransform.position = bowPosition;
            bowTransform.rotation = bowRotation;
        }

        if (rightHand != null)
        {
            rightHand.position = bowPosition + right * 0.12f - forward * (0.20f + drawAmount) - up * 0.02f;
            rightHand.rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, -8f, 0f);
        }
    }

    private static float NormalizePitch(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }

    private static void SetCursorState(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }


    private void Awake()
    {
        manualDesktopModeOverride = false;
        desktopFallbackWithoutTrackedXR = false;
        desktopModeEnabled = false;
        SetCursorState(false);
    }
}
