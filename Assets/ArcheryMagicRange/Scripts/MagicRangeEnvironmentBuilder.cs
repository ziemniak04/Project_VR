using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class MagicRangeEnvironmentBuilder
{
    private const string GeneratedMeshPrefix = "MagicRangeGenerated";

    public sealed class BuildResult
    {
        public Transform Root;
        public Transform AtmosphereRoot;
        public GameObject Floor;
        public GameObject SkyDome;
        public MagicRangeMaterials.MaterialSet Materials;
        public MagicRangeTheme.ArenaSettings ArenaSettings;
        public readonly List<GameObject> CreatedObjects = new List<GameObject>();

        public GameObject FindCreatedObject(string objectName)
        {
            for (int i = 0; i < CreatedObjects.Count; i++)
            {
                GameObject candidate = CreatedObjects[i];
                if (candidate != null && candidate.name == objectName)
                {
                    return candidate;
                }
            }

            return null;
        }
    }

    public static BuildResult BuildOrRefresh(Transform parent)
    {
        MagicRangeTheme.Theme theme = MagicRangeTheme.CreateDarkRitualTheme();
        MagicRangeMaterials.MaterialSet materials = MagicRangeMaterials.CreateRuntimeSet(theme);
        return BuildOrRefresh(parent, materials, theme.Arena, theme.Atmosphere);
    }

    public static BuildResult BuildOrRefresh(Transform parent, MagicRangeTheme.Theme theme)
    {
        MagicRangeTheme.Theme activeTheme = theme != null ? theme.Clone() : MagicRangeTheme.CreateDarkRitualTheme();
        MagicRangeMaterials.MaterialSet materials = MagicRangeMaterials.CreateRuntimeSet(activeTheme);
        return BuildOrRefresh(parent, materials, activeTheme.Arena, activeTheme.Atmosphere);
    }

    public static BuildResult BuildOrRefresh(Transform parent, MagicRangeMaterials.MaterialSet materials)
    {
        MagicRangeTheme.Theme theme = materials != null && materials.Theme != null ? materials.Theme : MagicRangeTheme.CreateDarkRitualTheme();
        return BuildOrRefresh(parent, materials, theme.Arena, theme.Atmosphere);
    }

    public static BuildResult BuildOrRefresh(Transform parent, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings arenaSettings)
    {
        MagicRangeTheme.Theme theme = materials != null && materials.Theme != null ? materials.Theme : MagicRangeTheme.CreateDarkRitualTheme();
        return BuildOrRefresh(parent, materials, arenaSettings, theme.Atmosphere);
    }

    public static BuildResult BuildOrRefresh(Transform parent, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings arenaSettings, MagicRangeTheme.AtmosphereSettings atmosphereSettings)
    {
        MagicRangeTheme.Theme fallbackTheme = MagicRangeTheme.CreateDarkRitualTheme();
        MagicRangeMaterials.MaterialSet activeMaterials = materials != null ? materials : MagicRangeMaterials.CreateRuntimeSet(fallbackTheme);
        MagicRangeTheme.ArenaSettings activeArena = arenaSettings != null ? arenaSettings.Clone() : fallbackTheme.Arena.Clone();
        MagicRangeTheme.AtmosphereSettings activeAtmosphere = atmosphereSettings != null ? atmosphereSettings.Clone() : fallbackTheme.Atmosphere.Clone();

        Transform root = FindOrCreateOwnedRoot(parent, activeArena.EnvironmentRootName);
        ClearChildren(root);

        BuildResult result = new BuildResult();
        result.Root = root;
        result.Materials = activeMaterials;
        result.ArenaSettings = activeArena;

        BuildFloor(root, activeMaterials, activeArena, result);
        BuildCore(root, activeMaterials, result);
        BuildBrokenWalls(root, activeMaterials, activeArena, result);
        BuildButtresses(root, activeMaterials, activeArena, result);
        BuildObelisks(root, activeMaterials, activeArena, result);
        result.SkyDome = BuildSkyDome(root, activeMaterials, activeArena, result);
        result.AtmosphereRoot = ConfigureAtmosphere(root, activeAtmosphere);

        return result;
    }

    public static Transform ConfigureAtmosphere(Transform parent)
    {
        return ConfigureAtmosphere(parent, MagicRangeTheme.CreateDefaultAtmosphereSettings());
    }

    public static Transform ConfigureAtmosphere(Transform parent, MagicRangeTheme.AtmosphereSettings settings)
    {
        MagicRangeTheme.AtmosphereSettings activeSettings = settings != null ? settings.Clone() : MagicRangeTheme.CreateDefaultAtmosphereSettings();
        Transform atmosphereRoot = FindOrCreateOwnedRoot(parent, activeSettings.AtmosphereRootName);
        ClearChildren(atmosphereRoot);

        RenderSettings.fog = true;
        RenderSettings.fogMode = activeSettings.FogMode;
        RenderSettings.fogColor = activeSettings.FogColor;
        RenderSettings.fogDensity = activeSettings.FogDensity;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = activeSettings.AmbientColor;

        Light directional = CreateLight(atmosphereRoot, "Ritual Moon Directional Light", LightType.Directional);
        directional.transform.localRotation = Quaternion.Euler(activeSettings.DirectionalLightEuler);
        directional.color = activeSettings.DirectionalLightColor;
        directional.intensity = activeSettings.DirectionalLightIntensity;

        Light rim = CreateLight(atmosphereRoot, "Cyan Rim Ritual Light", LightType.Point);
        rim.transform.localPosition = activeSettings.RimLightPosition;
        rim.color = activeSettings.RimLightColor;
        rim.intensity = activeSettings.RimLightIntensity;
        rim.range = activeSettings.RimLightRange;

        Light blood = CreateLight(atmosphereRoot, "Blood Fill Ritual Light", LightType.Point);
        blood.transform.localPosition = activeSettings.BloodFillPosition;
        blood.color = activeSettings.BloodFillColor;
        blood.intensity = activeSettings.BloodFillIntensity;
        blood.range = activeSettings.BloodFillRange;

        Light core = CreateLight(atmosphereRoot, "Core Glow Ritual Light", LightType.Point);
        core.transform.localPosition = activeSettings.CoreGlowPosition;
        core.color = activeSettings.CoreGlowColor;
        core.intensity = activeSettings.CoreGlowIntensity;
        core.range = activeSettings.CoreGlowRange;

        return atmosphereRoot;
    }

    private static void BuildFloor(Transform root, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings settings, BuildResult result)
    {
        Mesh floorMesh = CreateDiscMesh(settings.FloorRadius, settings.RingSegments);
        GameObject floor = CreateMeshObject(root, "Obsidian Ritual Floor Disc", floorMesh, new Vector3(0f, -0.045f, 0f), Quaternion.identity, Vector3.one, materials.FloorStone, true, result);
        result.Floor = floor;

        CreateMeshObject(root, "Inner Cyan Rune Floor Ring", CreateAnnulusMesh(settings.InnerRingRadius - 0.34f, settings.InnerRingRadius, settings.RingSegments), new Vector3(0f, -0.018f, 0f), Quaternion.identity, Vector3.one, materials.FloorRune, false, result);
        CreateMeshObject(root, "Middle Cyan Rune Floor Ring", CreateAnnulusMesh(settings.MiddleRingInnerRadius, settings.MiddleRingOuterRadius, settings.RingSegments), new Vector3(0f, -0.015f, 0f), Quaternion.identity, Vector3.one, materials.FloorRune, false, result);
        CreateMeshObject(root, "Outer Bloodlit Rune Floor Ring", CreateAnnulusMesh(settings.OuterRingInnerRadius, settings.OuterRingOuterRadius, settings.RingSegments), new Vector3(0f, -0.012f, 0f), Quaternion.identity, Vector3.one, materials.WallEdge, false, result);
        CreateMeshObject(root, "Low Ritual Mist Floor Ring", CreateAnnulusMesh(settings.MiddleRingOuterRadius + 0.35f, settings.OuterRingInnerRadius - 0.25f, settings.RingSegments), new Vector3(0f, 0.018f, 0f), Quaternion.identity, Vector3.one, materials.MistGlass, false, result);

        float spokeInner = settings.InnerRingRadius + 0.55f;
        float spokeOuter = settings.OuterRingInnerRadius - 0.45f;
        float spokeLength = Mathf.Max(0.1f, spokeOuter - spokeInner);
        float spokeCenterRadius = spokeInner + spokeLength * 0.5f;
        for (int i = 0; i < settings.RadialTrimCount; i++)
        {
            float angle = i / (float)settings.RadialTrimCount * Mathf.PI * 2f;
            Vector3 direction = Direction(angle);
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            CreatePrimitiveObject(root, "Radial Bronze Trim " + i.ToString("00"), PrimitiveType.Cube, direction * spokeCenterRadius + Vector3.up * 0.03f, rotation, new Vector3(0.055f, 0.045f, spokeLength), materials.RadialTrim, true, result);

            if (i % 2 == 0)
            {
                CreatePrimitiveObject(root, "Outer Ritual Tick " + i.ToString("00"), PrimitiveType.Cube, direction * (settings.OuterRingOuterRadius + 0.28f) + Vector3.up * 0.035f, rotation, new Vector3(0.34f, 0.052f, 0.08f), materials.RadialTrim, true, result);
            }
        }
    }

    private static void BuildCore(Transform root, MagicRangeMaterials.MaterialSet materials, BuildResult result)
    {
        CreatePrimitiveObject(root, "Cold Core Platform", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(3.15f, 0.12f, 3.15f), materials.CoreStone, false, result);
        CreatePrimitiveObject(root, "Ritual Core Crystal", PrimitiveType.Cylinder, new Vector3(0f, 0.78f, 0f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.38f, 0.72f, 0.38f), materials.RitualGlow, true, result);
        CreatePrimitiveObject(root, "Ritual Core Halo", PrimitiveType.Cylinder, new Vector3(0f, 1.28f, 0f), Quaternion.identity, new Vector3(1.28f, 0.018f, 1.28f), materials.FloorRune, true, result);
    }

    private static void BuildBrokenWalls(Transform root, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings settings, BuildResult result)
    {
        int segments = Mathf.Max(8, settings.WallSegments);
        float circumference = Mathf.PI * 2f * settings.WallRadius;
        float baseWidth = circumference / segments * 0.68f;

        for (int i = 0; i < segments; i++)
        {
            if (i % 9 == 4 || i % 13 == 7)
            {
                continue;
            }

            float angle = i / (float)segments * Mathf.PI * 2f;
            Vector3 direction = Direction(angle);
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            float height = 1.05f + (i % 5) * 0.26f;
            if (i % 6 == 0)
            {
                height *= 0.62f;
            }

            float width = baseWidth * (i % 7 == 0 ? 0.58f : 1f);
            Vector3 position = direction * settings.WallRadius + Vector3.up * (height * 0.5f);
            CreatePrimitiveObject(root, "Broken Wall Segment " + i.ToString("00"), PrimitiveType.Cube, position, rotation, new Vector3(width, height, settings.WallThickness), materials.WallStone, false, result);

            if (i % 4 == 1)
            {
                Vector3 fracturePosition = direction * (settings.WallRadius - settings.WallThickness * 0.53f) + Vector3.up * (height * 0.54f);
                CreatePrimitiveObject(root, "Bloodlit Wall Fracture " + i.ToString("00"), PrimitiveType.Cube, fracturePosition, rotation, new Vector3(0.07f, height * 0.70f, 0.035f), materials.WallEdge, true, result);
            }
        }
    }

    private static void BuildButtresses(Transform root, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings settings, BuildResult result)
    {
        int count = Mathf.Max(6, settings.ObeliskCount * 2);
        for (int i = 0; i < count; i++)
        {
            float angle = i / (float)count * Mathf.PI * 2f + Mathf.PI / count;
            Vector3 direction = Direction(angle);
            Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up);
            float height = i % 3 == 0 ? 2.45f : 2.0f;
            Vector3 position = direction * (settings.WallRadius + 0.45f) + Vector3.up * (height * 0.5f);
            CreatePrimitiveObject(root, "Outer Buttress " + i.ToString("00"), PrimitiveType.Cube, position, rotation, new Vector3(0.55f, height, 0.84f), materials.Buttress, false, result);
            CreatePrimitiveObject(root, "Buttress Bronze Cap " + i.ToString("00"), PrimitiveType.Cube, position + Vector3.up * (height * 0.52f), rotation, new Vector3(0.67f, 0.10f, 0.94f), materials.RadialTrim, true, result);
        }
    }

    private static void BuildObelisks(Transform root, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings settings, BuildResult result)
    {
        int count = Mathf.Max(1, settings.ObeliskCount);
        float shaftHeight = Mathf.Max(1f, settings.ObeliskHeight);

        for (int i = 0; i < count; i++)
        {
            float angle = i / (float)count * Mathf.PI * 2f;
            Vector3 direction = Direction(angle);
            Quaternion rotation = Quaternion.LookRotation(-direction, Vector3.up);
            Vector3 basePosition = direction * settings.ObeliskRadius;

            CreatePrimitiveObject(root, "Obelisk Base " + i.ToString("00"), PrimitiveType.Cylinder, basePosition + Vector3.up * 0.18f, rotation, new Vector3(0.90f, 0.18f, 0.90f), materials.RadialTrim, false, result);
            CreatePrimitiveObject(root, "Glyph Obelisk Shaft " + i.ToString("00"), PrimitiveType.Cube, basePosition + Vector3.up * (0.38f + shaftHeight * 0.5f), rotation, new Vector3(0.54f, shaftHeight, 0.54f), materials.Obelisk, false, result);

            Mesh capMesh = CreatePyramidMesh(0.72f, 0.58f);
            CreateMeshObject(root, "Obelisk Cap " + i.ToString("00"), capMesh, basePosition + Vector3.up * (0.38f + shaftHeight), rotation, Vector3.one, materials.Obelisk, false, result);

            for (int rune = 0; rune < 3; rune++)
            {
                float y = 1.05f + rune * 0.72f;
                Vector3 runePosition = basePosition - direction * 0.285f + Vector3.up * y;
                CreatePrimitiveObject(root, "Obelisk Cyan Glyph " + i.ToString("00") + " " + rune.ToString("00"), PrimitiveType.Cube, runePosition, rotation, new Vector3(0.09f, 0.38f, 0.032f), materials.RitualGlow, true, result);
            }

            CreatePrimitiveObject(root, "Obelisk Crown Ember " + i.ToString("00"), PrimitiveType.Sphere, basePosition + Vector3.up * (shaftHeight + 1.18f), Quaternion.identity, Vector3.one * 0.22f, materials.RitualGlow, true, result);
        }
    }

    private static GameObject BuildSkyDome(Transform root, MagicRangeMaterials.MaterialSet materials, MagicRangeTheme.ArenaSettings settings, BuildResult result)
    {
        Mesh skyMesh = CreateSkyDomeMesh(settings.SkyDomeRadius, 48, 16);
        GameObject sky = CreateMeshObject(root, "Starless Ritual Sky Dome", skyMesh, new Vector3(0f, -0.25f, 0f), Quaternion.identity, Vector3.one, materials.SkyDome, false, result);
        Renderer renderer = sky.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return sky;
    }

    private static Transform FindOrCreateOwnedRoot(Transform parent, string rootName)
    {
        string safeName = string.IsNullOrEmpty(rootName) ? MagicRangeTheme.DefaultEnvironmentRootName : rootName;
        Transform existing = parent != null ? FindDirectChild(parent, safeName) : FindTopLevel(safeName);
        if (existing != null)
        {
            return existing;
        }

        GameObject root = new GameObject(safeName);
        if (parent != null)
        {
            root.transform.SetParent(parent, false);
        }
        return root.transform;
    }

    private static Transform FindTopLevel(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        return existing != null ? existing.transform : null;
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

    private static void ClearChildren(Transform parent)
    {
        if (parent == null)
        {
            return;
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            DestroyGeneratedMeshes(child);
            if (Application.isPlaying)
            {
                child.gameObject.SetActive(false);
            }
            DestroyObject(child.gameObject);
        }
    }

    private static void DestroyGeneratedMeshes(Transform root)
    {
        if (root == null)
        {
            return;
        }

        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh != null && mesh.name.StartsWith(GeneratedMeshPrefix))
            {
                filters[i].sharedMesh = null;
                DestroyObject(mesh);
            }
        }
    }

    private static Light CreateLight(Transform parent, string name, LightType type)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent, false);
        Light light = lightObject.AddComponent<Light>();
        light.type = type;
        return light;
    }

    private static GameObject CreatePrimitiveObject(Transform parent, string name, PrimitiveType primitiveType, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material, bool removeCollider, BuildResult result)
    {
        GameObject created = GameObject.CreatePrimitive(primitiveType);
        created.name = name;
        created.transform.SetParent(parent, false);
        created.transform.localPosition = localPosition;
        created.transform.localRotation = localRotation;
        created.transform.localScale = localScale;

        Renderer renderer = created.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
        }

        if (removeCollider)
        {
            Collider collider = created.GetComponent<Collider>();
            if (collider != null)
            {
                DestroyObject(collider);
            }
        }

        if (result != null)
        {
            result.CreatedObjects.Add(created);
        }

        return created;
    }

    private static GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material, bool addCollider, BuildResult result)
    {
        GameObject created = new GameObject(name);
        created.transform.SetParent(parent, false);
        created.transform.localPosition = localPosition;
        created.transform.localRotation = localRotation;
        created.transform.localScale = localScale;

        MeshFilter filter = created.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = created.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        if (addCollider)
        {
            MeshCollider collider = created.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
        }

        if (result != null)
        {
            result.CreatedObjects.Add(created);
        }

        return created;
    }

    private static Mesh CreateDiscMesh(float radius, int segments)
    {
        int safeSegments = Mathf.Max(12, segments);
        Vector3[] vertices = new Vector3[safeSegments + 1];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[safeSegments * 3];

        vertices[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < safeSegments; i++)
        {
            float angle = i / (float)safeSegments * Mathf.PI * 2f;
            Vector3 direction = Direction(angle);
            vertices[i + 1] = direction * radius;
            uvs[i + 1] = new Vector2(direction.x * 0.5f + 0.5f, direction.z * 0.5f + 0.5f);
        }

        int triangleIndex = 0;
        for (int i = 0; i < safeSegments; i++)
        {
            int current = i + 1;
            int next = i == safeSegments - 1 ? 1 : current + 1;
            triangles[triangleIndex++] = 0;
            triangles[triangleIndex++] = next;
            triangles[triangleIndex++] = current;
        }

        Mesh mesh = new Mesh();
        mesh.name = GeneratedMeshPrefix + " Disc";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Mesh CreateAnnulusMesh(float innerRadius, float outerRadius, int segments)
    {
        int safeSegments = Mathf.Max(12, segments);
        float safeInner = Mathf.Max(0.01f, Mathf.Min(innerRadius, outerRadius - 0.01f));
        float safeOuter = Mathf.Max(safeInner + 0.01f, outerRadius);
        Vector3[] vertices = new Vector3[safeSegments * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[safeSegments * 6];

        for (int i = 0; i < safeSegments; i++)
        {
            float angle = i / (float)safeSegments * Mathf.PI * 2f;
            Vector3 direction = Direction(angle);
            int inner = i * 2;
            int outer = inner + 1;
            vertices[inner] = direction * safeInner;
            vertices[outer] = direction * safeOuter;
            uvs[inner] = new Vector2(0f, i / (float)safeSegments);
            uvs[outer] = new Vector2(1f, i / (float)safeSegments);
        }

        int triangleIndex = 0;
        for (int i = 0; i < safeSegments; i++)
        {
            int currentInner = i * 2;
            int currentOuter = currentInner + 1;
            int nextInner = i == safeSegments - 1 ? 0 : currentInner + 2;
            int nextOuter = i == safeSegments - 1 ? 1 : currentOuter + 2;

            triangles[triangleIndex++] = currentInner;
            triangles[triangleIndex++] = nextOuter;
            triangles[triangleIndex++] = currentOuter;
            triangles[triangleIndex++] = currentInner;
            triangles[triangleIndex++] = nextInner;
            triangles[triangleIndex++] = nextOuter;
        }

        Mesh mesh = new Mesh();
        mesh.name = GeneratedMeshPrefix + " Annulus";
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Mesh CreatePyramidMesh(float width, float height)
    {
        float half = width * 0.5f;
        Vector3[] vertices =
        {
            new Vector3(-half, 0f, -half),
            new Vector3(half, 0f, -half),
            new Vector3(half, 0f, half),
            new Vector3(-half, 0f, half),
            new Vector3(0f, height, 0f)
        };

        int[] triangles =
        {
            0, 4, 1,
            1, 4, 2,
            2, 4, 3,
            3, 4, 0,
            0, 1, 2,
            0, 2, 3
        };

        Mesh mesh = new Mesh();
        mesh.name = GeneratedMeshPrefix + " Pyramid";
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Mesh CreateSkyDomeMesh(float radius, int segments, int rings)
    {
        int safeSegments = Mathf.Max(12, segments);
        int safeRings = Mathf.Max(4, rings);
        Vector3[] vertices = new Vector3[(safeSegments + 1) * (safeRings + 1)];
        Vector3[] normals = new Vector3[vertices.Length];
        Vector2[] uvs = new Vector2[vertices.Length];
        int[] triangles = new int[safeSegments * safeRings * 6];

        int index = 0;
        for (int ring = 0; ring <= safeRings; ring++)
        {
            float vertical = ring / (float)safeRings;
            float theta = vertical * Mathf.PI * 0.5f;
            float y = Mathf.Cos(theta) * radius;
            float ringRadius = Mathf.Sin(theta) * radius;

            for (int segment = 0; segment <= safeSegments; segment++)
            {
                float horizontal = segment / (float)safeSegments;
                float angle = horizontal * Mathf.PI * 2f;
                Vector3 direction = Direction(angle);
                Vector3 vertex = new Vector3(direction.x * ringRadius, y, direction.z * ringRadius);
                vertices[index] = vertex;
                normals[index] = vertex.sqrMagnitude > 0.0001f ? -vertex.normalized : Vector3.down;
                uvs[index] = new Vector2(horizontal, 1f - vertical);
                index++;
            }
        }

        int triangleIndex = 0;
        int row = safeSegments + 1;
        for (int ring = 0; ring < safeRings; ring++)
        {
            for (int segment = 0; segment < safeSegments; segment++)
            {
                int current = ring * row + segment;
                int next = current + 1;
                int below = current + row;
                int belowNext = below + 1;

                triangles[triangleIndex++] = current;
                triangles[triangleIndex++] = below;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = below;
                triangles[triangleIndex++] = belowNext;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = GeneratedMeshPrefix + " Sky Dome";
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Direction(float radians)
    {
        return new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
    }

    private static void DestroyObject(Object target)
    {
        if (target == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(target);
        }
        else
        {
            Object.DestroyImmediate(target);
        }
    }
}
