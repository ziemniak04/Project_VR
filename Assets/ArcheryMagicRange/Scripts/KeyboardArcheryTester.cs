using UnityEngine;
using UnityEngine.InputSystem;

public class KeyboardArcheryTester : MonoBehaviour
{
    [SerializeField] private float maxDrawSeconds = 1.0f;
    [SerializeField] private float minFireDraw = 0.12f;
    [SerializeField] private float minArrowSpeed = 12f;
    [SerializeField] private float maxArrowSpeed = 38f;
    [SerializeField] private float lookSensitivity = 0.09f;
    [SerializeField] private float keyboardLookSpeed = 95f;
    [SerializeField] private float moveSpeed = 2.6f;
    [SerializeField] private float sprintMultiplier = 1.8f;

    private MagicRangeGame game;
    private Camera playerCamera;
    private Transform movementRoot;
    private Transform projectileRoot;
    private Material shaftMaterial;
    private Material headMaterial;
    private Material fletchingMaterial;

    private Transform visualRoot;
    private Transform nockPoint;
    private Transform arrowPreview;
    private LineRenderer stringLine;

    private float drawTimer;
    private bool wasDrawing;
    private float yaw;
    private float pitch;

    public bool IsCharging => wasDrawing;
    public float ChargePercent => Mathf.Clamp01(drawTimer / maxDrawSeconds);

    public void Configure(MagicRangeGame owner, Camera camera, Transform moveRoot, Transform projectileParent, Material shaft, Material head, Material fletching)
    {
        game = owner;
        playerCamera = camera;
        movementRoot = moveRoot != null ? moveRoot : camera.transform;
        projectileRoot = projectileParent;
        shaftMaterial = shaft;
        headMaterial = head;
        fletchingMaterial = fletching;

        Vector3 euler = playerCamera.transform.rotation.eulerAngles;
        yaw = euler.y;
        pitch = NormalizePitch(euler.x);

        BuildPreviewRig();
    }

    private void Update()
    {
        if (playerCamera == null || Keyboard.current == null)
        {
            return;
        }

        UpdateCursorLock();
        UpdateKeyboardMovement();
        UpdateLook();
        UpdateDrawAndFire();
        UpdatePreview();
    }

    private void UpdateCursorLock()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void UpdateKeyboardMovement()
    {
        Vector3 input = Vector3.zero;
        if (Keyboard.current.wKey.isPressed) input += Vector3.forward;
        if (Keyboard.current.sKey.isPressed) input += Vector3.back;
        if (Keyboard.current.aKey.isPressed) input += Vector3.left;
        if (Keyboard.current.dKey.isPressed) input += Vector3.right;
        if (Keyboard.current.eKey.isPressed) input += Vector3.up;
        if (Keyboard.current.qKey.isPressed) input += Vector3.down;

        if (input.sqrMagnitude <= 0.001f || movementRoot == null)
        {
            return;
        }

        Vector3 forward = Vector3.ProjectOnPlane(playerCamera.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude <= 0.001f)
        {
            forward = movementRoot.forward;
        }
        Vector3 right = Vector3.ProjectOnPlane(playerCamera.transform.right, Vector3.up).normalized;

        Vector3 worldMove = forward * input.z + right * input.x + Vector3.up * input.y;
        float speed = moveSpeed * (Keyboard.current.leftShiftKey.isPressed ? sprintMultiplier : 1f);
        movementRoot.position += worldMove.normalized * speed * Time.deltaTime;
    }

    private void UpdateLook()
    {
        Vector2 lookDelta = Vector2.zero;
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            lookDelta += Mouse.current.delta.ReadValue() * lookSensitivity;
        }

        if (Keyboard.current.leftArrowKey.isPressed) lookDelta.x -= keyboardLookSpeed * Time.deltaTime;
        if (Keyboard.current.rightArrowKey.isPressed) lookDelta.x += keyboardLookSpeed * Time.deltaTime;
        if (Keyboard.current.upArrowKey.isPressed) lookDelta.y += keyboardLookSpeed * Time.deltaTime;
        if (Keyboard.current.downArrowKey.isPressed) lookDelta.y -= keyboardLookSpeed * Time.deltaTime;

        if (lookDelta.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        yaw += lookDelta.x;
        pitch = Mathf.Clamp(pitch - lookDelta.y, -70f, 70f);
        playerCamera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void UpdateDrawAndFire()
    {
        bool drawing = game != null && game.CanShoot && IsDrawPressed();
        if (drawing)
        {
            drawTimer = Mathf.Min(maxDrawSeconds, drawTimer + Time.deltaTime);
        }

        if (wasDrawing && !drawing)
        {
            float charge = ChargePercent;
            if (charge >= minFireDraw)
            {
                FireArrow(charge);
            }
            drawTimer = 0f;
        }

        if (!drawing && !wasDrawing)
        {
            drawTimer = 0f;
        }

        wasDrawing = drawing;
    }

    private bool IsDrawPressed()
    {
        bool space = Keyboard.current.spaceKey.isPressed;
        bool enter = Keyboard.current.enterKey.isPressed;
        bool mouse = Mouse.current != null && Mouse.current.leftButton.isPressed;
        return space || enter || mouse;
    }

    private void FireArrow(float charge)
    {
        if (projectileRoot == null || playerCamera == null)
        {
            return;
        }

        Vector3 direction = GetAimDirection();
        GameObject arrow = new GameObject("Keyboard Arrow");
        arrow.transform.SetParent(projectileRoot, true);
        arrow.transform.position = nockPoint != null ? nockPoint.position : playerCamera.transform.position + direction * 0.55f;
        arrow.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        BuildArrowModel(arrow.transform);

        CapsuleCollider collider = arrow.AddComponent<CapsuleCollider>();
        collider.radius = 0.045f;
        collider.height = 0.95f;
        collider.direction = 2;
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0f, 0.36f);

        Rigidbody body = arrow.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        XRArrowProjectile projectile = arrow.AddComponent<XRArrowProjectile>();
        projectile.Launch(game, direction * Mathf.Lerp(minArrowSpeed, maxArrowSpeed, Mathf.Clamp01(charge)), Mathf.CeilToInt(Mathf.Lerp(1f, 3f, charge)), 8f);
    }

