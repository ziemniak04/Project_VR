using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class VRBowShooter : MonoBehaviour
{
    [SerializeField] private float maxDrawDistance = 0.72f;
    [SerializeField] private float minFireDraw = 0.04f;
    [SerializeField] private float minArrowSpeed = 9f;
    [SerializeField] private float maxArrowSpeed = 34f;
    [SerializeField] private float projectileSpawnOffset = 0.18f;
    [SerializeField] private float projectileArmingDelay = 0.02f;

    [SerializeField] private MagicRangeGame game;
    [SerializeField] private XRGrabInteractable stringGrab;
    [SerializeField] private Transform pullHandle;
    [SerializeField] private Transform topAnchor;
    [SerializeField] private Transform bottomAnchor;
    [SerializeField] private Transform nockPoint;
    [SerializeField] private Transform arrowPreview;
    [SerializeField] private Transform projectileRoot;
    [SerializeField] private LineRenderer stringLine;
    [SerializeField] private Material shaftMaterial;
    [SerializeField] private Material headMaterial;
    [SerializeField] private Material fletchingMaterial;
    private Transform pullingInteractor;
    private Transform fallbackPullController;
    private bool isPulling;
    private bool desktopPulling;
    private bool actionPulling;
    private float drawAmount;
    private float maxObservedDrawAmount;
    private bool subscribedToStringGrab;
    private readonly List<XRInputDevice> rightHandDevices = new List<XRInputDevice>();
    private InputAction rightSelectAction;
    private InputAction rightSelectValueAction;
    private InputAction rightActivateAction;
    private InputAction rightActivateValueAction;


    public bool IsCharging => (isPulling || desktopPulling || actionPulling) && drawAmount > 0.01f;
    public float ChargePercent => Mathf.Clamp01(drawAmount / maxDrawDistance);
    public float MaxDrawDistance => maxDrawDistance;

    public void Configure(
        MagicRangeGame owner,
        XRGrabInteractable pullInteractable,
        Transform handle,
        Transform top,
        Transform bottom,
        Transform nock,
        Transform preview,
        Transform projectileParent,
        LineRenderer bowString,
        Material shaft,
        Material head,
        Material fletching)
    {
        UnsubscribeFromStringGrab();

        game = owner;
        stringGrab = pullInteractable;
        pullHandle = handle;
        topAnchor = top;
        bottomAnchor = bottom;
        nockPoint = nock;
        arrowPreview = preview;
        projectileRoot = projectileParent;
        stringLine = bowString;
        shaftMaterial = shaft;
        headMaterial = head;
        fletchingMaterial = fletching;

        SubscribeToStringGrab();
        ResetStringVisuals(false);
    }

    public void BeginDesktopPull()
    {
        pullingInteractor = null;
        isPulling = false;
        desktopPulling = true;
        drawAmount = 0f;
        maxObservedDrawAmount = 0f;
        if (arrowPreview != null)
        {
            arrowPreview.gameObject.SetActive(true);
        }
        UpdateStringVisuals();
    }

    public void SetDesktopDraw(float amount)
    {
        if (!desktopPulling)
        {
            return;
        }

        drawAmount = Mathf.Clamp(amount, 0f, maxDrawDistance);
        maxObservedDrawAmount = Mathf.Max(maxObservedDrawAmount, drawAmount);
        UpdateStringVisuals();
    }

    public void ReleaseDesktopPull()
    {
        if (!desktopPulling)
        {
            return;
        }

        ReleaseChargedArrow();
    }

    public void CancelDesktopPull()
    {
        desktopPulling = false;
        actionPulling = false;
        isPulling = false;
        pullingInteractor = null;
        drawAmount = 0f;
        maxObservedDrawAmount = 0f;
        ResetStringVisuals(false);
    }

    private void OnEnable()
    {
        SubscribeToStringGrab();
    }

    private void OnDisable()
    {
        UnsubscribeFromStringGrab();
        CancelDesktopPull();
    }

    private void OnDestroy()
    {
        UnsubscribeFromStringGrab();
    }

    private void Update()
    {
        if (desktopPulling)
        {
            return;
        }

        if (isPulling)
        {
            if (pullingInteractor != null)
            {
                RefreshVRDrawAmount();
            }

            if (stringGrab != null && !stringGrab.isSelected)
            {
                ReleaseChargedArrow();
            }
            return;
        }

        UpdateFallbackPullInput();
    }

    private void OnStringGrabbed(SelectEnterEventArgs args)
    {
        Component component = args.interactorObject as Component;
        if (component == null)
        {
            return;
        }

        actionPulling = false;
        pullingInteractor = component.transform;
        isPulling = true;
        drawAmount = 0f;
        maxObservedDrawAmount = 0f;
        if (arrowPreview != null)
        {
            arrowPreview.gameObject.SetActive(true);
        }
        RefreshVRDrawAmount();
    }

    private void OnStringReleased(SelectExitEventArgs args)
    {
        Component component = args.interactorObject as Component;
        if (component != null)
        {
            pullingInteractor = component.transform;
        }

        RefreshVRDrawAmount();
        ReleaseChargedArrow();
    }

    private void RefreshVRDrawAmount()
    {
        if (pullingInteractor == null)
        {
            return;
        }

        Vector3 pullVector = pullingInteractor.position - transform.position;
        drawAmount = Mathf.Clamp(Vector3.Dot(pullVector, -GetFireDirection()), 0f, maxDrawDistance);
        maxObservedDrawAmount = Mathf.Max(maxObservedDrawAmount, drawAmount);
        UpdateStringVisuals();
    }

    private void ReleaseChargedArrow()
    {
        float releasedDraw = GetReleasedDraw();
        isPulling = false;
        desktopPulling = false;
        actionPulling = false;
        pullingInteractor = null;
        drawAmount = 0f;
        maxObservedDrawAmount = 0f;

        if (ShouldFire(releasedDraw))
        {
            FireArrow(releasedDraw / maxDrawDistance);
        }

        ResetStringVisuals(false);
    }

    private float GetReleasedDraw()
    {
        return Mathf.Clamp(Mathf.Max(drawAmount, maxObservedDrawAmount), 0f, maxDrawDistance);
    }

    private void SubscribeToStringGrab()
    {
        if (stringGrab == null || subscribedToStringGrab)
        {
            return;
        }

        stringGrab.selectEntered.AddListener(OnStringGrabbed);
        stringGrab.selectExited.AddListener(OnStringReleased);
        subscribedToStringGrab = true;
    }

    private void UnsubscribeFromStringGrab()
    {
        if (stringGrab == null || !subscribedToStringGrab)
        {
            subscribedToStringGrab = false;
            return;
        }

        stringGrab.selectEntered.RemoveListener(OnStringGrabbed);
        stringGrab.selectExited.RemoveListener(OnStringReleased);
        subscribedToStringGrab = false;
    }

    private bool ShouldFire(float releasedDraw)
    {
        return releasedDraw >= minFireDraw && game != null && game.CanShoot;
    }

    private Vector3 GetFireDirection()
    {
        Vector3 direction = nockPoint != null ? nockPoint.forward : transform.forward;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            direction = transform.forward;
        }

        return direction.normalized;
    }

    private Transform GetProjectileOwnerRoot()
    {
        Unity.XR.CoreUtils.XROrigin xrOrigin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        return xrOrigin != null ? xrOrigin.transform : transform;
    }

    private void FireArrow(float charge)
    {
        if (nockPoint == null || projectileRoot == null)
        {
            return;
        }

        float safeCharge = Mathf.Clamp01(charge);
        Vector3 direction = GetFireDirection();
        float spawnOffset = Mathf.Max(0.02f, projectileSpawnOffset);

        GameObject arrow = new GameObject("VR Arrow");
        arrow.transform.SetParent(projectileRoot, true);
        arrow.transform.position = nockPoint.position + direction * spawnOffset;
        arrow.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        BuildArrowModel(arrow.transform, true);
        AddArrowTrail(arrow);

        CapsuleCollider collider = arrow.AddComponent<CapsuleCollider>();
        collider.radius = 0.06f;
        collider.height = 1.08f;
        collider.direction = 2;
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0f, 0.36f);

        Rigidbody body = arrow.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        XRArrowProjectile projectile = arrow.AddComponent<XRArrowProjectile>();
        Vector3 launchVelocity = direction * Mathf.Lerp(minArrowSpeed, maxArrowSpeed, safeCharge);
        int damage = Mathf.CeilToInt(Mathf.Lerp(1f, 3f, safeCharge));
        projectile.Launch(game, launchVelocity, damage, 8f, null, projectileArmingDelay);
        projectile.IgnoreOwner(GetProjectileOwnerRoot());
    }


    private void AddArrowTrail(GameObject arrow)
    {
        TrailRenderer trail = arrow.AddComponent<TrailRenderer>();
        trail.time = 0.22f;
        trail.minVertexDistance = 0.04f;
        trail.alignment = LineAlignment.View;
        trail.textureMode = LineTextureMode.Stretch;
        trail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.035f),
            new Keyframe(0.45f, 0.018f),
            new Keyframe(1f, 0f));
        trail.startColor = new Color(0.35f, 0.95f, 1f, 0.85f);
        trail.endColor = new Color(0.35f, 0.95f, 1f, 0f);
        trail.material = headMaterial != null ? headMaterial : shaftMaterial;
    }

    private void UpdateStringVisuals()
    {
        Vector3 nockLocal = new Vector3(0f, 0f, -drawAmount);
        if (pullHandle != null)
        {
            pullHandle.localPosition = nockLocal;
        }
        if (nockPoint != null)
        {
            nockPoint.localPosition = nockLocal;
        }
        if (arrowPreview != null)
        {
            arrowPreview.localPosition = nockLocal;
            SetArrowPreviewVisible(true);
        }
        UpdateLine(nockLocal);
    }

    private void ResetStringVisuals(bool showArrowPreview = false)
    {
        if (pullHandle != null)
        {
            pullHandle.localPosition = Vector3.zero;
        }
        if (nockPoint != null)
        {
            nockPoint.localPosition = Vector3.zero;
        }
        if (arrowPreview != null)
        {
            arrowPreview.localPosition = Vector3.zero;
            SetArrowPreviewVisible(showArrowPreview);
        }
        UpdateLine(Vector3.zero);
    }

    private void SetArrowPreviewVisible(bool visible)
    {
        if (arrowPreview != null && arrowPreview.gameObject.activeSelf != visible)
        {
            arrowPreview.gameObject.SetActive(visible);
        }
    }

    private void UpdateLine(Vector3 nockLocal)
    {
        if (stringLine == null || topAnchor == null || bottomAnchor == null)
        {
            return;
        }

        stringLine.positionCount = 3;
        stringLine.useWorldSpace = false;
        stringLine.SetPosition(0, topAnchor.localPosition);
        stringLine.SetPosition(1, nockLocal);
        stringLine.SetPosition(2, bottomAnchor.localPosition);
    }

    public Transform BuildArrowModel(Transform parent, bool solidColliderScale)
    {
        GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shaft.name = "Arrow Shaft";
        shaft.transform.SetParent(parent, false);
        shaft.transform.localPosition = new Vector3(0f, 0f, 0.36f);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shaft.transform.localScale = new Vector3(0.018f, 0.38f, 0.018f);
        ApplyMaterial(shaft, shaftMaterial);
        Destroy(shaft.GetComponent<Collider>());

        GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        tip.name = "Arrow Head";
        tip.transform.SetParent(parent, false);
        tip.transform.localPosition = new Vector3(0f, 0f, 0.79f);
        tip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        tip.transform.localScale = new Vector3(0.06f, 0.12f, 0.06f);
        ApplyMaterial(tip, headMaterial);
        Destroy(tip.GetComponent<Collider>());

        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        glow.name = "Arrow Glow Core";
        glow.transform.SetParent(parent, false);
        glow.transform.localPosition = new Vector3(0f, 0f, 0.82f);
        glow.transform.localScale = Vector3.one * 0.055f;
        ApplyMaterial(glow, headMaterial);
        Destroy(glow.GetComponent<Collider>());

        for (int i = 0; i < 3; i++)
        {
            GameObject feather = GameObject.CreatePrimitive(PrimitiveType.Cube);
            feather.name = "Arrow Fletching";
            feather.transform.SetParent(parent, false);
            feather.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            feather.transform.localRotation = Quaternion.Euler(0f, 0f, i * 120f);
            feather.transform.localScale = new Vector3(0.015f, 0.08f, 0.16f);
            ApplyMaterial(feather, fletchingMaterial);
            Destroy(feather.GetComponent<Collider>());
        }

        return parent;
    }

    private static void ApplyMaterial(GameObject target, Material material)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.material = material;
        }
    }


    private void UpdateFallbackPullInput()
    {
        bool pressed = IsRightPullPressed();
        if (fallbackPullController == null)
        {
            fallbackPullController = FindFallbackPullController();
        }

        if (pressed)
        {
            if (!actionPulling)
            {
                actionPulling = true;
                drawAmount = 0f;
                maxObservedDrawAmount = 0f;
                if (arrowPreview != null)
                {
                    arrowPreview.gameObject.SetActive(true);
                }
            }

            pullingInteractor = fallbackPullController;
            if (pullingInteractor != null)
            {
                RefreshVRDrawAmount();
            }
            return;
        }

        if (!actionPulling)
        {
            return;
        }

        if (fallbackPullController != null)
        {
            pullingInteractor = fallbackPullController;
            RefreshVRDrawAmount();
        }

        ReleaseChargedArrow();
    }

    private bool IsRightPullPressed()
    {
        if (IsOfficialPullPressed())
        {
            return true;
        }

        rightHandDevices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller, rightHandDevices);
        for (int i = 0; i < rightHandDevices.Count; i++)
        {
            XRInputDevice device = rightHandDevices[i];
            if (!device.isValid)
            {
                continue;
            }

            if (device.TryGetFeatureValue(XRCommonUsages.gripButton, out bool gripPressed) && gripPressed)
            {
                return true;
            }
            if (device.TryGetFeatureValue(XRCommonUsages.triggerButton, out bool triggerPressed) && triggerPressed)
            {
                return true;
            }
            if (device.TryGetFeatureValue(XRCommonUsages.grip, out float gripValue) && gripValue > 0.15f)
            {
                return true;
            }
            if (device.TryGetFeatureValue(XRCommonUsages.trigger, out float triggerValue) && triggerValue > 0.15f)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsOfficialPullPressed()
    {
        return IsActionPressed(rightSelectAction)
            || IsActionPressed(rightActivateAction)
            || IsActionValuePressed(rightSelectValueAction)
            || IsActionValuePressed(rightActivateValueAction);
    }

    private static bool IsActionPressed(InputAction action)
    {
        if (action == null)
        {
            return false;
        }

        if (!action.enabled)
        {
            action.Enable();
        }

        return action.WasPressedThisFrame() || action.IsPressed() || ReadActionFloat(action) > 0.15f;
    }

    private static bool IsActionValuePressed(InputAction action)
    {
        if (action == null)
        {
            return false;
        }

        if (!action.enabled)
        {
            action.Enable();
        }

        return ReadActionFloat(action) > 0.15f;
    }

    private static float ReadActionFloat(InputAction action)
    {
        try
        {
            return action.ReadValue<float>();
        }
        catch (System.InvalidOperationException)
        {
            return 0f;
        }
    }


    private static Transform FindFallbackPullController()
    {
        string[] names =
        {
            "Right Controller Stabilized Attach",
            "Right Controller",
            "Right Hand Controller"
        };

        for (int i = 0; i < names.Length; i++)
        {
            GameObject candidate = GameObject.Find(names[i]);
            if (candidate != null)
            {
                return candidate.transform;
            }
        }

        return null;
    }


    public void ConfigureFallbackPullController(Transform pullController)
    {
        ConfigureFallbackPullController(pullController, null);
    }

    public void ConfigureFallbackPullController(Transform pullController, InputActionAsset inputActions)
    {
        fallbackPullController = pullController;
        ConfigureOfficialInputActions(inputActions);
    }

    private void ConfigureOfficialInputActions(InputActionAsset inputActions)
    {
        rightSelectAction = FindXriAction(inputActions, "XRI Right Interaction", "Select");
        rightSelectValueAction = FindXriAction(inputActions, "XRI Right Interaction", "Select Value");
        rightActivateAction = FindXriAction(inputActions, "XRI Right Interaction", "Activate");
        rightActivateValueAction = FindXriAction(inputActions, "XRI Right Interaction", "Activate Value");

        EnableAction(rightSelectAction);
        EnableAction(rightSelectValueAction);
        EnableAction(rightActivateAction);
        EnableAction(rightActivateValueAction);
    }

    private static InputAction FindXriAction(InputActionAsset inputActions, string mapName, string actionName)
    {
        InputActionMap map = inputActions != null ? inputActions.FindActionMap(mapName, false) : null;
        return map != null ? map.FindAction(actionName, false) : null;
    }

    private static void EnableAction(InputAction action)
    {
        if (action != null && !action.enabled)
        {
            action.Enable();
        }
    }
}
