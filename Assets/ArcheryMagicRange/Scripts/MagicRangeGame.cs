using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LegacyTrackedPoseDriver = UnityEngine.SpatialTracking.TrackedPoseDriver;
using Unity.XR.CoreUtils;
using InputSystemTrackedPoseDriver = UnityEngine.InputSystem.XR.TrackedPoseDriver;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

#pragma warning disable CS0618

public class MagicRangeGame : MonoBehaviour
{
    private enum GamePhase
    {
        Waiting,
        BetweenWaves,
        Wave,
        GameOver
    }

    private enum LevelStyle
    {
        RitualArena = 0,
        FallingBox = 1
    }

    private readonly struct EnemyModelConfig
    {
        public readonly string ResourcePath;
        public readonly string DisplayName;
        public readonly float TargetMaxDimension;
        public readonly int GameplayVariant;
        public readonly Vector3 LocalEulerAngles;

        public bool IsConfigured => !string.IsNullOrEmpty(ResourcePath);

        public EnemyModelConfig(string resourcePath, string displayName, float targetMaxDimension, int gameplayVariant, Vector3 localEulerAngles)
        {
            ResourcePath = resourcePath;
            DisplayName = displayName;
            TargetMaxDimension = targetMaxDimension;
            GameplayVariant = gameplayVariant;
            LocalEulerAngles = localEulerAngles;
        }
    }

    [Header("Loop")]
    [SerializeField] private int startingHealth = 8;
    [SerializeField] private float arenaRadius = 13f;
    [SerializeField] private float firstWaveDelay = 2f;
    [SerializeField] private float nextWaveDelay = 3f;

    [Header("Level")]
    [SerializeField] private LevelStyle levelStyle = LevelStyle.RitualArena;
    [SerializeField] private float fallingBoxHalfExtent = 4.8f;
    [SerializeField] private float fallingBoxSpawnHeight = 7.5f;
    [SerializeField] private float fallingBoxEnemyFallSpeed = 1.85f;
    [SerializeField] private string modeSelectSceneName = "ModeSelect";

    [Header("Spawning")]
    [SerializeField] private float spawnRadius = 12f;
    [SerializeField] private float minSpawnHeight = 0.7f;
    [SerializeField] private float maxSpawnHeight = 3.0f;

    private const string SceneRootName = "Magic Range Scene";
    private const string EnemyTextureResourcePath = "EnemyTextures/";
    private const string XriInputActionsResourcePath = "XRI/XRI Default Input Actions";
    private const string XriOriginPrefabResourcePath = "XRI/XR Origin (XR Rig)";
    private static readonly Vector3 BowHandLocalPosition = new Vector3(0.08f, -0.02f, 0.20f);
    private static readonly Quaternion BowHandLocalRotation = Quaternion.Euler(0f, -90f, 0f);
    private static readonly EnemyModelConfig[] FallingBoxEnemyModels =
    {
        new EnemyModelConfig("Models/barril", "Falling Barrel", 1.05f, 0, Vector3.zero),
        new EnemyModelConfig("Models/Tung", "Falling Tung", 1.2f, 2, Vector3.zero)
    };
    private static readonly EnemyModelConfig[] ArenaEnemyModels =
    {
        new EnemyModelConfig("Models/fly", "Arena Fly", 1.35f, 3, Vector3.zero),
        new EnemyModelConfig("Models/newt", "Arena Newt", 1.15f, 1, Vector3.zero),
        new EnemyModelConfig("Models/Tung", "Arena Tung", 1.2f, 2, Vector3.zero)
    };
    private readonly List<RangeEnemy> liveEnemies = new List<RangeEnemy>();
    private readonly Dictionary<string, GameObject> enemyModelCache = new Dictionary<string, GameObject>();
    private Material[] enemyMaterials;
    private InputActionAsset xriInputActions;

    private GamePhase phase = GamePhase.Waiting;
    private GameObject runtimeRoot;
    private Transform arenaRoot;
    private Transform enemyRoot;
    private Transform projectileRoot;
    private Transform effectsRoot;
    private Transform playerCore;
    private VRBowShooter shooter;
    private XRInteractionSimulator interactionSimulator;

    private Material floorMaterial;
    private Material wallMaterial;
    private Material trimMaterial;
    private Material coreMaterial;
    private Material projectileMaterial;
    private Material weaponGlowMaterial;
    private Font hudFont;

    private Text scoreText;
    private Text waveText;
    private Text healthText;
    private Text enemyText;
    private Text statusText;
    private Text chargeText;

    private int score;
    private int wave;
    private int health;
    private int enemiesRemainingToSpawn;
    private int enemiesSpawnedThisWave;
    private float spawnTimer;
    private float spawnInterval;
    private float phaseTimer;
    private string statusMessage;
    private bool deathBlocksSpawned;
    public Transform ProjectileRoot => projectileRoot;
    public bool CanShoot => phase == GamePhase.Wave || phase == GamePhase.BetweenWaves;

    private void Start()
    {
        BuildRuntime();
        ResetRun();
    }

    private void Update()
    {
        if (ModeSelectPressed())
        {
            SceneManager.LoadScene(modeSelectSceneName);
            return;
        }

        CleanupEnemyList();

        switch (phase)
        {
            case GamePhase.BetweenWaves:
                phaseTimer -= Time.deltaTime;
                statusMessage = phaseTimer > 0.05f
                    ? "Wave " + (wave + 1) + " starts in " + Mathf.CeilToInt(phaseTimer)
                    : "Get ready";

                if (phaseTimer <= 0f)
                {
                    BeginWave();
                }
                break;

            case GamePhase.Wave:
                UpdateWaveSpawning();
                if (enemiesRemainingToSpawn <= 0 && liveEnemies.Count == 0)
                {
                    CompleteWave();
                }
                break;

            case GamePhase.GameOver:
                phaseTimer -= Time.deltaTime;
                statusMessage = "Range over - score " + score + " - restart in " + Mathf.CeilToInt(Mathf.Max(phaseTimer, 0f));
                if (phaseTimer <= 0f || RestartPressed())
                {
                    ResetRun();
                }
                break;
        }

        UpdateHud();
    }

    public void EnemyKilled(RangeEnemy enemy, Vector3 hitPosition)
    {
        if (enemy == null)
        {
            return;
        }

        liveEnemies.Remove(enemy);
        score += enemy.ScoreValue;
        SpawnBurst(hitPosition, enemy.BurstColor, 22, 4.8f);
    }

    public void EnemyReachedCore(RangeEnemy enemy)
    {
        if (enemy == null)
        {
            return;
        }

        liveEnemies.Remove(enemy);
        health = Mathf.Max(0, health - 1);
        SpawnBurst(enemy.transform.position, new Color(1f, 0.25f, 0.18f), 28, 5.5f);
        Destroy(enemy.gameObject);

        if (health <= 0)
        {
            EnterGameOver();
        }
    }