    private Vector3 GetAimDirection()
    {
        if (TryGetAimAssist(out Vector3 assistedDirection))
        {
            return assistedDirection;
        }

        return playerCamera.transform.forward.normalized;
    }

    private bool TryGetAimAssist(out Vector3 assistedDirection)
    {
        assistedDirection = Vector3.zero;
        RangeEnemy[] enemies = FindObjectsByType<RangeEnemy>(FindObjectsSortMode.None);
        RangeEnemy bestEnemy = null;
        float bestScore = float.MaxValue;

        foreach (RangeEnemy enemy in enemies)
        {
            if (enemy == null)
            {
                continue;
            }

            Vector3 toEnemy = enemy.transform.position - playerCamera.transform.position;
            float distance = toEnemy.magnitude;
            if (distance < 0.1f)
            {
                continue;
            }

            float angle = Vector3.Angle(playerCamera.transform.forward, toEnemy / distance);
            if (angle > 12f)
            {
                continue;
            }

            float score = angle * 3f + distance * 0.02f;
            if (score < bestScore)
            {
                bestScore = score;
                bestEnemy = enemy;
            }
        }

        if (bestEnemy == null)
        {
            return false;
        }

        Vector3 origin = nockPoint != null ? nockPoint.position : playerCamera.transform.position;
        assistedDirection = (bestEnemy.transform.position - origin).normalized;
        return true;
    }

    private void BuildPreviewRig()
    {
        visualRoot = new GameObject("Keyboard Bow Preview").transform;
        visualRoot.SetParent(playerCamera.transform, false);
        visualRoot.localPosition = new Vector3(0.34f, -0.30f, 0.68f);
        visualRoot.localRotation = Quaternion.Euler(4f, -6f, 0f);

        GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        grip.name = "Keyboard Bow Grip";
        grip.transform.SetParent(visualRoot, false);
        grip.transform.localPosition = Vector3.zero;
        grip.transform.localScale = new Vector3(0.035f, 0.26f, 0.035f);
        ApplyMaterial(grip, shaftMaterial);
        Destroy(grip.GetComponent<Collider>());

        LineRenderer arc = visualRoot.gameObject.AddComponent<LineRenderer>();
        arc.useWorldSpace = false;
        arc.positionCount = 5;
        arc.widthMultiplier = 0.025f;
        arc.material = shaftMaterial;
        arc.startColor = Color.white;
        arc.endColor = new Color(1f, 0.82f, 0.28f);
        arc.SetPosition(0, new Vector3(0f, 0.36f, 0f));
        arc.SetPosition(1, new Vector3(-0.11f, 0.18f, 0.02f));
        arc.SetPosition(2, new Vector3(-0.15f, 0f, 0.02f));
        arc.SetPosition(3, new Vector3(-0.11f, -0.18f, 0.02f));
        arc.SetPosition(4, new Vector3(0f, -0.36f, 0f));

        GameObject stringObject = new GameObject("Keyboard Bow String");
        stringObject.transform.SetParent(visualRoot, false);
        stringLine = stringObject.AddComponent<LineRenderer>();
        stringLine.useWorldSpace = false;
        stringLine.positionCount = 3;
        stringLine.widthMultiplier = 0.012f;
        stringLine.material = fletchingMaterial;
        stringLine.startColor = Color.white;
        stringLine.endColor = new Color(0.35f, 0.95f, 1f);

        nockPoint = new GameObject("Keyboard Nock Point").transform;
        nockPoint.SetParent(visualRoot, false);
        nockPoint.localPosition = Vector3.zero;

        arrowPreview = new GameObject("Keyboard Nocked Arrow").transform;
        arrowPreview.SetParent(visualRoot, false);
        arrowPreview.localPosition = Vector3.zero;
        arrowPreview.localRotation = Quaternion.identity;
        BuildArrowModel(arrowPreview);

        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (visualRoot == null)
        {
            return;
        }

        float draw = ChargePercent * 0.34f;
        Vector3 nockLocal = new Vector3(0f, 0f, -draw);
        if (nockPoint != null)
        {
            nockPoint.localPosition = nockLocal;
        }
        if (arrowPreview != null)
        {
            arrowPreview.localPosition = nockLocal;
        }
        if (stringLine != null)
        {
            stringLine.SetPosition(0, new Vector3(0f, 0.32f, 0f));
            stringLine.SetPosition(1, nockLocal);
            stringLine.SetPosition(2, new Vector3(0f, -0.32f, 0f));
        }
    }

    private void BuildArrowModel(Transform parent)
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
    }

    private static void ApplyMaterial(GameObject target, Material material)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.material = material;
        }
    }

    private static float NormalizePitch(float angle)
    {
        if (angle > 180f)
        {
            angle -= 360f;
        }
        return angle;
    }
}
