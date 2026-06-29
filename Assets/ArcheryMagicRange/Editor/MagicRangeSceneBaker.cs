#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using InputSystemTrackedPoseDriver = UnityEngine.InputSystem.XR.TrackedPoseDriver;
using LegacyTrackedPoseDriver = UnityEngine.SpatialTracking.TrackedPoseDriver;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Unity.XR.CoreUtils;

#pragma warning disable CS0618

public static class MagicRangeSceneBaker
{
    private const string MaterialFolder = "Assets/ArcheryMagicRange/Materials";
    private const string EnemyTextureFolder = "Assets/ArcheryMagicRange/Resources/EnemyTextures";
    private const string ModeSelectScenePath = "Assets/Scenes/ModeSelect.unity";
    private const string RitualArenaScenePath = "Assets/Scenes/SampleScene.unity";
    private const string FallingBoxScenePath = "Assets/Scenes/FallingBoxLevel.unity";
    private const float ArenaRadius = 13f;
    private static readonly Vector3 BowHandLocalPosition = new Vector3(0.08f, -0.02f, 0.20f);
    private static readonly Quaternion BowHandLocalRotation = Quaternion.Euler(0f, -90f, 0f);

    private enum BakedLevelStyle
    {
        RitualArena = 0,
        FallingBox = 1
    }


    [MenuItem("Tools/Magic Range/Bake All Playable Scenes")]
    public static void BakeAllPlayableScenes()
    {
        BakeModeSelectScene();
        BakeGeneratedLevelScene(RitualArenaScenePath, BakedLevelStyle.RitualArena);
        BakeGeneratedLevelScene(FallingBoxScenePath, BakedLevelStyle.FallingBox);
        UpdateBuildScenes();
        Debug.Log("Baked Mode Select, Ritual Arena, and Falling Box scenes.");
    }