    public void SpawnBurst(Vector3 position, Color color, int particles, float speed)
    {
        if (effectsRoot == null)
        {
            return;
        }

        GameObject effect = new GameObject("Impact Burst");
        effect.transform.SetParent(effectsRoot, false);
        effect.transform.position = position;

        ParticleSystem system = effect.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = 0.45f;
        main.startSpeed = speed;
        main.startSize = 0.08f;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(12, particles);

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(particles, 1, 100)) });

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;

        Destroy(effect, 1.3f);
    }


    private bool ModeSelectPressed()
    {
        return !string.IsNullOrWhiteSpace(modeSelectSceneName)
            && Keyboard.current != null
            && Keyboard.current.mKey.wasPressedThisFrame;
    }
    private void BuildRuntime()
    {
        CreateMaterials();

        runtimeRoot = FindOrCreateRoot(SceneRootName);
        arenaRoot = FindOrCreateChild(runtimeRoot.transform, "Arena");
        enemyRoot = FindOrCreateChild(runtimeRoot.transform, "Enemies");
        projectileRoot = FindOrCreateChild(runtimeRoot.transform, "Projectiles");
        effectsRoot = FindOrCreateChild(runtimeRoot.transform, "Effects");

        ConfigureLighting();
        Camera playerCamera = ConfigureXRPlayer();
        BuildArena();
        BuildVRBow();
        BuildXRInteractionSimulator(playerCamera);
        BuildDesktopVRTestControls(playerCamera);
        BuildHud();
    }

    private void ResetRun()
    {
        ClearChildren(enemyRoot);
        ClearChildren(projectileRoot);
        ClearChildren(effectsRoot);
        liveEnemies.Clear();

        score = 0;
        wave = 0;
        health = startingHealth;
        enemiesRemainingToSpawn = 0;
        enemiesSpawnedThisWave = 0;
        phase = GamePhase.BetweenWaves;
        phaseTimer = firstWaveDelay;
        statusMessage = "Draw and release to shoot";
        deathBlocksSpawned = false;
        UpdateHud();
    }

    private void BeginWave()
    {
        wave++;
        enemiesSpawnedThisWave = 0;
        enemiesRemainingToSpawn = 4 + wave * 2;
        spawnInterval = Mathf.Max(0.45f, 1.15f - wave * 0.06f);
        spawnTimer = 0.25f;
        phase = GamePhase.Wave;
        statusMessage = "Wave " + wave;
    }

    private void UpdateWaveSpawning()
    {
        if (enemiesRemainingToSpawn <= 0)
        {
            return;
        }

        spawnTimer -= Time.deltaTime;
        while (spawnTimer <= 0f && enemiesRemainingToSpawn > 0)
        {
            SpawnEnemy();
            enemiesRemainingToSpawn--;
            enemiesSpawnedThisWave++;
            spawnTimer += spawnInterval;
        }
    }

    private void CompleteWave()
    {
        score += wave * 15;
        phase = GamePhase.BetweenWaves;
        phaseTimer = nextWaveDelay;
        statusMessage = "Wave cleared +" + (wave * 15);
    }

    private void EnterGameOver()
    {
        phase = GamePhase.GameOver;
        phaseTimer = 5f;
        ClearChildren(enemyRoot);
        ClearChildren(projectileRoot);
        liveEnemies.Clear();

        if (!deathBlocksSpawned)
        {
            deathBlocksSpawned = true;
            SpawnDeathBlocks();
        }
    }

    private void SpawnEnemy()
    {
        Vector3 position = GetEnemySpawnPosition();

        int fallbackVariant = Random.Range(0, 4);
        EnemyModelConfig modelConfig;
        GameObject enemyObject = CreateEnemyObject(fallbackVariant, out modelConfig);
        bool usesModel = modelConfig.IsConfigured;
        int variant = usesModel ? modelConfig.GameplayVariant : fallbackVariant;
        string enemyDisplayName = usesModel ? modelConfig.DisplayName : GetEnemyName(variant);

        enemyObject.name = enemyDisplayName + " W" + wave + "-" + enemiesSpawnedThisWave;
        enemyObject.transform.SetParent(enemyRoot, false);
        enemyObject.transform.position = position;

        float randomScale = Random.Range(0.9f, 1.15f);
        enemyObject.transform.localScale = usesModel ? Vector3.one * randomScale : GetEnemyScale(variant) * randomScale;

        Material enemyMaterial = new Material(GetEnemyMaterial(variant));
        enemyMaterial.mainTextureScale = Vector2.one * (variant == 1 ? 1.2f : 1f);
        if (!usesModel)
        {
            ApplyEnemyMaterial(enemyObject, enemyMaterial);
        }

        Collider collider = EnsureEnemyCollider(enemyObject);
        collider.isTrigger = true;

        Rigidbody body = enemyObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (!usesModel)
        {
            DecorateEnemy(enemyObject, variant, enemyMaterial);
        }

        RangeEnemy enemy = enemyObject.AddComponent<RangeEnemy>();
        int enemyHealth = 1 + Mathf.FloorToInt(wave / 4f) + GetEnemyHealthBonus(variant);
        float speed = (Random.Range(0.55f, 0.85f) + wave * 0.05f) * GetEnemySpeedMultiplier(variant);
        if (levelStyle == LevelStyle.FallingBox)
        {
            speed = fallingBoxEnemyFallSpeed + wave * 0.08f + Random.Range(0f, 0.35f);
        }
        int value = 10 + wave * 2 + enemyHealth * 3 + GetEnemyScoreBonus(variant);
        enemy.Initialize(this, playerCore, speed, enemyHealth, value, enemyMaterial.color);

        liveEnemies.Add(enemy);
        SpawnBurst(position, enemyMaterial.color, 10, 2.6f);
    }

    private Vector3 GetEnemySpawnPosition()
    {
        if (levelStyle == LevelStyle.FallingBox)
        {
            float safeExtent = Mathf.Max(1.4f, fallingBoxHalfExtent * 0.74f);
            return new Vector3(
                Random.Range(-safeExtent, safeExtent),
                Random.Range(fallingBoxSpawnHeight - 0.45f, fallingBoxSpawnHeight + 0.75f),
                Random.Range(-safeExtent, safeExtent));
        }

        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 position = direction * spawnRadius;
        position.y = Random.Range(minSpawnHeight, maxSpawnHeight);
        return position;
    }

    private GameObject CreateEnemyObject(int fallbackVariant, out EnemyModelConfig modelConfig)
    {
        if (TryChooseEnemyModel(out modelConfig))
        {
            GameObject modeledEnemy = CreateModeledEnemy(modelConfig);
            if (modeledEnemy != null)
            {
                return modeledEnemy;
            }
        }

        modelConfig = default(EnemyModelConfig);
        return GameObject.CreatePrimitive(GetEnemyPrimitive(fallbackVariant));
    }

    private bool TryChooseEnemyModel(out EnemyModelConfig modelConfig)
    {
        EnemyModelConfig[] models = levelStyle == LevelStyle.FallingBox ? FallingBoxEnemyModels : ArenaEnemyModels;
        if (models == null || models.Length == 0)
        {
            modelConfig = default(EnemyModelConfig);
            return false;
        }

        int startIndex = Random.Range(0, models.Length);
        for (int i = 0; i < models.Length; i++)
        {
            EnemyModelConfig candidate = models[(startIndex + i) % models.Length];
            if (LoadEnemyModelPrefab(candidate.ResourcePath) != null)
            {
                modelConfig = candidate;
                return true;
            }
        }

        modelConfig = default(EnemyModelConfig);
        return false;
    }

    private GameObject LoadEnemyModelPrefab(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath))
        {
            return null;
        }

        GameObject prefab;
        if (enemyModelCache.TryGetValue(resourcePath, out prefab))
        {
            return prefab;
        }

        prefab = Resources.Load<GameObject>(resourcePath);
        enemyModelCache[resourcePath] = prefab;
        if (prefab == null)
        {
            Debug.LogWarning("Enemy model not found at Resources/" + resourcePath + ". Falling back to the generated primitive enemy.");
        }

        return prefab;
    }

    private GameObject CreateModeledEnemy(EnemyModelConfig config)
    {
        GameObject prefab = LoadEnemyModelPrefab(config.ResourcePath);
        if (prefab == null)
        {
            return null;
        }

        GameObject root = new GameObject(config.DisplayName);
        GameObject visual = Instantiate(prefab, root.transform);
        visual.name = config.DisplayName + " Visual";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(config.LocalEulerAngles);
        visual.transform.localScale = Vector3.one;

        NormalizeEnemyVisual(root.transform, visual.transform, config.TargetMaxDimension);
        return root;
    }

    private static void NormalizeEnemyVisual(Transform root, Transform visual, float targetMaxDimension)
    {
        Bounds bounds;
        if (!TryGetLocalRendererBounds(root, out bounds))
        {
            return;
        }

        float maxDimension = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (maxDimension <= 0.0001f)
        {
            return;
        }

        float scale = Mathf.Max(0.1f, targetMaxDimension) / maxDimension;
        visual.localScale *= scale;

        if (TryGetLocalRendererBounds(root, out bounds))
        {
            visual.localPosition -= bounds.center;
        }
    }

    private static bool TryGetLocalRendererBounds(Transform root, out Bounds bounds)
    {
        bounds = new Bounds(Vector3.zero, Vector3.zero);
        if (root == null)
        {
            return false;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            Bounds worldBounds = renderer.bounds;
            Vector3 min = worldBounds.min;
            Vector3 max = worldBounds.max;
            EncapsulateLocalBoundsCorner(root, new Vector3(min.x, min.y, min.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(min.x, min.y, max.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(min.x, max.y, min.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(min.x, max.y, max.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(max.x, min.y, min.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(max.x, min.y, max.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(max.x, max.y, min.z), ref bounds, ref hasBounds);
            EncapsulateLocalBoundsCorner(root, new Vector3(max.x, max.y, max.z), ref bounds, ref hasBounds);
        }

        return hasBounds;
    }

    private static void EncapsulateLocalBoundsCorner(Transform root, Vector3 worldCorner, ref Bounds bounds, ref bool hasBounds)
    {
        Vector3 localCorner = root.InverseTransformPoint(worldCorner);
        if (!hasBounds)
        {
            bounds = new Bounds(localCorner, Vector3.zero);
            hasBounds = true;
            return;
        }

        bounds.Encapsulate(localCorner);
    }


    private static PrimitiveType GetEnemyPrimitive(int variant)
    {
        if (variant == 0)
        {
            return PrimitiveType.Cube;
        }

        return variant == 2 ? PrimitiveType.Capsule : PrimitiveType.Sphere;
    }

    private static Collider EnsureEnemyCollider(GameObject enemyObject)
    {
        Collider collider = enemyObject.GetComponent<Collider>();
        if (collider != null)
        {
            return collider;
        }

        BoxCollider boxCollider = enemyObject.AddComponent<BoxCollider>();
        Bounds localBounds;
        if (TryGetLocalRendererBounds(enemyObject.transform, out localBounds))
        {
            Vector3 boundsSize = localBounds.size;
            float padding = Mathf.Max(0.08f, Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z)) * 0.08f);
            boxCollider.center = localBounds.center;
            boxCollider.size = new Vector3(
                Mathf.Max(0.65f, boundsSize.x + padding),
                Mathf.Max(0.65f, boundsSize.y + padding),
                Mathf.Max(0.65f, boundsSize.z + padding));
        }
        else
        {
            boxCollider.center = Vector3.zero;
            boxCollider.size = Vector3.one * 1.25f;
        }

        return boxCollider;
    }

    private static void ApplyEnemyMaterial(GameObject enemyObject, Material material)
    {
        Renderer[] renderers = enemyObject.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].material = material;
        }
    }

    private string GetEnemyName(int variant)
    {
        switch (variant)
        {
            case 0: return "Rune Shard";
            case 1: return "Watcher Orb";
            case 2: return "Stone Totem";
            default: return "Fast Wisp";
        }
    }

    private Vector3 GetEnemyScale(int variant)
    {
        switch (variant)
        {
            case 0: return new Vector3(0.85f, 0.85f, 0.85f);
            case 1: return new Vector3(0.95f, 0.95f, 0.95f);
            case 2: return new Vector3(0.78f, 1.25f, 0.78f);
            default: return new Vector3(0.55f, 0.55f, 0.55f);
        }
    }

    private int GetEnemyHealthBonus(int variant)
    {
        return variant == 2 ? 2 : (variant == 1 ? 1 : 0);
    }

    private int GetEnemyScoreBonus(int variant)
    {
        return variant == 3 ? 9 : (variant == 2 ? 6 : 0);
    }

    private float GetEnemySpeedMultiplier(int variant)
    {
        switch (variant)
        {
            case 2: return 0.72f;
            case 3: return 1.45f;
            case 1: return 0.88f;
            default: return 1.05f;
        }
    }

    private void DecorateEnemy(GameObject enemyObject, int variant, Material material)
    {
        Color accent = material != null ? Color.Lerp(material.color, Color.white, 0.45f) : Color.white;
        Material accentMaterial = MakeMaterial("Enemy Accent " + variant, accent, 1.4f);

        if (variant == 0)
        {
            CreateEnemyAccent(enemyObject.transform, "Rune Slash A", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 0f, 45f), new Vector3(0.08f, 1.25f, 0.08f), accentMaterial);
            CreateEnemyAccent(enemyObject.transform, "Rune Slash B", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 0f, -45f), new Vector3(0.08f, 1.25f, 0.08f), accentMaterial);
        }
        else if (variant == 1)
        {
            CreateEnemyAccent(enemyObject.transform, "Watcher Eye", PrimitiveType.Sphere, new Vector3(0f, 0f, -0.46f), Quaternion.identity, new Vector3(0.22f, 0.12f, 0.035f), accentMaterial);
        }
        else if (variant == 2)
        {
            CreateEnemyAccent(enemyObject.transform, "Totem Crown", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.95f, 0.08f, 0.95f), accentMaterial);
            CreateEnemyAccent(enemyObject.transform, "Totem Base", PrimitiveType.Cylinder, new Vector3(0f, -0.62f, 0f), Quaternion.identity, new Vector3(0.95f, 0.08f, 0.95f), accentMaterial);
        }
        else
        {
            CreateEnemyAccent(enemyObject.transform, "Wisp Tail", PrimitiveType.Capsule, new Vector3(0f, -0.42f, 0f), Quaternion.identity, new Vector3(0.18f, 0.45f, 0.18f), accentMaterial);
        }
    }

    private void CreateEnemyAccent(Transform parent, string name, PrimitiveType primitive, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material)
    {
        GameObject accent = GameObject.CreatePrimitive(primitive);
        accent.name = name;
        accent.transform.SetParent(parent, false);
        accent.transform.localPosition = localPosition;
        accent.transform.localRotation = localRotation;
        accent.transform.localScale = localScale;
        Renderer renderer = accent.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = material;
        }
        RemoveColliderIfPresent(accent);
    }

    private void SpawnDeathBlocks()
    {
        if (effectsRoot == null)
        {
            return;
        }

        for (int i = 0; i < 58; i++)
        {
            float angle = i * 2.399963f + Random.Range(-0.18f, 0.18f);
            float radius = Random.Range(1.2f, arenaRadius - 0.8f);
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 position = direction * radius;
            position.y = Random.Range(0.08f, 2.4f);

            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Collapse Block";
            block.transform.SetParent(effectsRoot, false);
            block.transform.position = position;
            block.transform.rotation = Random.rotation;
            block.transform.localScale = new Vector3(Random.Range(0.35f, 1.25f), Random.Range(0.22f, 1.65f), Random.Range(0.35f, 1.25f));

            Renderer renderer = block.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = new Material(Random.value > 0.5f ? wallMaterial : trimMaterial);
            }

            Collider collider = block.GetComponent<Collider>();
            if (collider != null)
            {
                collider.isTrigger = true;
            }
        }

        SpawnBurst(playerCore != null ? playerCore.position : Vector3.up, new Color(1f, 0.25f, 0.12f), 70, 7.2f);
    }

    
    private Camera ConfigureXRPlayer()
    {
        GameObject interactionManagerObject = FindOrCreateChild(runtimeRoot.transform, "XR Interaction Manager").gameObject;
        GetOrAddComponent<XRInteractionManager>(interactionManagerObject);

        Camera officialRigCamera = ConfigureOfficialXriRig();
        if (officialRigCamera != null)
        {
            return officialRigCamera;
        }

        Transform originTransform = FindOrCreateChild(runtimeRoot.transform, "XR Origin (VR Player)", Vector3.zero, Quaternion.identity);
        GameObject originObject = originTransform.gameObject;

        XROrigin xrOrigin = GetOrAddComponent<XROrigin>(originObject);
        xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        xrOrigin.CameraYOffset = 1.65f;
        ConfigureXriInputActionManager(originObject);

        GameObject cameraOffset = FindOrCreateChild(originObject.transform, "Camera Offset", new Vector3(0f, 1.65f, 0f), Quaternion.identity).gameObject;
        cameraOffset.transform.localPosition = new Vector3(0f, 1.65f, 0f);

        Camera playerCamera = null;
        Transform childCamera = FindDirectChild(cameraOffset.transform, "VR Main Camera") ?? FindDirectChild(cameraOffset.transform, "Main Camera");
        if (childCamera != null)
        {
            playerCamera = childCamera.GetComponent<Camera>();
        }

        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        bool createdCamera = false;
        if (playerCamera == null)
        {
            GameObject cameraObject = new GameObject("VR Main Camera");
            playerCamera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            createdCamera = true;
        }

        playerCamera.name = "VR Main Camera";
        if (!playerCamera.CompareTag("MainCamera"))
        {
            playerCamera.tag = "MainCamera";
        }

        bool reparentedCamera = playerCamera.transform.parent != cameraOffset.transform;
        if (reparentedCamera)
        {
            playerCamera.transform.SetParent(cameraOffset.transform, false);
        }
        if (createdCamera || reparentedCamera)
        {
            playerCamera.transform.localPosition = Vector3.zero;
            playerCamera.transform.localRotation = Quaternion.identity;
        }
        playerCamera.fieldOfView = 72f;
        playerCamera.nearClipPlane = 0.03f;
        playerCamera.farClipPlane = 80f;
        playerCamera.clearFlags = CameraClearFlags.Skybox;

        LegacyTrackedPoseDriver legacyHeadTracker = playerCamera.GetComponent<LegacyTrackedPoseDriver>();
        if (legacyHeadTracker != null)
        {
            legacyHeadTracker.enabled = false;
        }

        InputSystemTrackedPoseDriver headTracker = GetOrAddComponent<InputSystemTrackedPoseDriver>(playerCamera.gameObject);
        headTracker.trackingType = InputSystemTrackedPoseDriver.TrackingType.RotationAndPosition;
        headTracker.updateType = InputSystemTrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        headTracker.positionInput = MakeXriActionProperty("XRI Head", "Position");
        headTracker.rotationInput = MakeXriActionProperty("XRI Head", "Rotation");
        headTracker.trackingStateInput = MakeXriActionProperty("XRI Head", "Tracking State");

        AudioListener playerAudioListener = GetOrAddComponent<AudioListener>(playerCamera.gameObject);
        DisableExtraAudioListeners(playerAudioListener);

        xrOrigin.CameraFloorOffsetObject = cameraOffset;
        xrOrigin.Camera = playerCamera;

        BuildXRController(cameraOffset.transform, XRNode.LeftHand, "Left Hand Controller", new Vector3(-0.35f, -0.35f, 0.45f), new Color(0.25f, 0.6f, 1f));
        BuildXRController(cameraOffset.transform, XRNode.RightHand, "Right Hand Controller", new Vector3(0.35f, -0.35f, 0.45f), new Color(1f, 0.78f, 0.24f));

        return playerCamera;
    }

    private void BuildXRController(Transform parent, XRNode node, string objectName, Vector3 fallbackLocalPosition, Color color)
    {
        Transform controllerTransform = FindOrCreateChild(parent, objectName, fallbackLocalPosition, Quaternion.identity);
        GameObject controllerObject = controllerTransform.gameObject;
        bool isLeft = node == XRNode.LeftHand;
        string handName = isLeft ? "Left" : "Right";
        string deviceMap = "XRI " + handName;
        string interactionMap = deviceMap + " Interaction";

        XRController legacyController = controllerObject.GetComponent<XRController>();
        if (legacyController != null)
        {
            legacyController.enabled = false;
        }

        LegacyTrackedPoseDriver legacyTracker = controllerObject.GetComponent<LegacyTrackedPoseDriver>();
        if (legacyTracker != null)
        {
            legacyTracker.enabled = false;
        }

        InputSystemTrackedPoseDriver tracker = GetOrAddComponent<InputSystemTrackedPoseDriver>(controllerObject);
        tracker.trackingType = InputSystemTrackedPoseDriver.TrackingType.RotationAndPosition;
        tracker.updateType = InputSystemTrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        tracker.positionInput = MakeXriActionProperty(deviceMap, "Position");
        tracker.rotationInput = MakeXriActionProperty(deviceMap, "Rotation");
        tracker.trackingStateInput = MakeXriActionProperty(deviceMap, "Tracking State");

        ActionBasedController controller = GetOrAddComponent<ActionBasedController>(controllerObject);
        controller.positionAction = MakeXriActionProperty(deviceMap, "Position");
        controller.rotationAction = MakeXriActionProperty(deviceMap, "Rotation");
        controller.trackingStateAction = MakeXriActionProperty(deviceMap, "Tracking State");
        controller.isTrackedAction = MakeXriActionProperty(deviceMap, "Is Tracked");
        controller.hapticDeviceAction = MakeXriActionProperty(deviceMap, "Haptic Device");
        controller.selectAction = MakeXriActionProperty(interactionMap, "Select");
        controller.selectActionValue = MakeXriActionProperty(interactionMap, "Select Value");
        controller.activateAction = MakeXriActionProperty(interactionMap, "Activate");
        controller.activateActionValue = MakeXriActionProperty(interactionMap, "Activate Value");
        controller.uiPressAction = MakeXriActionProperty(interactionMap, "UI Press");
        controller.uiPressActionValue = MakeXriActionProperty(interactionMap, "UI Press Value");
        controller.uiScrollAction = MakeXriActionProperty(interactionMap, "UI Scroll");
        controller.translateAnchorAction = MakeXriActionProperty(interactionMap, "Translate Manipulation");
        controller.rotateAnchorAction = MakeXriActionProperty(interactionMap, "Rotate Manipulation");
        controller.scaleToggleAction = MakeXriActionProperty(interactionMap, "Scale Toggle");
        controller.scaleDeltaAction = MakeXriActionProperty(interactionMap, "Scale Over Time");

        SphereCollider grabCollider = GetOrAddComponent<SphereCollider>(controllerObject);
        grabCollider.radius = 0.14f;
        grabCollider.isTrigger = true;

        Rigidbody body = GetOrAddComponent<Rigidbody>(controllerObject);
        body.isKinematic = true;
        body.useGravity = false;

        XRDirectInteractor directInteractor = GetOrAddComponent<XRDirectInteractor>(controllerObject);
        directInteractor.improveAccuracyWithSphereCollider = true;
        directInteractor.physicsTriggerInteraction = QueryTriggerInteraction.Collide;

        GameObject palm = FindOrCreatePrimitiveChild(controllerObject.transform, "Controller Visual", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.045f, MakeMaterial(objectName + " Visual", color, 0.35f), true);
        RemoveColliderIfPresent(palm);
    }


    private void BuildVRBow()
    {
        Transform bowParent = FindXriController(true) ?? runtimeRoot.transform;
        bool bowInHand = bowParent != runtimeRoot.transform;
        Vector3 bowLocalPosition = bowInHand ? BowHandLocalPosition : new Vector3(0.45f, 1.25f, 0.85f);
        Quaternion bowLocalRotation = bowInHand ? BowHandLocalRotation : Quaternion.identity;
        Transform bowTransform = FindDeepChild(runtimeRoot.transform, "XR Grab Bow");
        if (bowTransform == null)
        {
            bowTransform = FindOrCreateChild(bowParent, "XR Grab Bow", bowLocalPosition, bowLocalRotation);
        }
        if (bowTransform.parent != bowParent)
        {
            bowTransform.SetParent(bowParent, false);
        }
        bowTransform.localPosition = bowLocalPosition;
        bowTransform.localRotation = bowLocalRotation;
        GameObject bowObject = bowTransform.gameObject;

        Rigidbody bowBody = GetOrAddComponent<Rigidbody>(bowObject);
        bowBody.isKinematic = true;
        bowBody.useGravity = false;

        BoxCollider bowCollider = GetOrAddComponent<BoxCollider>(bowObject);
        bowCollider.center = new Vector3(-0.03f, 0f, 0.05f);
        bowCollider.size = new Vector3(0.16f, 0.92f, 0.14f);

        XRGrabInteractable bowGrab = GetOrAddComponent<XRGrabInteractable>(bowObject);
        bowGrab.movementType = XRBaseInteractable.MovementType.Kinematic;
        bowGrab.selectMode = InteractableSelectMode.Single;
        bowGrab.throwOnDetach = false;
        bowGrab.trackPosition = true;
        bowGrab.trackRotation = true;
        
        bowGrab.colliders.Clear();
        bowGrab.colliders.Add(bowCollider);

        bowGrab.enabled = false;
        bowGrab.useDynamicAttach = true;

        GameObject bowGrip = FindOrCreatePrimitiveChild(bowObject.transform, "Bow Grip", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.032f, 0.18f, 0.032f), trimMaterial, true);
        RemoveColliderIfPresent(bowGrip);

        GameObject bowArcObject = FindOrCreateChild(bowObject.transform, "Bow Arc", Vector3.zero, Quaternion.identity).gameObject;
        bowArcObject.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        LineRenderer bowArc = GetOrAddComponent<LineRenderer>(bowArcObject);
        bowArc.useWorldSpace = false;
        bowArc.positionCount = 7;
        bowArc.widthMultiplier = 0.026f;
        bowArc.material = trimMaterial;
        bowArc.startColor = new Color(0.9f, 0.62f, 0.28f);
        bowArc.endColor = new Color(0.9f, 0.62f, 0.28f);
        bowArc.SetPosition(0, new Vector3(0f, 0.48f, 0.02f));
        bowArc.SetPosition(1, new Vector3(-0.08f, 0.34f, 0.03f));
        bowArc.SetPosition(2, new Vector3(-0.12f, 0.16f, 0.02f));
        bowArc.SetPosition(3, new Vector3(-0.13f, 0f, 0f));
        bowArc.SetPosition(4, new Vector3(-0.12f, -0.16f, 0.02f));
        bowArc.SetPosition(5, new Vector3(-0.08f, -0.34f, 0.03f));
        bowArc.SetPosition(6, new Vector3(0f, -0.48f, 0.02f));

        Transform topAnchor = FindOrCreateChild(bowObject.transform, "String Top Anchor", new Vector3(0f, 0.43f, 0f), Quaternion.identity);
        Transform bottomAnchor = FindOrCreateChild(bowObject.transform, "String Bottom Anchor", new Vector3(0f, -0.43f, 0f), Quaternion.identity);
        Transform nockPoint = FindOrCreateChild(bowObject.transform, "Arrow Nock Point", Vector3.zero, Quaternion.identity);

        GameObject pullHandle = FindOrCreatePrimitiveChild(bowObject.transform, "Bow String Pull Handle", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, Vector3.one * 0.10f, weaponGlowMaterial, false);
        SphereCollider pullCollider = GetOrAddComponent<SphereCollider>(pullHandle);
        pullCollider.radius = 0.055f;
        pullCollider.isTrigger = false;

        Rigidbody pullBody = GetOrAddComponent<Rigidbody>(pullHandle);
        pullBody.isKinematic = true;
        pullBody.useGravity = false;

        XRGrabInteractable pullGrab = GetOrAddComponent<XRGrabInteractable>(pullHandle);
        pullGrab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        pullGrab.selectMode = InteractableSelectMode.Single;
        pullGrab.throwOnDetach = false;
        pullGrab.trackPosition = false;
        pullGrab.trackRotation = false;
        
        pullGrab.colliders.Clear();
        pullGrab.colliders.Add(pullCollider);
        pullGrab.autoFindParentInteractableInHierarchy = false;

        GameObject stringObject = FindOrCreateChild(bowObject.transform, "Physical Bow String", Vector3.zero, Quaternion.identity).gameObject;
        LineRenderer stringLine = GetOrAddComponent<LineRenderer>(stringObject);
        stringLine.useWorldSpace = false;
        stringLine.positionCount = 3;
        stringLine.widthMultiplier = 0.018f;
        stringLine.material = weaponGlowMaterial;
        stringLine.startColor = Color.white;
        stringLine.endColor = new Color(0.35f, 0.95f, 1f);

        Transform arrowPreview = FindOrCreateChild(bowObject.transform, "Nocked Arrow Preview", Vector3.zero, Quaternion.identity);

        shooter = GetOrAddComponent<VRBowShooter>(bowObject);
        shooter.Configure(this, pullGrab, pullHandle.transform, topAnchor, bottomAnchor, nockPoint, arrowPreview, projectileRoot, stringLine, trimMaterial, projectileMaterial, weaponGlowMaterial);
        shooter.ConfigureFallbackPullController(FindXriController(false), xriInputActions);
        if (arrowPreview.childCount == 0)
        {
            shooter.BuildArrowModel(arrowPreview, false);
        }
    }

    private void BuildXRInteractionSimulator(Camera playerCamera)
    {
        Transform simulatorTransform = FindDirectChild(runtimeRoot.transform, "XR Interaction Simulator");
        if (simulatorTransform == null)
        {
            GameObject existingSimulator = GameObject.Find("XR Interaction Simulator");
            simulatorTransform = existingSimulator != null ? existingSimulator.transform : null;
        }

        if (simulatorTransform == null)
        {
            return;
        }

        if (simulatorTransform.parent != runtimeRoot.transform)
        {
            simulatorTransform.SetParent(runtimeRoot.transform, true);
        }

        interactionSimulator = simulatorTransform.GetComponent<XRInteractionSimulator>();
        if (interactionSimulator == null)
        {
            return;
        }

        Transform cameraTransform = playerCamera != null ? playerCamera.transform : null;
        Transform leftController = FindXriController(true);
        Transform rightController = FindXriController(false);

        interactionSimulator.cameraTransform = cameraTransform;
        interactionSimulator.leftControllerTransform = leftController;
        interactionSimulator.rightControllerTransform = rightController;
        interactionSimulator.hmdIsTracked = true;
        interactionSimulator.leftControllerIsTracked = true;
        interactionSimulator.rightControllerIsTracked = true;
        
        interactionSimulator.usePointAndClick = true;
    }


    private void BuildDesktopVRTestControls(Camera playerCamera)
    {
        DesktopVRTestControls desktopControls = GetOrAddComponent<DesktopVRTestControls>(runtimeRoot);
        Transform origin = FindDirectChild(runtimeRoot.transform, "XR Origin (XR Rig)") ?? FindDeepChild(runtimeRoot.transform, "XR Origin (VR Player)");
        Transform leftController = FindXriController(true);
        Transform rightController = FindXriController(false);
        desktopControls.Configure(origin, playerCamera != null ? playerCamera.transform : null, leftController, rightController, shooter, interactionSimulator);
        desktopControls.enabled = false;
    }

    
    private void BuildArena()
    {
        if (levelStyle == LevelStyle.FallingBox)
        {
            BuildFallingBoxArena();
            return;
        }

        playerCore = FindOrCreateChild(arenaRoot, "Player Core", new Vector3(0f, 1.05f, 0f), Quaternion.identity);

        FindOrCreatePrimitiveChild(arenaRoot, "Rune Arena Floor", PrimitiveType.Cylinder, new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(arenaRadius * 2f, 0.06f, arenaRadius * 2f), floorMaterial, false);
        FindOrCreatePrimitiveChild(arenaRoot, "Central Platform", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(2.6f, 0.10f, 2.6f), coreMaterial, false);

        GameObject crystal = FindOrCreatePrimitiveChild(arenaRoot, "Core Crystal", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.35f, 0.65f, 0.35f), weaponGlowMaterial, true);
        RemoveColliderIfPresent(crystal);

        int segments = 24;
        float circumference = 2f * Mathf.PI * arenaRadius;
        Vector3 wallSize = new Vector3(circumference / segments * 0.82f, 2.2f, 0.34f);
        for (int i = 0; i < segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            FindOrCreatePrimitiveChild(arenaRoot, "Arena Wall " + i, PrimitiveType.Cube, direction * (arenaRadius + 0.15f) + Vector3.up * 1.05f, Quaternion.LookRotation(direction), wallSize, wallMaterial, false);
        }

        for (int i = 0; i < 8; i++)
        {
            float angle = i / 8f * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            GameObject pylon = FindOrCreatePrimitiveChild(arenaRoot, "Spawn Pylon " + i, PrimitiveType.Cylinder, direction * (arenaRadius - 1.1f) + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0.22f, 0.65f, 0.22f), trimMaterial, true);
            RemoveColliderIfPresent(pylon);
        }
    }

    private void BuildFallingBoxArena()
    {
        float extent = Mathf.Max(2.5f, fallingBoxHalfExtent);
        float wallHeight = Mathf.Max(3.5f, fallingBoxSpawnHeight * 0.62f);

        playerCore = FindOrCreateChild(arenaRoot, "Player Core", new Vector3(0f, 0.82f, 0f), Quaternion.identity);

        FindOrCreatePrimitiveChild(arenaRoot, "Falling Box Floor", PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), Quaternion.identity, new Vector3(extent * 2f + 1.2f, 0.14f, extent * 2f + 1.2f), floorMaterial, false);
        FindOrCreatePrimitiveChild(arenaRoot, "Impact Pit Platform", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(2.2f, 0.12f, 2.2f), coreMaterial, false);

        GameObject core = FindOrCreatePrimitiveChild(arenaRoot, "Falling Box Core Crystal", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.32f, 0.58f, 0.32f), weaponGlowMaterial, true);
        RemoveColliderIfPresent(core);

        FindOrCreatePrimitiveChild(arenaRoot, "Falling Box North Wall", PrimitiveType.Cube, new Vector3(0f, wallHeight * 0.5f, extent), Quaternion.identity, new Vector3(extent * 2f + 0.5f, wallHeight, 0.28f), wallMaterial, false);
        FindOrCreatePrimitiveChild(arenaRoot, "Falling Box South Wall", PrimitiveType.Cube, new Vector3(0f, wallHeight * 0.5f, -extent), Quaternion.identity, new Vector3(extent * 2f + 0.5f, wallHeight, 0.28f), wallMaterial, false);
        FindOrCreatePrimitiveChild(arenaRoot, "Falling Box East Wall", PrimitiveType.Cube, new Vector3(extent, wallHeight * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, wallHeight, extent * 2f + 0.5f), wallMaterial, false);
        FindOrCreatePrimitiveChild(arenaRoot, "Falling Box West Wall", PrimitiveType.Cube, new Vector3(-extent, wallHeight * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, wallHeight, extent * 2f + 0.5f), wallMaterial, false);

        float railY = fallingBoxSpawnHeight + 0.35f;
        FindOrCreatePrimitiveChild(arenaRoot, "Drop Gate North Rail", PrimitiveType.Cube, new Vector3(0f, railY, extent * 0.72f), Quaternion.identity, new Vector3(extent * 1.45f, 0.08f, 0.12f), trimMaterial, true);
        FindOrCreatePrimitiveChild(arenaRoot, "Drop Gate South Rail", PrimitiveType.Cube, new Vector3(0f, railY, -extent * 0.72f), Quaternion.identity, new Vector3(extent * 1.45f, 0.08f, 0.12f), trimMaterial, true);
        FindOrCreatePrimitiveChild(arenaRoot, "Drop Gate East Rail", PrimitiveType.Cube, new Vector3(extent * 0.72f, railY, 0f), Quaternion.identity, new Vector3(0.12f, 0.08f, extent * 1.45f), trimMaterial, true);
        FindOrCreatePrimitiveChild(arenaRoot, "Drop Gate West Rail", PrimitiveType.Cube, new Vector3(-extent * 0.72f, railY, 0f), Quaternion.identity, new Vector3(0.12f, 0.08f, extent * 1.45f), trimMaterial, true);

        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? -extent : extent;
            float z = i % 2 == 0 ? -extent : extent;
            GameObject pylon = FindOrCreatePrimitiveChild(arenaRoot, "Falling Box Corner Pylon " + i, PrimitiveType.Cylinder, new Vector3(x, wallHeight + 0.45f, z), Quaternion.identity, new Vector3(0.22f, 0.62f, 0.22f), trimMaterial, true);
            RemoveColliderIfPresent(pylon);
        }
    }

    private void BuildHud()
    {
        Transform canvasTransform = FindOrCreateChild(runtimeRoot.transform, "Range HUD", new Vector3(0f, 2.35f, 3.2f), Quaternion.Euler(12f, 0f, 0f));
        canvasTransform.localPosition = new Vector3(0f, 2.35f, 3.2f);
        canvasTransform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        GameObject canvasObject = canvasTransform.gameObject;
        if (canvasTransform.localScale == Vector3.one)
        {
            canvasTransform.localScale = Vector3.one * 0.0032f;
        }

        Canvas canvas = GetOrAddComponent<Canvas>(canvasObject);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 20;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        if (canvasRect != null)
        {
            canvasRect.sizeDelta = new Vector2(980f, 320f);
        }

        CanvasScaler scaler = GetOrAddComponent<CanvasScaler>(canvasObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(980f, 320f);
        scaler.matchWidthOrHeight = 0.5f;
        GetOrAddComponent<GraphicRaycaster>(canvasObject);

        scoreText = CreateText(canvasObject.transform, "Score", new Vector2(24f, -22f), TextAnchor.UpperLeft, 28);
        waveText = CreateText(canvasObject.transform, "Wave", new Vector2(24f, -58f), TextAnchor.UpperLeft, 24);
        healthText = CreateText(canvasObject.transform, "Health", new Vector2(24f, -90f), TextAnchor.UpperLeft, 24);
        enemyText = CreateText(canvasObject.transform, "Enemies", new Vector2(24f, -122f), TextAnchor.UpperLeft, 22);
        statusText = CreateText(canvasObject.transform, "Status", new Vector2(0f, -22f), TextAnchor.UpperCenter, 30);
        chargeText = CreateText(canvasObject.transform, "Charge", new Vector2(0f, 26f), TextAnchor.LowerCenter, 22);

        AnchorText(scoreText, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 36f));
        AnchorText(waveText, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(healthText, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(enemyText, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(360f, 32f));
        AnchorText(statusText, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(680f, 42f));
        AnchorText(chargeText, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(860f, 34f));
    }

    private Text CreateText(Transform parent, string name, Vector2 anchoredPosition, TextAnchor alignment, int size)
    {
        Transform existing = FindDirectChild(parent, name);
        GameObject textObject;
        if (existing == null)
        {
            textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);
        }
        else
        {
            textObject = existing.gameObject;
        }

        Text text = GetOrAddComponent<Text>(textObject);
        text.font = hudFont;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, size - 8);
        text.resizeTextMaxSize = size;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rect = text.GetComponent<RectTransform>();
        rect.anchoredPosition = anchoredPosition;
        return text;
    }

    private static void AnchorText(Text text, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
    {
        RectTransform rect = text.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = anchorMin;
        if (Mathf.Approximately(anchorMin.x, 0.5f))
        {
            rect.pivot = new Vector2(0.5f, anchorMin.y);
        }
        rect.sizeDelta = size;
    }

    private void UpdateHud()
    {
        if (scoreText == null)
        {
            return;
        }

        int activeEnemies = liveEnemies.Count + enemiesRemainingToSpawn;
        bool vrCharging = shooter != null && shooter.IsCharging;
        float chargePercent = shooter != null ? shooter.ChargePercent : 0f;

        scoreText.text = "Score: " + score;
        waveText.text = "Wave: " + wave;
        healthText.text = "Core: " + new string('|', Mathf.Max(health, 0));
        enemyText.text = "Targets: " + activeEnemies;
        statusText.text = statusMessage;
        chargeText.text = vrCharging
            ? "Draw " + Mathf.RoundToInt(chargePercent * 100f) + "%"
            : "VR mode: grip the glowing string, draw, and release. M: mode select.";
    }

    private void ConfigureLighting()
    {
        MagicRangeSpaceBackground.Apply();

        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.015f, 0.02f, 0.04f);
        RenderSettings.fogDensity = 0.018f;
        RenderSettings.ambientLight = new Color(0.13f, 0.16f, 0.20f);

        Light existingLight = FindFirstObjectByType<Light>();
        if (existingLight != null)
        {
            existingLight.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            existingLight.intensity = 1.2f;
            existingLight.color = new Color(0.78f, 0.88f, 1f);
        }

        Transform rimTransform = FindDirectChild(runtimeRoot.transform, "Cyan Rim Light") ?? FindDirectChild(runtimeRoot.transform, "Runtime Cyan Rim Light");
        if (rimTransform == null)
        {
            rimTransform = new GameObject("Cyan Rim Light").transform;
            rimTransform.SetParent(runtimeRoot.transform, false);
            rimTransform.localPosition = new Vector3(-5f, 6f, -4f);
        }
        else
        {
            rimTransform.name = "Cyan Rim Light";
        }

        Light light = GetOrAddComponent<Light>(rimTransform.gameObject);
        light.type = LightType.Point;
        light.range = 18f;
        light.intensity = 3.5f;
        light.color = new Color(0.2f, 0.85f, 1f);
    }

    private void CreateMaterials()
    {
        floorMaterial = MakeMaterial("Obsidian Floor", new Color(0.05f, 0.07f, 0.09f), 0f);
        wallMaterial = MakeMaterial("Night Wall", new Color(0.08f, 0.10f, 0.14f), 0f);
        trimMaterial = MakeMaterial("Bronze Trim", new Color(0.9f, 0.62f, 0.28f), 0.15f);
        coreMaterial = MakeMaterial("Core Platform", new Color(0.12f, 0.18f, 0.22f), 0.2f);
        projectileMaterial = MakeMaterial("Magic Projectile", new Color(0.35f, 0.95f, 1f), 1.8f);
        weaponGlowMaterial = MakeMaterial("Weapon Glow", new Color(0.35f, 0.95f, 1f), 2.2f);
        enemyMaterials = BuildEnemyMaterials();

        hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (hudFont == null)
        {
            hudFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        if (hudFont == null)
        {
            hudFont = Font.CreateDynamicFontFromOSFont("Arial", 24);
        }
    }

    private Material GetEnemyMaterial(int variant)
    {
        if (enemyMaterials == null || enemyMaterials.Length == 0)
        {
            enemyMaterials = BuildEnemyMaterials();
        }

        return enemyMaterials[Mathf.Abs(variant) % enemyMaterials.Length];
    }

    private static Material MakeMaterial(string materialName, Color color, float emission)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material material = new Material(shader);
        material.name = materialName;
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
        return material;
    }

    private Material[] BuildEnemyMaterials()
    {
        return new[]
        {
            MakeTexturedEnemyMaterial("Ruby Rune Target", new Color(1f, 0.18f, 0.18f), new Color(0.22f, 0.02f, 0.04f), 0.85f, "Enemy_Rune_Red", 0),
            MakeTexturedEnemyMaterial("Violet Watcher Target", new Color(0.78f, 0.34f, 1f), new Color(0.05f, 0.02f, 0.16f), 1.0f, "Enemy_Eye_Violet", 1),
            MakeTexturedEnemyMaterial("Amber Circuit Target", new Color(1f, 0.68f, 0.12f), new Color(0.16f, 0.08f, 0.01f), 0.75f, "Enemy_Circuit_Amber", 2),
            MakeTexturedEnemyMaterial("Lime Hazard Target", new Color(0.42f, 1f, 0.38f), new Color(0.02f, 0.14f, 0.04f), 0.9f, "Enemy_Hazard_Lime", 3)
        };
    }

    private Material MakeTexturedEnemyMaterial(string materialName, Color primary, Color secondary, float emission, string textureName, int pattern)
    {
        Material material = MakeMaterial(materialName, primary, emission);
        Texture2D texture = Resources.Load<Texture2D>(EnemyTextureResourcePath + textureName);
        if (texture == null)
        {
            texture = CreatePatternTexture(textureName, primary, secondary, pattern);
        }

        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", texture);
        }
        return material;
    }

    private static Texture2D CreatePatternTexture(string textureName, Color primary, Color secondary, int pattern)
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = textureName;
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Point;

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

                float glow = mark ? 1f : Mathf.Clamp01(0.25f + (Mathf.Sin((x + y) * 0.17f) * 0.08f));
                texture.SetPixel(x, y, Color.Lerp(secondary, primary, glow));
            }
        }

        texture.Apply();
        return texture;
    }

    
    private void CleanupEnemyList()
    {
        for (int i = liveEnemies.Count - 1; i >= 0; i--)
        {
            if (liveEnemies[i] == null)
            {
                liveEnemies.RemoveAt(i);
            }
        }
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    private static bool RestartPressed()
    {
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
    }


    private GameObject FindOrCreateRoot(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        if (existing != null)
        {
            return existing;
        }

        return new GameObject(objectName);
    }

    private static Transform FindOrCreateChild(Transform parent, string childName)
    {
        return FindOrCreateChild(parent, childName, Vector3.zero, Quaternion.identity);
    }

    private static Transform FindOrCreateChild(Transform parent, string childName, Vector3 defaultLocalPosition, Quaternion defaultLocalRotation)
    {
        Transform existing = FindDirectChild(parent, childName);
        if (existing != null)
        {
            return existing;
        }

        GameObject child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = defaultLocalPosition;
        child.transform.localRotation = defaultLocalRotation;
        return child.transform;
    }

    private static Transform FindDirectChild(Transform parent, string childName)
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

    private static GameObject FindOrCreatePrimitiveChild(Transform parent, string childName, PrimitiveType primitiveType, Vector3 defaultLocalPosition, Quaternion defaultLocalRotation, Vector3 defaultLocalScale, Material material, bool removeCollider)
    {
        Transform existing = FindDirectChild(parent, childName);
        GameObject child;
        bool created = existing == null;
        if (created)
        {
            child = GameObject.CreatePrimitive(primitiveType);
            child.name = childName;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = defaultLocalPosition;
            child.transform.localRotation = defaultLocalRotation;
            child.transform.localScale = defaultLocalScale;
        }
        else
        {
            child = existing.gameObject;
        }

        child.transform.localPosition = defaultLocalPosition;
        child.transform.localRotation = defaultLocalRotation;
        child.transform.localScale = defaultLocalScale;

        Renderer renderer = child.GetComponent<Renderer>();
        if (renderer != null && material != null && (created || renderer.sharedMaterial == null || renderer.sharedMaterial.name == "Default-Material"))
        {
            renderer.material = material;
        }
        if (removeCollider)
        {
            RemoveColliderIfPresent(child);
        }

        return child;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        if (component != null)
        {
            return component;
        }

        return target.AddComponent<T>();
    }

    private static void RemoveColliderIfPresent(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }
    }


    private static InputActionProperty MakeActionProperty(string actionName, InputActionType actionType, string expectedControlType, string binding)
    {
        InputAction action = new InputAction(actionName, actionType, binding, expectedControlType: expectedControlType);
        return new InputActionProperty(action);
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


    private void LoadXriInputActions()
    {
        if (xriInputActions != null)
        {
            return;
        }

        xriInputActions = Resources.Load<InputActionAsset>(XriInputActionsResourcePath);
        if (xriInputActions == null)
        {
            Debug.LogWarning("XRI Default Input Actions not found at Resources/" + XriInputActionsResourcePath + ". Falling back to minimal generated XR bindings.");
            return;
        }

        xriInputActions.Enable();
    }

    private void ConfigureXriInputActionManager(GameObject originObject)
    {
        LoadXriInputActions();
        if (xriInputActions == null || originObject == null)
        {
            return;
        }

        InputActionManager actionManager = GetOrAddComponent<InputActionManager>(originObject);
        actionManager.actionAssets = new List<InputActionAsset> { xriInputActions };
        xriInputActions.Enable();
    }

    private InputActionProperty MakeXriActionProperty(string mapName, string actionName)
    {
        LoadXriInputActions();
        if (xriInputActions != null)
        {
            InputActionMap actionMap = xriInputActions.FindActionMap(mapName, false);
            InputAction action = actionMap != null ? actionMap.FindAction(actionName, false) : null;
            if (action != null)
            {
                return new InputActionProperty(action);
            }

            Debug.LogWarning("XRI action not found: " + mapName + "/" + actionName + ". Falling back to minimal generated binding.");
        }

        return MakeFallbackXriActionProperty(mapName, actionName);
    }

    private static InputActionProperty MakeFallbackXriActionProperty(string mapName, string actionName)
    {
        bool isHead = mapName == "XRI Head";
        bool isLeft = mapName.StartsWith("XRI Left");
        bool isRight = mapName.StartsWith("XRI Right");
        string hand = isLeft ? "LeftHand" : "RightHand";
        string prefix = isHead ? "<XRHMD>/" : "<XRController>{" + hand + "}/";

        if (isHead)
        {
            if (actionName == "Position") return MakeActionProperty("XRI Head Position", InputActionType.Value, "Vector3", prefix + "centerEyePosition");
            if (actionName == "Rotation") return MakeActionProperty("XRI Head Rotation", InputActionType.Value, "Quaternion", prefix + "centerEyeRotation");
            if (actionName == "Tracking State") return MakeActionProperty("XRI Head Tracking State", InputActionType.Value, "Integer", prefix + "trackingState");
        }

        if (isLeft || isRight)
        {
            if (actionName == "Position") return MakeActionProperty(mapName + " Position", InputActionType.Value, "Vector3", prefix + "devicePosition");
            if (actionName == "Rotation") return MakeActionProperty(mapName + " Rotation", InputActionType.Value, "Quaternion", prefix + "deviceRotation");
            if (actionName == "Tracking State") return MakeActionProperty(mapName + " Tracking State", InputActionType.Value, "Integer", prefix + "trackingState");
            if (actionName == "Is Tracked") return MakeActionProperty(mapName + " Is Tracked", InputActionType.Button, "Button", prefix + "isTracked");
            if (actionName == "Select") return MakeActionProperty(mapName + " Select", InputActionType.Button, "Button", prefix + "gripPressed");
            if (actionName == "Select Value") return MakeActionProperty(mapName + " Select Value", InputActionType.Value, "Axis", prefix + "grip");
            if (actionName == "Activate") return MakeActionProperty(mapName + " Activate", InputActionType.Button, "Button", prefix + "triggerPressed");
            if (actionName == "Activate Value") return MakeActionProperty(mapName + " Activate Value", InputActionType.Value, "Axis", prefix + "trigger");
            if (actionName == "UI Press") return MakeActionProperty(mapName + " UI Press", InputActionType.Button, "Button", prefix + "triggerPressed");
            if (actionName == "UI Press Value") return MakeActionProperty(mapName + " UI Press Value", InputActionType.Value, "Axis", prefix + "trigger");
            if (actionName == "UI Scroll" || actionName.Contains("Manipulation") || actionName == "Scale Over Time") return MakeActionProperty(mapName + " " + actionName, InputActionType.Value, "Vector2", prefix + "primary2DAxis");
            if (actionName == "Scale Toggle") return MakeActionProperty(mapName + " Scale Toggle", InputActionType.Button, "Button", prefix + "primaryButton");
        }

        return new InputActionProperty(new InputAction(mapName + " " + actionName));
    }


    private Transform FindXriController(bool left)
    {
        string stabilizedAttachName = left ? "Left Controller Stabilized Attach" : "Right Controller Stabilized Attach";
        string officialName = left ? "Left Controller" : "Right Controller";
        string legacyName = left ? "Left Hand Controller" : "Right Hand Controller";
        Transform root = runtimeRoot != null ? runtimeRoot.transform : null;
        return FindDeepChild(root, stabilizedAttachName)
            ?? FindDeepChild(root, officialName)
            ?? FindDeepChild(root, legacyName);
    }


    private Camera ConfigureOfficialXriRig()
    {
        GameObject rigPrefab = Resources.Load<GameObject>(XriOriginPrefabResourcePath);
        if (rigPrefab == null || runtimeRoot == null)
        {
            return null;
        }

        Transform rigTransform = FindDirectChild(runtimeRoot.transform, "XR Origin (XR Rig)");
        if (rigTransform == null)
        {
            Transform legacyRig = FindDirectChild(runtimeRoot.transform, "XR Origin (VR Player)");
            if (legacyRig != null)
            {
                Destroy(legacyRig.gameObject);
            }

            GameObject rigObject = Instantiate(rigPrefab, runtimeRoot.transform);
            rigObject.name = "XR Origin (XR Rig)";
            rigTransform = rigObject.transform;
            rigTransform.localPosition = Vector3.zero;
            rigTransform.localRotation = Quaternion.identity;
        }

        XROrigin xrOrigin = GetOrAddComponent<XROrigin>(rigTransform.gameObject);
        xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        xrOrigin.CameraYOffset = 1.65f;

        InputActionManager actionManager = GetOrAddComponent<InputActionManager>(rigTransform.gameObject);
        LoadXriInputActions();
        if (xriInputActions != null)
        {
            actionManager.actionAssets = new List<InputActionAsset> { xriInputActions };
            xriInputActions.Enable();
        }

        Transform cameraOffset = FindDeepChild(rigTransform, "Camera Offset");
        if (cameraOffset != null)
        {
            xrOrigin.CameraFloorOffsetObject = cameraOffset.gameObject;
        }

        SetControllerRootActive(rigTransform, "Left Controller");
        SetControllerRootActive(rigTransform, "Right Controller");

        Camera playerCamera = rigTransform.GetComponentInChildren<Camera>(true);
        if (playerCamera == null)
        {
            return null;
        }

        playerCamera.name = "VR Main Camera";
        if (!playerCamera.CompareTag("MainCamera"))
        {
            playerCamera.tag = "MainCamera";
        }
        playerCamera.fieldOfView = 72f;
        playerCamera.nearClipPlane = 0.03f;
        playerCamera.farClipPlane = 80f;
        playerCamera.clearFlags = CameraClearFlags.Skybox;
        AudioListener playerAudioListener = GetOrAddComponent<AudioListener>(playerCamera.gameObject);
        DisableExtraAudioListeners(playerAudioListener);
        xrOrigin.Camera = playerCamera;

        return playerCamera;
    }


    private static void DisableExtraAudioListeners(AudioListener keep)
    {
        AudioListener[] listeners = FindObjectsOfType<AudioListener>();
        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener listener = listeners[i];
            if (listener != null && listener != keep)
            {
                listener.enabled = false;
            }
        }
    }


    private static void SetControllerRootActive(Transform rigTransform, string controllerName)
    {
        Transform controller = FindDeepChild(rigTransform, controllerName);
        if (controller != null && !controller.gameObject.activeSelf)
        {
            controller.gameObject.SetActive(true);
        }
    }
}