    [MenuItem("Tools/Magic Range/Bake Mode Select Scene")]
    public static void BakeModeSelectScene()
    {
        EnsureProjectFolders();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.name = "Main Camera";
            camera.transform.position = new Vector3(0f, 1.2f, -6f);
            camera.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.02f, 0.035f, 0.055f);
        }

        Light light = Object.FindFirstObjectByType<Light>();
        if (light != null)
        {
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            light.intensity = 1.1f;
            light.color = new Color(0.78f, 0.88f, 1f);
        }

        GameObject selectorObject = Root("Magic Range Mode Select");
        MagicRangeModeSelector selector = AddIfMissing<MagicRangeModeSelector>(selectorObject);
        SerializedObject serializedSelector = new SerializedObject(selector);
        SetSerializedString(serializedSelector, "ritualArenaSceneName", "SampleScene");
        SetSerializedString(serializedSelector, "fallingBoxSceneName", "FallingBoxLevel");
        serializedSelector.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(selector);

        MagicRangeSpaceBackground.Apply();

        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ModeSelectScenePath);
        AssetDatabase.SaveAssets();
        UpdateBuildScenes();
    }

    [MenuItem("Tools/Magic Range/Bake Falling Box Scene")]
    public static void BakeFallingBoxScene()
    {
        BakeGeneratedLevelScene(FallingBoxScenePath, BakedLevelStyle.FallingBox);
        UpdateBuildScenes();
    }

    private static void BakeGeneratedLevelScene(string scenePath, BakedLevelStyle levelStyle)
    {
        EnsureProjectFolders();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GenerateEnemyTextures();

        Material floorMat = MakeMaterial("Obsidian Floor", new Color(0.05f, 0.07f, 0.09f), 0f);
        Material wallMat = MakeMaterial("Night Wall", new Color(0.08f, 0.10f, 0.14f), 0f);
        Material trimMat = MakeMaterial("Bronze Trim", new Color(0.9f, 0.62f, 0.28f), 0.15f);
        Material coreMat = MakeMaterial("Core Platform", new Color(0.12f, 0.18f, 0.22f), 0.2f);
        Material glowMat = MakeMaterial("Weapon Glow", new Color(0.35f, 0.95f, 1f), 2.2f);
        Material projectileMat = MakeMaterial("Magic Projectile", new Color(0.35f, 0.95f, 1f), 1.8f);
        Material leftMat = MakeMaterial("Left Controller Visual", new Color(0.25f, 0.6f, 1f), 0.35f);
        Material rightMat = MakeMaterial("Right Controller Visual", new Color(1f, 0.78f, 0.24f), 0.35f);

        GameObject manager = Root("Magic Range Game");
        MagicRangeGame game = AddIfMissing<MagicRangeGame>(manager);
        ConfigureGameLevelStyle(game, levelStyle);

        GameObject root = Root("Magic Range Scene");
        root.transform.position = Vector3.zero;
        Transform arena = Child(root.transform, "Arena", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Enemies", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Projectiles", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Effects", Vector3.zero, Quaternion.identity);

        if (levelStyle == BakedLevelStyle.FallingBox)
        {
            BuildFallingBoxArena(arena, floorMat, wallMat, trimMat, coreMat, glowMat);
        }
        else
        {
            BuildArena(arena, floorMat, wallMat, trimMat, coreMat, glowMat);
        }

        BuildLighting(root.transform);
        Camera playerCamera = BuildXRRig(root.transform, leftMat, rightMat);
        BuildBow(root.transform, trimMat, glowMat, projectileMat);
        BuildXRInteractionSimulator(root.transform, playerCamera);
        BuildDesktopVRTestControls(root.transform, playerCamera);
        BuildHud(root.transform, playerCamera);

        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
    }

    private static void EnsureProjectFolders()
    {
        EnsureFolder("Assets", "Scenes");
        EnsureFolder("Assets", "ArcheryMagicRange");
        EnsureFolder("Assets/ArcheryMagicRange", "Materials");
        EnsureFolder("Assets/ArcheryMagicRange", "Resources");
        EnsureFolder("Assets/ArcheryMagicRange/Resources", "EnemyTextures");
    }

    private static void ConfigureGameLevelStyle(MagicRangeGame game, BakedLevelStyle levelStyle)
    {
        SerializedObject serializedGame = new SerializedObject(game);
        SetSerializedInt(serializedGame, "levelStyle", (int)levelStyle);
        SetSerializedString(serializedGame, "modeSelectSceneName", "ModeSelect");

        if (levelStyle == BakedLevelStyle.FallingBox)
        {
            SetSerializedInt(serializedGame, "startingHealth", 10);
            SetSerializedFloat(serializedGame, "arenaRadius", 6f);
            SetSerializedFloat(serializedGame, "firstWaveDelay", 1.5f);
            SetSerializedFloat(serializedGame, "nextWaveDelay", 2.5f);
            SetSerializedFloat(serializedGame, "fallingBoxHalfExtent", 4.8f);
            SetSerializedFloat(serializedGame, "fallingBoxSpawnHeight", 7.5f);
            SetSerializedFloat(serializedGame, "fallingBoxEnemyFallSpeed", 1.85f);
            SetSerializedFloat(serializedGame, "spawnRadius", 4.2f);
            SetSerializedFloat(serializedGame, "minSpawnHeight", 6.5f);
            SetSerializedFloat(serializedGame, "maxSpawnHeight", 8.4f);
        }

        serializedGame.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(game);
    }

    private static void SetSerializedInt(SerializedObject serializedObject, string propertyName, int value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            return;
        }

        if (property.propertyType == SerializedPropertyType.Enum)
        {
            property.enumValueIndex = value;
        }
        else
        {
            property.intValue = value;
        }
    }

    private static void SetSerializedFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
        {
            property.floatValue = value;
        }
    }

    private static void SetSerializedString(SerializedObject serializedObject, string propertyName, string value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
        {
            property.stringValue = value;
        }
    }

    private static void UpdateBuildScenes()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ModeSelectScenePath, true),
            new EditorBuildSettingsScene(RitualArenaScenePath, true),
            new EditorBuildSettingsScene(FallingBoxScenePath, true)
        };
    }

    [MenuItem("Tools/Magic Range/Bake Editable Scene")]
    public static void BakeEditableScene()
    {
        Undo.SetCurrentGroupName("Bake editable archery range scene");
        int undoGroup = Undo.GetCurrentGroup();

        EnsureFolder("Assets", "ArcheryMagicRange");
        EnsureFolder("Assets/ArcheryMagicRange", "Materials");
        EnsureFolder("Assets/ArcheryMagicRange", "Resources");
        EnsureFolder("Assets/ArcheryMagicRange/Resources", "EnemyTextures");
        GenerateEnemyTextures();
Material floorMat = MakeMaterial("Obsidian Floor", new Color(0.05f, 0.07f, 0.09f), 0f);
        Material wallMat = MakeMaterial("Night Wall", new Color(0.08f, 0.10f, 0.14f), 0f);
        Material trimMat = MakeMaterial("Bronze Trim", new Color(0.9f, 0.62f, 0.28f), 0.15f);
        Material coreMat = MakeMaterial("Core Platform", new Color(0.12f, 0.18f, 0.22f), 0.2f);
        Material glowMat = MakeMaterial("Weapon Glow", new Color(0.35f, 0.95f, 1f), 2.2f);
        Material projectileMat = MakeMaterial("Magic Projectile", new Color(0.35f, 0.95f, 1f), 1.8f);
        Material leftMat = MakeMaterial("Left Controller Visual", new Color(0.25f, 0.6f, 1f), 0.35f);
        Material rightMat = MakeMaterial("Right Controller Visual", new Color(1f, 0.78f, 0.24f), 0.35f);

        GameObject manager = Root("Magic Range Game");
        manager.transform.position = Vector3.zero;
        MagicRangeGame game = AddIfMissing<MagicRangeGame>(manager);
        ConfigureGameLevelStyle(game, BakedLevelStyle.RitualArena);

        GameObject root = Root("Magic Range Scene");
        root.transform.position = Vector3.zero;
        Transform arena = Child(root.transform, "Arena", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Enemies", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Projectiles", Vector3.zero, Quaternion.identity);
        Child(root.transform, "Effects", Vector3.zero, Quaternion.identity);

        BuildArena(arena, floorMat, wallMat, trimMat, coreMat, glowMat);
        BuildLighting(root.transform);
        Camera playerCamera = BuildXRRig(root.transform, leftMat, rightMat);
        BuildBow(root.transform, trimMat, glowMat, projectileMat);
        BuildXRInteractionSimulator(root.transform, playerCamera);
        BuildDesktopVRTestControls(root.transform, playerCamera);
        BuildHud(root.transform, playerCamera);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Undo.CollapseUndoOperations(undoGroup);
        UpdateBuildScenes();
        Debug.Log("Baked editable Magic Range Scene into the active scene.");
    }

    private static void BuildArena(Transform arena, Material floorMat, Material wallMat, Material trimMat, Material coreMat, Material glowMat)
    {
        Child(arena, "Player Core", new Vector3(0f, 1.05f, 0f), Quaternion.identity);
        Primitive(arena, "Rune Arena Floor", PrimitiveType.Cylinder, new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(ArenaRadius * 2f, 0.06f, ArenaRadius * 2f), floorMat, false);
        Primitive(arena, "Central Platform", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(2.6f, 0.10f, 2.6f), coreMat, false);
        Primitive(arena, "Core Crystal", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.35f, 0.65f, 0.35f), glowMat, true);

        int segments = 24;
        float circumference = 2f * Mathf.PI * ArenaRadius;
        Vector3 wallSize = new Vector3(circumference / segments * 0.82f, 2.2f, 0.34f);
        for (int i = 0; i < segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Primitive(arena, "Arena Wall " + i, PrimitiveType.Cube, direction * (ArenaRadius + 0.15f) + Vector3.up * 1.05f, Quaternion.LookRotation(direction), wallSize, wallMat, false);
        }

        for (int i = 0; i < 8; i++)
        {
            float angle = i / 8f * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Primitive(arena, "Spawn Pylon " + i, PrimitiveType.Cylinder, direction * (ArenaRadius - 1.1f) + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0.22f, 0.65f, 0.22f), trimMat, true);
        }
    }


    private static void BuildFallingBoxArena(Transform arena, Material floorMat, Material wallMat, Material trimMat, Material coreMat, Material glowMat)
    {
        float extent = 4.8f;
        float wallHeight = 4.8f;

        Child(arena, "Player Core", new Vector3(0f, 0.82f, 0f), Quaternion.identity);
        Primitive(arena, "Falling Box Floor", PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), Quaternion.identity, new Vector3(extent * 2f + 1.2f, 0.14f, extent * 2f + 1.2f), floorMat, false);
        Primitive(arena, "Impact Pit Platform", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(2.2f, 0.12f, 2.2f), coreMat, false);
        Primitive(arena, "Falling Box Core Crystal", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.32f, 0.58f, 0.32f), glowMat, true);

        Primitive(arena, "Falling Box North Wall", PrimitiveType.Cube, new Vector3(0f, wallHeight * 0.5f, extent), Quaternion.identity, new Vector3(extent * 2f + 0.5f, wallHeight, 0.28f), wallMat, false);
        Primitive(arena, "Falling Box South Wall", PrimitiveType.Cube, new Vector3(0f, wallHeight * 0.5f, -extent), Quaternion.identity, new Vector3(extent * 2f + 0.5f, wallHeight, 0.28f), wallMat, false);
        Primitive(arena, "Falling Box East Wall", PrimitiveType.Cube, new Vector3(extent, wallHeight * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, wallHeight, extent * 2f + 0.5f), wallMat, false);
        Primitive(arena, "Falling Box West Wall", PrimitiveType.Cube, new Vector3(-extent, wallHeight * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, wallHeight, extent * 2f + 0.5f), wallMat, false);

        float railY = 7.85f;
        Primitive(arena, "Drop Gate North Rail", PrimitiveType.Cube, new Vector3(0f, railY, extent * 0.72f), Quaternion.identity, new Vector3(extent * 1.45f, 0.08f, 0.12f), trimMat, true);
        Primitive(arena, "Drop Gate South Rail", PrimitiveType.Cube, new Vector3(0f, railY, -extent * 0.72f), Quaternion.identity, new Vector3(extent * 1.45f, 0.08f, 0.12f), trimMat, true);
        Primitive(arena, "Drop Gate East Rail", PrimitiveType.Cube, new Vector3(extent * 0.72f, railY, 0f), Quaternion.identity, new Vector3(0.12f, 0.08f, extent * 1.45f), trimMat, true);
        Primitive(arena, "Drop Gate West Rail", PrimitiveType.Cube, new Vector3(-extent * 0.72f, railY, 0f), Quaternion.identity, new Vector3(0.12f, 0.08f, extent * 1.45f), trimMat, true);

        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? -extent : extent;
            float z = i % 2 == 0 ? -extent : extent;
            Primitive(arena, "Falling Box Corner Pylon " + i, PrimitiveType.Cylinder, new Vector3(x, wallHeight + 0.45f, z), Quaternion.identity, new Vector3(0.22f, 0.62f, 0.22f), trimMat, true);
        }
    }
    private static void BuildLighting(Transform root)
    {
        MagicRangeSpaceBackground.Apply();

        Light existingLight = Object.FindFirstObjectByType<Light>();
        if (existingLight != null)
        {
            existingLight.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            existingLight.intensity = 1.2f;
            existingLight.color = new Color(0.78f, 0.88f, 1f);
        }

        Transform rim = Child(root, "Cyan Rim Light", new Vector3(-5f, 6f, -4f), Quaternion.identity);
        Light rimLight = AddIfMissing<Light>(rim.gameObject);
        rimLight.type = LightType.Point;
        rimLight.range = 18f;
        rimLight.intensity = 3.5f;
        rimLight.color = new Color(0.2f, 0.85f, 1f);
    }

    private static Camera BuildXRRig(Transform root, Material leftMat, Material rightMat)
    {
        Transform interactionManager = Child(root, "XR Interaction Manager", Vector3.zero, Quaternion.identity);
        AddIfMissing<XRInteractionManager>(interactionManager.gameObject);

        Transform origin = Child(root, "XR Origin (VR Player)", Vector3.zero, Quaternion.identity);
        XROrigin xrOrigin = AddIfMissing<XROrigin>(origin.gameObject);
        xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        xrOrigin.CameraYOffset = 1.65f;

        Transform offset = Child(origin, "Camera Offset", new Vector3(0f, 1.65f, 0f), Quaternion.identity);
        offset.localPosition = new Vector3(0f, 1.65f, 0f);
        Camera camera = Camera.main;
        GameObject cameraObject;
        if (camera == null)
        {
            cameraObject = new GameObject("VR Main Camera");
            Undo.RegisterCreatedObjectUndo(cameraObject, "Create VR Main Camera");
            camera = cameraObject.AddComponent<Camera>();
        }
        else
        {
            cameraObject = camera.gameObject;
            cameraObject.name = "VR Main Camera";
        }

        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(offset, false);
        cameraObject.transform.localPosition = Vector3.zero;
        cameraObject.transform.localRotation = Quaternion.identity;
        camera.fieldOfView = 72f;
        camera.nearClipPlane = 0.03f;
        camera.farClipPlane = 80f;
        AddIfMissing<AudioListener>(cameraObject);

        LegacyTrackedPoseDriver legacyHeadTracker = cameraObject.GetComponent<LegacyTrackedPoseDriver>();
        if (legacyHeadTracker != null)
        {
            Object.DestroyImmediate(legacyHeadTracker);
        }

        InputSystemTrackedPoseDriver headTracker = AddIfMissing<InputSystemTrackedPoseDriver>(cameraObject);
        headTracker.trackingType = InputSystemTrackedPoseDriver.TrackingType.RotationAndPosition;
        headTracker.updateType = InputSystemTrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        headTracker.positionInput = MakeActionProperty("HMD Position", InputActionType.Value, "Vector3", "<XRHMD>/centerEyePosition");
        headTracker.rotationInput = MakeActionProperty("HMD Rotation", InputActionType.Value, "Quaternion", "<XRHMD>/centerEyeRotation");

        xrOrigin.CameraFloorOffsetObject = offset.gameObject;
        xrOrigin.Camera = camera;

        BuildController(offset, XRNode.LeftHand, "Left Hand Controller", new Vector3(-0.35f, -0.35f, 0.45f), leftMat);
        BuildController(offset, XRNode.RightHand, "Right Hand Controller", new Vector3(0.35f, -0.35f, 0.45f), rightMat);
        return camera;
    }

    private static void BuildController(Transform parent, XRNode node, string objectName, Vector3 fallbackLocalPosition, Material visualMaterial)
    {
        Transform controllerTransform = Child(parent, objectName, fallbackLocalPosition, Quaternion.identity);
        GameObject controllerObject = controllerTransform.gameObject;
        bool isLeft = node == XRNode.LeftHand;
        string usage = isLeft ? "LeftHand" : "RightHand";
        string prefix = "<XRController>{" + usage + "}/";

        XRController legacyController = controllerObject.GetComponent<XRController>();
        if (legacyController != null)
        {
            Object.DestroyImmediate(legacyController);
        }

        LegacyTrackedPoseDriver legacyTracker = controllerObject.GetComponent<LegacyTrackedPoseDriver>();
        if (legacyTracker != null)
        {
            Object.DestroyImmediate(legacyTracker);
        }

        InputSystemTrackedPoseDriver tracker = AddIfMissing<InputSystemTrackedPoseDriver>(controllerObject);
        tracker.trackingType = InputSystemTrackedPoseDriver.TrackingType.RotationAndPosition;
        tracker.updateType = InputSystemTrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        tracker.positionInput = MakeActionProperty(objectName + " Position", InputActionType.Value, "Vector3", prefix + "devicePosition");
        tracker.rotationInput = MakeActionProperty(objectName + " Rotation", InputActionType.Value, "Quaternion", prefix + "deviceRotation");

        ActionBasedController controller = AddIfMissing<ActionBasedController>(controllerObject);
        controller.positionAction = MakeActionProperty(objectName + " Position", InputActionType.Value, "Vector3", prefix + "devicePosition");
        controller.rotationAction = MakeActionProperty(objectName + " Rotation", InputActionType.Value, "Quaternion", prefix + "deviceRotation");
        controller.trackingStateAction = MakeActionProperty(objectName + " Tracking State", InputActionType.Value, "Integer", prefix + "trackingState");
        controller.isTrackedAction = MakeActionProperty(objectName + " Is Tracked", InputActionType.Button, "Button", prefix + "isTracked");
        controller.selectAction = MakeActionProperty(objectName + " Grip Press", InputActionType.Button, "Button", prefix + "gripPressed");
        controller.selectActionValue = MakeActionProperty(objectName + " Grip", InputActionType.Value, "Axis", prefix + "grip");
        controller.activateAction = MakeActionProperty(objectName + " Trigger Press", InputActionType.Button, "Button", prefix + "triggerPressed");
        controller.activateActionValue = MakeActionProperty(objectName + " Trigger", InputActionType.Value, "Axis", prefix + "trigger");
        controller.uiPressAction = MakeActionProperty(objectName + " UI Press", InputActionType.Button, "Button", prefix + "triggerPressed");
        controller.uiPressActionValue = MakeActionProperty(objectName + " UI Press Value", InputActionType.Value, "Axis", prefix + "trigger");

        SphereCollider sphere = AddIfMissing<SphereCollider>(controllerObject);
        sphere.radius = 0.14f;
        sphere.isTrigger = true;

        Rigidbody body = AddIfMissing<Rigidbody>(controllerObject);
        body.isKinematic = true;
        body.useGravity = false;

        XRDirectInteractor directInteractor = AddIfMissing<XRDirectInteractor>(controllerObject);
        directInteractor.improveAccuracyWithSphereCollider = true;
        directInteractor.physicsTriggerInteraction = QueryTriggerInteraction.Collide;

        Primitive(controllerTransform, "Controller Visual", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.045f, visualMaterial, true);
    }

    private static void BuildBow(Transform root, Material trimMat, Material glowMat, Material projectileMat)
    {
        Transform bowParent = FindDeepChild(root, "Left Hand Controller") ?? root;
        bool bowInHand = bowParent != root;
        Vector3 bowLocalPosition = bowInHand ? BowHandLocalPosition : new Vector3(0.45f, 1.25f, 0.85f);
        Quaternion bowLocalRotation = bowInHand ? BowHandLocalRotation : Quaternion.identity;
        Transform bow = FindDeepChild(root, "XR Grab Bow");
        if (bow == null)
        {
            bow = Child(bowParent, "XR Grab Bow", bowLocalPosition, bowLocalRotation);
        }
        if (bow.parent != bowParent)
        {
            bow.SetParent(bowParent, false);
        }
        bow.localPosition = bowLocalPosition;
        bow.localRotation = bowLocalRotation;
        Rigidbody bowBody = AddIfMissing<Rigidbody>(bow.gameObject);
        bowBody.isKinematic = true;
        bowBody.useGravity = false;

        BoxCollider bowCollider = AddIfMissing<BoxCollider>(bow.gameObject);
        bowCollider.center = new Vector3(-0.03f, 0f, 0.05f);
        bowCollider.size = new Vector3(0.16f, 0.92f, 0.14f);

        XRGrabInteractable bowGrab = AddIfMissing<XRGrabInteractable>(bow.gameObject);
        bowGrab.movementType = XRBaseInteractable.MovementType.Kinematic;
        bowGrab.selectMode = InteractableSelectMode.Single;
        bowGrab.throwOnDetach = false;
        bowGrab.trackPosition = true;
        bowGrab.trackRotation = true;
        
        bowGrab.colliders.Clear();
        bowGrab.colliders.Add(bowCollider);

        bowGrab.enabled = false;
        bowGrab.useDynamicAttach = true;

        Primitive(bow, "Bow Grip", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.032f, 0.18f, 0.032f), trimMat, true);

        Transform bowArcObject = Child(bow, "Bow Arc", Vector3.zero, Quaternion.identity);
        bowArcObject.localRotation = Quaternion.Euler(0f, 90f, 0f);
        LineRenderer bowArc = AddIfMissing<LineRenderer>(bowArcObject.gameObject);
        bowArc.useWorldSpace = false;
        bowArc.positionCount = 7;
        bowArc.widthMultiplier = 0.026f;
        bowArc.sharedMaterial = trimMat;
        bowArc.SetPositions(new[]
        {
            new Vector3(0f, 0.48f, 0.02f),
            new Vector3(-0.08f, 0.34f, 0.03f),
            new Vector3(-0.12f, 0.16f, 0.02f),
            new Vector3(-0.13f, 0f, 0f),
            new Vector3(-0.12f, -0.16f, 0.02f),
            new Vector3(-0.08f, -0.34f, 0.03f),
            new Vector3(0f, -0.48f, 0.02f)
        });

        Transform topAnchor = Child(bow, "String Top Anchor", new Vector3(0f, 0.43f, 0f), Quaternion.identity);
        Transform bottomAnchor = Child(bow, "String Bottom Anchor", new Vector3(0f, -0.43f, 0f), Quaternion.identity);
        Transform nockPoint = Child(bow, "Arrow Nock Point", Vector3.zero, Quaternion.identity);

        GameObject pull = Primitive(bow, "Bow String Pull Handle", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.10f, glowMat, false);
        SphereCollider pullCollider = AddIfMissing<SphereCollider>(pull);
        pullCollider.radius = 0.055f;
        pullCollider.isTrigger = false;

        Rigidbody pullBody = AddIfMissing<Rigidbody>(pull);
        pullBody.isKinematic = true;
        pullBody.useGravity = false;

        XRGrabInteractable pullGrab = AddIfMissing<XRGrabInteractable>(pull);
        pullGrab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        pullGrab.selectMode = InteractableSelectMode.Single;
        pullGrab.throwOnDetach = false;
        pullGrab.trackPosition = false;
        pullGrab.trackRotation = false;
        
        pullGrab.colliders.Clear();
        pullGrab.colliders.Add(pullCollider);
        pullGrab.autoFindParentInteractableInHierarchy = false;

        Transform stringObject = Child(bow, "Physical Bow String", Vector3.zero, Quaternion.identity);
        LineRenderer stringLine = AddIfMissing<LineRenderer>(stringObject.gameObject);
        stringLine.useWorldSpace = false;
        stringLine.positionCount = 3;
        stringLine.widthMultiplier = 0.018f;
        stringLine.sharedMaterial = glowMat;
        stringLine.SetPositions(new[] { new Vector3(0f, 0.43f, 0f), Vector3.zero, new Vector3(0f, -0.43f, 0f) });

        Transform arrowPreview = Child(bow, "Nocked Arrow Preview", Vector3.zero, Quaternion.identity);
        if (arrowPreview.childCount == 0)
        {
            Primitive(arrowPreview, "Arrow Shaft", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.36f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.38f, 0.018f), trimMat, true);
            Primitive(arrowPreview, "Arrow Head", PrimitiveType.Capsule, new Vector3(0f, 0f, 0.79f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.06f), projectileMat, true);
            for (int i = 0; i < 3; i++)
            {
                Primitive(arrowPreview, "Arrow Fletching " + i, PrimitiveType.Cube, new Vector3(0f, 0f, -0.04f), Quaternion.Euler(0f, 0f, i * 120f), new Vector3(0.015f, 0.08f, 0.16f), glowMat, true);
            }
        }

        Transform projectileRoot = FindDeepChild(root, "Projectiles");
        MagicRangeGame game = Object.FindFirstObjectByType<MagicRangeGame>();
        VRBowShooter shooter = AddIfMissing<VRBowShooter>(bow.gameObject);
        shooter.Configure(game, pullGrab, pull.transform, topAnchor, bottomAnchor, nockPoint, arrowPreview, projectileRoot, stringLine, trimMat, projectileMat, glowMat);
        shooter.ConfigureFallbackPullController(FindDeepChild(root, "Right Hand Controller"));
        EditorUtility.SetDirty(shooter);

    }

    private static void BuildXRInteractionSimulator(Transform root, Camera playerCamera)
    {
        DisableKeyboardTester(playerCamera);

        Transform simulatorTransform = FindChild(root, "XR Interaction Simulator");
        GameObject simulatorObject = simulatorTransform != null ? simulatorTransform.gameObject : null;
        if (simulatorObject == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.5.1/XR Interaction Simulator/XR Interaction Simulator.prefab");
            if (prefab != null)
            {
                simulatorObject = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (simulatorObject != null)
                {
                    Undo.RegisterCreatedObjectUndo(simulatorObject, "Create XR Interaction Simulator");
                    simulatorObject.name = "XR Interaction Simulator";
                    simulatorObject.transform.SetParent(root, false);
                }
            }
        }

        if (simulatorObject == null)
        {
            simulatorObject = new GameObject("XR Interaction Simulator");
            Undo.RegisterCreatedObjectUndo(simulatorObject, "Create XR Interaction Simulator");
            simulatorObject.transform.SetParent(root, false);
            AddIfMissing<XRInteractionSimulator>(simulatorObject);
        }

        XRInteractionSimulator simulator = AddIfMissing<XRInteractionSimulator>(simulatorObject);
        Transform cameraTransform = playerCamera != null ? playerCamera.transform : null;
        Transform leftController = FindDeepChild(root, "Left Hand Controller");
        Transform rightController = FindDeepChild(root, "Right Hand Controller");

        simulator.cameraTransform = cameraTransform;
        simulator.leftControllerTransform = leftController;
        simulator.rightControllerTransform = rightController;
        simulator.hmdIsTracked = true;
        simulator.leftControllerIsTracked = true;
        simulator.rightControllerIsTracked = true;
        
        GameObject simulatorUiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.5.1/XR Interaction Simulator/UI/XR Interaction Simulator UI.prefab");
        if (simulatorUiPrefab != null)
        {
            simulator.interactionSimulatorUI = simulatorUiPrefab;
        }
        simulator.usePointAndClick = true;

        EditorUtility.SetDirty(simulatorObject);
    }

    private static void BuildDesktopVRTestControls(Transform root, Camera playerCamera)
    {
        DesktopVRTestControls desktopControls = AddIfMissing<DesktopVRTestControls>(root.gameObject);
        Transform origin = FindDeepChild(root, "XR Origin (VR Player)");
        Transform leftController = FindDeepChild(root, "Left Hand Controller");
        Transform rightController = FindDeepChild(root, "Right Hand Controller");
        VRBowShooter shooter = FindDeepChild(root, "XR Grab Bow")?.GetComponent<VRBowShooter>();
        XRInteractionSimulator simulator = FindDeepChild(root, "XR Interaction Simulator")?.GetComponent<XRInteractionSimulator>();
        desktopControls.Configure(origin, playerCamera != null ? playerCamera.transform : null, leftController, rightController, shooter, simulator);
        EditorUtility.SetDirty(desktopControls);
    }

    
    private static void BuildHud(Transform root, Camera playerCamera)
    {
        Transform hudTransform = Child(root, "Range HUD", new Vector3(0f, 2.35f, 3.2f), Quaternion.Euler(12f, 0f, 0f));
        hudTransform.localPosition = new Vector3(0f, 2.35f, 3.2f);
        hudTransform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        GameObject hudObject = hudTransform.gameObject;
        hudObject.transform.localScale = Vector3.one * 0.0032f;

        Canvas canvas = AddIfMissing<Canvas>(hudObject);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = playerCamera;
        canvas.sortingOrder = 20;

        RectTransform hudRect = hudObject.GetComponent<RectTransform>();
        if (hudRect != null)
        {
            hudRect.sizeDelta = new Vector2(980f, 320f);
        }

        CanvasScaler scaler = AddIfMissing<CanvasScaler>(hudObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(980f, 320f);
        scaler.matchWidthOrHeight = 0.5f;
        AddIfMissing<GraphicRaycaster>(hudObject);

        Transform hud = hudObject.transform;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        Text score = TextChild(hud, "Score", new Vector2(24f, -22f), TextAnchor.UpperLeft, 28, font);
        Text wave = TextChild(hud, "Wave", new Vector2(24f, -58f), TextAnchor.UpperLeft, 24, font);
        Text health = TextChild(hud, "Health", new Vector2(24f, -90f), TextAnchor.UpperLeft, 24, font);
        Text enemies = TextChild(hud, "Enemies", new Vector2(24f, -122f), TextAnchor.UpperLeft, 22, font);
        Text status = TextChild(hud, "Status", new Vector2(0f, -22f), TextAnchor.UpperCenter, 30, font);
        Text charge = TextChild(hud, "Charge", new Vector2(0f, 26f), TextAnchor.LowerCenter, 22, font);

        AnchorText(score, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 36f));
        AnchorText(wave, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(health, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(enemies, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(status, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(680f, 42f));
        AnchorText(charge, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(860f, 34f));
    }

    private static Text TextChild(Transform parent, string name, Vector2 anchoredPosition, TextAnchor alignment, int size, Font font)
    {
        Transform textTransform = Child(parent, name, Vector3.zero, Quaternion.identity);
        Text text = AddIfMissing<Text>(textTransform.gameObject);
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, size - 8);
        text.resizeTextMaxSize = size;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rect = text.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchoredPosition = anchoredPosition;
        }
        return text;
    }

    private static void AnchorText(Text text, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
    {
        RectTransform rect = text.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = Mathf.Approximately(anchorMin.x, 0.5f) ? new Vector2(0.5f, anchorMin.y) : anchorMin;
        rect.sizeDelta = size;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private static void GenerateEnemyTextures()
    {
        MakeEnemyTextureAsset("Enemy_Rune_Red", new Color(1f, 0.18f, 0.18f), new Color(0.22f, 0.02f, 0.04f), 0);
        MakeEnemyTextureAsset("Enemy_Eye_Violet", new Color(0.78f, 0.34f, 1f), new Color(0.05f, 0.02f, 0.16f), 1);
        MakeEnemyTextureAsset("Enemy_Circuit_Amber", new Color(1f, 0.68f, 0.12f), new Color(0.16f, 0.08f, 0.01f), 2);
        MakeEnemyTextureAsset("Enemy_Hazard_Lime", new Color(0.42f, 1f, 0.38f), new Color(0.02f, 0.14f, 0.04f), 3);
    }

    private static void MakeEnemyTextureAsset(string textureName, Color primary, Color secondary, int pattern)
    {
        string path = EnemyTextureFolder + "/" + textureName + ".asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            AssetDatabase.CreateAsset(texture, path);
        }

        texture.name = textureName;
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Point;
        PaintEnemyTexture(texture, primary, secondary, pattern);
        EditorUtility.SetDirty(texture);
    }

    private static void PaintEnemyTexture(Texture2D texture, Color primary, Color secondary, int pattern)
    {
        int size = texture.width;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float distance = Vector2.Distance(p, center);
                bool mark;
                if (pattern == 0)
                {
                    mark = Mathf.Abs(distance - 20f) < 2.2f || Mathf.Abs(x - y) < 3 || Mathf.Abs((size - x) - y) < 3;
                }
                else if (pattern == 1)
                {
                    mark = Mathf.Abs((y - 32f) / 10f) + Mathf.Abs((x - 32f) / 24f) < 1f || distance < 5f;
                }
                else if (pattern == 2)
                {
                    mark = x % 16 < 3 || y % 16 < 3 || ((x / 8 + y / 8) % 2 == 0 && distance < 23f);
                }
                else
                {
                    mark = Mathf.Abs((x + y) % 22 - 11) < 3 || Mathf.Abs(distance - 18f) < 2f;
                }

                float glow = mark ? 1f : Mathf.Clamp01(0.25f + Mathf.Sin((x + y) * 0.17f) * 0.08f);
                texture.SetPixel(x, y, Color.Lerp(secondary, primary, glow));
            }
        }

        texture.Apply(false, false);
    }

    
    private static Material MakeMaterial(string fileName, Color color, float emission)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        string path = MaterialFolder + "/" + fileName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.name = fileName;
        material.shader = shader;
        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
        if (emission > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Root(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null)
        {
            return existing;
        }

        GameObject created = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(created, "Create " + name);
        return created;
    }

    private static Transform Child(Transform parent, string childName, Vector3 localPosition, Quaternion localRotation)
    {
        Transform existing = FindChild(parent, childName);
        if (existing != null)
        {
            return existing;
        }

        GameObject child = new GameObject(childName);
        Undo.RegisterCreatedObjectUndo(child, "Create " + childName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPosition;
        child.transform.localRotation = localRotation;
        return child.transform;
    }

    private static Transform FindChild(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName)
            {
                return child;
            }
        }
        return null;
    }

    private static GameObject Primitive(Transform parent, string childName, PrimitiveType primitiveType, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material, bool removeCollider)
    {
        Transform existing = FindChild(parent, childName);
        GameObject child;
        if (existing == null)
        {
            child = GameObject.CreatePrimitive(primitiveType);
            Undo.RegisterCreatedObjectUndo(child, "Create " + childName);
            child.name = childName;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            child.transform.localRotation = localRotation;
            child.transform.localScale = localScale;
        }
        else
        {
            child = existing.gameObject;
        }

        child.transform.localPosition = localPosition;
        child.transform.localRotation = localRotation;
        child.transform.localScale = localScale;

        Renderer renderer = child.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
        }
        if (removeCollider)
        {
            Collider collider = child.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }
        }
        return child;
    }

    private static T AddIfMissing<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        if (component != null)
        {
            return component;
        }

        return Undo.AddComponent<T>(target);
    }


    private static void DisableKeyboardTester(Camera playerCamera)
    {
        if (playerCamera == null)
        {
            return;
        }

        Transform tester = FindChild(playerCamera.transform, "Keyboard Archery Tester");
        if (tester != null)
        {
            tester.gameObject.SetActive(false);
            KeyboardArcheryTester testerComponent = tester.GetComponent<KeyboardArcheryTester>();
            if (testerComponent != null)
            {
                testerComponent.enabled = false;
            }
        }
    }

    private static Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null)
        {
            return null;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName)
            {
                return child;
            }

            Transform nested = FindDeepChild(child, childName);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static InputActionProperty MakeActionProperty(string actionName, InputActionType actionType, string expectedControlType, string binding)
    {
        InputAction action = new InputAction(actionName, actionType, binding, expectedControlType: expectedControlType);
        return new InputActionProperty(action);
    }
}

#pragma warning restore CS0618
#endif
