using System.Collections.Generic;
using UnityEngine;

public static class MagicRangePropFactory
{
    public enum EnemyVariant
    {
        RuneShard = 0,
        WatcherOrb = 1,
        StoneTotem = 2,
        FastWisp = 3
    }

    public sealed class BowRig
    {
        public GameObject Root;
        public Transform Grip;
        public Transform TopAnchor;
        public Transform BottomAnchor;
        public Transform NockPoint;
        public LineRenderer FrameLine;
        public LineRenderer InnerFrameLine;
        public LineRenderer StringLine;
        public Transform ArrowPreviewRoot;
        public ChargeWidgets ChargeWidgets;
    }

    public sealed class ArrowRig
    {
        public GameObject Root;
        public Transform Shaft;
        public Transform Head;
        public Transform FletchingRoot;
        public LineRenderer TrailLine;
    }

    public sealed class EnemyDecorRig
    {
        public GameObject Root;
        public Transform WeakPointRoot;
        public LineRenderer WeakPointRing;
        public LineRenderer SilhouetteLine;
        public readonly List<Transform> Accents = new List<Transform>();
    }

    public sealed class EffectRig
    {
        public GameObject Root;
        public LineRenderer Ring;
        public readonly List<Transform> Shards = new List<Transform>();
    }

    public sealed class ChargeWidgets
    {
        public GameObject Root;
        public LineRenderer Frame;
        public LineRenderer Fill;
        public readonly List<Renderer> Segments = new List<Renderer>();
    }

    public static Material CreateRuntimeMaterial(string materialName, Color color, float emissionMultiplier = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material material = new Material(shader);
        material.name = string.IsNullOrEmpty(materialName) ? "Magic Range Runtime Material" : materialName;
        SetMaterialColor(material, color, emissionMultiplier);
        return material;
    }

    public static BowRig BuildLayeredBow(
        Transform parent,
        Material frameMaterial,
        Material gripMaterial,
        Material stringMaterial,
        Material glowMaterial)
    {
        Transform root = FindOrCreateChild(parent, "Ritual Layered Bow", Vector3.zero, Quaternion.identity);
        BowRig rig = new BowRig();
        rig.Root = root.gameObject;

        GameObject grip = FindOrCreatePrimitiveChild(root, "Carved Grip", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity, new Vector3(0.04f, 0.2f, 0.04f), gripMaterial);
        rig.Grip = grip.transform;

        GameObject upperGem = FindOrCreatePrimitiveChild(root, "Upper Grip Gem", PrimitiveType.Sphere, new Vector3(0f, 0.22f, 0f), Quaternion.identity, Vector3.one * 0.055f, glowMaterial);
        GameObject lowerGem = FindOrCreatePrimitiveChild(root, "Lower Grip Gem", PrimitiveType.Sphere, new Vector3(0f, -0.22f, 0f), Quaternion.identity, Vector3.one * 0.055f, glowMaterial);
        RemoveColliderIfPresent(upperGem);
        RemoveColliderIfPresent(lowerGem);

        Transform topAnchor = FindOrCreateChild(root, "String Top Anchor", new Vector3(0f, 0.52f, 0f), Quaternion.identity);
        Transform bottomAnchor = FindOrCreateChild(root, "String Bottom Anchor", new Vector3(0f, -0.52f, 0f), Quaternion.identity);
        Transform nockPoint = FindOrCreateChild(root, "Arrow Nock Point", Vector3.zero, Quaternion.identity);
        rig.TopAnchor = topAnchor;
        rig.BottomAnchor = bottomAnchor;
        rig.NockPoint = nockPoint;

        rig.FrameLine = ConfigureBowLine(
            FindOrCreateChild(root, "Outer Ritual Bow Frame", Vector3.zero, Quaternion.Euler(0f, 90f, 0f)).gameObject,
            frameMaterial,
            0.028f,
            new[]
            {
                new Vector3(0f, 0.55f, 0.035f),
                new Vector3(-0.08f, 0.43f, 0.05f),
                new Vector3(-0.14f, 0.24f, 0.04f),
                new Vector3(-0.16f, 0f, 0f),
                new Vector3(-0.14f, -0.24f, 0.04f),
                new Vector3(-0.08f, -0.43f, 0.05f),
                new Vector3(0f, -0.55f, 0.035f)
            });

        rig.InnerFrameLine = ConfigureBowLine(
            FindOrCreateChild(root, "Inner Ritual Bow Frame", Vector3.zero, Quaternion.Euler(0f, 90f, 0f)).gameObject,
            glowMaterial != null ? glowMaterial : frameMaterial,
            0.012f,
            new[]
            {
                new Vector3(0.015f, 0.47f, 0.02f),
                new Vector3(-0.045f, 0.31f, 0.025f),
                new Vector3(-0.075f, 0.12f, 0.01f),
                new Vector3(-0.08f, 0f, 0f),
                new Vector3(-0.075f, -0.12f, 0.01f),
                new Vector3(-0.045f, -0.31f, 0.025f),
                new Vector3(0.015f, -0.47f, 0.02f)
            });

        GameObject stringObject = FindOrCreateChild(root, "Physical Bow String", Vector3.zero, Quaternion.identity).gameObject;
        rig.StringLine = ConfigureLine(stringObject, stringMaterial, 0.016f, false, Color.white, new Color(0.35f, 0.95f, 1f));
        rig.StringLine.positionCount = 3;
        rig.StringLine.SetPosition(0, topAnchor.localPosition);
        rig.StringLine.SetPosition(1, nockPoint.localPosition);
        rig.StringLine.SetPosition(2, bottomAnchor.localPosition);

        rig.ArrowPreviewRoot = FindOrCreateChild(root, "Nocked Arrow Preview", Vector3.zero, Quaternion.identity);
        rig.ChargeWidgets = BuildBowChargeWidgets(root, glowMaterial, frameMaterial, stringMaterial);
        return rig;
    }

    public static void SetBowStringDraw(BowRig rig, float normalizedDraw, float maxDrawDistance)
    {
        if (rig == null)
        {
            return;
        }

        float draw = Mathf.Clamp01(normalizedDraw) * Mathf.Max(0f, maxDrawDistance);
        Vector3 nockLocal = new Vector3(0f, 0f, -draw);
        if (rig.NockPoint != null)
        {
            rig.NockPoint.localPosition = nockLocal;
        }
        if (rig.ArrowPreviewRoot != null)
        {
            rig.ArrowPreviewRoot.localPosition = nockLocal;
        }
        if (rig.StringLine != null && rig.TopAnchor != null && rig.BottomAnchor != null)
        {
            rig.StringLine.positionCount = 3;
            rig.StringLine.SetPosition(0, rig.TopAnchor.localPosition);
            rig.StringLine.SetPosition(1, nockLocal);
            rig.StringLine.SetPosition(2, rig.BottomAnchor.localPosition);
        }

        SetChargeWidgets(rig.ChargeWidgets, normalizedDraw, normalizedDraw > 0.01f);
    }

    public static ArrowRig BuildCraftedArrow(
        Transform parent,
        Material shaftMaterial,
        Material headMaterial,
        Material fletchingMaterial,
        Material trailMaterial,
        bool includeTrailLine)
    {
        Transform root = FindOrCreateChild(parent, "Crafted Ritual Arrow", Vector3.zero, Quaternion.identity);
        ArrowRig rig = new ArrowRig();
        rig.Root = root.gameObject;

        GameObject shaft = FindOrCreatePrimitiveChild(root, "Arrow Darkwood Shaft", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.36f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.42f, 0.018f), shaftMaterial);
        GameObject spine = FindOrCreatePrimitiveChild(root, "Arrow Glow Spine", PrimitiveType.Cylinder, new Vector3(0f, 0.019f, 0.36f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.007f, 0.38f, 0.007f), trailMaterial != null ? trailMaterial : headMaterial);
        GameObject head = FindOrCreatePrimitiveChild(root, "Arrow Barbed Head", PrimitiveType.Capsule, new Vector3(0f, 0f, 0.84f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.065f, 0.13f, 0.065f), headMaterial);
        rig.Shaft = shaft.transform;
        rig.Head = head.transform;
        RemoveColliderIfPresent(spine);

        Transform fletchingRoot = FindOrCreateChild(root, "Arrow Fletching Root", new Vector3(0f, 0f, -0.08f), Quaternion.identity);
        rig.FletchingRoot = fletchingRoot;
        for (int i = 0; i < 4; i++)
        {
            GameObject feather = FindOrCreatePrimitiveChild(
                fletchingRoot,
                "Rune Fletching " + i,
                PrimitiveType.Cube,
                Vector3.zero,
                Quaternion.Euler(0f, 0f, i * 90f),
                new Vector3(0.012f, 0.07f, 0.18f),
                fletchingMaterial);
            RemoveColliderIfPresent(feather);
        }

        if (includeTrailLine)
        {
            GameObject trail = FindOrCreateChild(root, "Arrow Trail Line", Vector3.zero, Quaternion.identity).gameObject;
            rig.TrailLine = ConfigureLine(trail, trailMaterial, 0.035f, true, new Color(0.35f, 0.95f, 1f, 0.75f), new Color(0.35f, 0.95f, 1f, 0f));
            rig.TrailLine.positionCount = 2;
            rig.TrailLine.SetPosition(0, root.position);
            rig.TrailLine.SetPosition(1, root.position - root.forward * 0.65f);
        }

        return rig;
    }

    public static void SetArrowTrail(ArrowRig rig, Vector3 headPosition, Vector3 tailPosition)
    {
        if (rig == null || rig.TrailLine == null)
        {
            return;
        }

        rig.TrailLine.useWorldSpace = true;
        rig.TrailLine.positionCount = 2;
        rig.TrailLine.SetPosition(0, headPosition);
        rig.TrailLine.SetPosition(1, tailPosition);
    }

    public static EnemyDecorRig DecorateEnemyVariant(
        Transform enemyRoot,
        int variant,
        Material accentMaterial,
        Material weakPointMaterial)
    {
        if (enemyRoot == null)
        {
            return null;
        }

        EnemyVariant enemyVariant = (EnemyVariant)Mathf.Abs(variant % 4);
        Transform root = FindOrCreateChild(enemyRoot, "Ritual Enemy Decoration", Vector3.zero, Quaternion.identity);
        EnemyDecorRig rig = new EnemyDecorRig();
        rig.Root = root.gameObject;

        Color accentColor = GetMaterialColor(accentMaterial, new Color(0.9f, 0.75f, 0.35f));
        Color weakColor = GetMaterialColor(weakPointMaterial, Color.white);
        rig.SilhouetteLine = BuildVariantSilhouette(root, enemyVariant, accentMaterial, accentColor);
        rig.WeakPointRoot = FindOrCreateChild(root, "Weak Point Root", GetWeakPointLocalPosition(enemyVariant), Quaternion.identity);
        rig.WeakPointRing = ConfigureCircleLine(
            FindOrCreateChild(rig.WeakPointRoot, "Weak Point Ring", Vector3.zero, Quaternion.identity).gameObject,
            weakPointMaterial != null ? weakPointMaterial : accentMaterial,
            0.18f,
            32,
            0.012f,
            weakColor);

        AddVariantAccents(root, enemyVariant, accentMaterial, rig.Accents);
        return rig;
    }

    public static EffectRig SpawnImpactEffect(
        Transform parent,
        Vector3 position,
        Color color,
        Material material,
        float radius)
    {
        Transform root = CreateEffectRoot(parent, "Ritual Impact Effect", position);
        EffectRig rig = new EffectRig();
        rig.Root = root.gameObject;
        rig.Ring = ConfigureCircleLine(
            FindOrCreateChild(root, "Impact Ring", Vector3.zero, Quaternion.Euler(90f, 0f, 0f)).gameObject,
            material,
            Mathf.Max(0.08f, radius),
            36,
            0.018f,
            color);

        int shardCount = 8;
        for (int i = 0; i < shardCount; i++)
        {
            float angle = i / (float)shardCount * Mathf.PI * 2f;
            Vector3 localPosition = new Vector3(Mathf.Cos(angle), 0.02f, Mathf.Sin(angle)) * Mathf.Max(0.08f, radius * 0.55f);
            GameObject shard = FindOrCreatePrimitiveChild(root, "Impact Shard " + i, PrimitiveType.Cube, localPosition, Random.rotation, new Vector3(0.035f, 0.018f, 0.14f), material);
            SetRendererColor(shard, color, 1.2f);
            RemoveColliderIfPresent(shard);
            rig.Shards.Add(shard.transform);
        }

        return rig;
    }

    public static EffectRig SpawnKillShardRing(
        Transform parent,
        Vector3 position,
        Color color,
        Material material,
        int shardCount,
        float radius)
    {
        Transform root = CreateEffectRoot(parent, "Ritual Kill Shard Ring", position);
        EffectRig rig = new EffectRig();
        rig.Root = root.gameObject;
        rig.Ring = ConfigureCircleLine(
            FindOrCreateChild(root, "Kill Ring", Vector3.zero, Quaternion.Euler(90f, 0f, 0f)).gameObject,
            material,
            Mathf.Max(0.2f, radius),
            48,
            0.024f,
            color);

        int count = Mathf.Clamp(shardCount, 6, 64);
        for (int i = 0; i < count; i++)
        {
            float angle = i / (float)count * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), Random.Range(-0.15f, 0.25f), Mathf.Sin(angle)).normalized;
            Vector3 localPosition = direction * Random.Range(radius * 0.25f, radius);
            GameObject shard = FindOrCreatePrimitiveChild(root, "Kill Shard " + i, PrimitiveType.Cube, localPosition, Quaternion.LookRotation(direction, Vector3.up), new Vector3(0.04f, 0.04f, Random.Range(0.16f, 0.36f)), material);
            SetRendererColor(shard, Color.Lerp(color, Color.white, Random.Range(0.05f, 0.35f)), 1.6f);
            RemoveColliderIfPresent(shard);
            rig.Shards.Add(shard.transform);
        }

        return rig;
    }

    public static ChargeWidgets BuildBowChargeWidgets(
        Transform parent,
        Material fillMaterial,
        Material frameMaterial,
        Material inactiveMaterial)
    {
        Transform root = FindOrCreateChild(parent, "Bow Charge Widgets", new Vector3(0.035f, -0.36f, -0.015f), Quaternion.identity);
        ChargeWidgets widgets = new ChargeWidgets();
        widgets.Root = root.gameObject;
        widgets.Frame = ConfigureCircleLine(
            FindOrCreateChild(root, "Charge Ready Ring", Vector3.zero, Quaternion.identity).gameObject,
            frameMaterial,
            0.09f,
            32,
            0.007f,
            new Color(0.9f, 0.62f, 0.28f));

        GameObject fillObject = FindOrCreateChild(root, "Charge Fill Line", Vector3.zero, Quaternion.identity).gameObject;
        widgets.Fill = ConfigureLine(fillObject, fillMaterial, 0.014f, false, new Color(0.35f, 0.95f, 1f), new Color(1f, 0.95f, 0.45f));
        widgets.Fill.positionCount = 2;
        widgets.Fill.SetPosition(0, new Vector3(-0.08f, 0f, 0f));
        widgets.Fill.SetPosition(1, new Vector3(-0.08f, 0f, 0f));

        for (int i = 0; i < 5; i++)
        {
            GameObject segment = FindOrCreatePrimitiveChild(
                root,
                "Charge Segment " + i,
                PrimitiveType.Cube,
                new Vector3(-0.08f + i * 0.04f, -0.055f, 0f),
                Quaternion.identity,
                new Vector3(0.026f, 0.008f, 0.008f),
                inactiveMaterial != null ? inactiveMaterial : frameMaterial);
            RemoveColliderIfPresent(segment);
            Renderer renderer = segment.GetComponent<Renderer>();
            if (renderer != null)
            {
                widgets.Segments.Add(renderer);
            }
        }

        SetChargeWidgets(widgets, 0f, false);
        return widgets;
    }

    public static void SetChargeWidgets(ChargeWidgets widgets, float normalizedCharge, bool visible)
    {
        if (widgets == null)
        {
            return;
        }

        float amount = Mathf.Clamp01(normalizedCharge);
        if (widgets.Root != null)
        {
            widgets.Root.SetActive(visible);
        }

        if (widgets.Fill != null)
        {
            widgets.Fill.positionCount = 2;
            widgets.Fill.SetPosition(0, new Vector3(-0.08f, 0f, 0f));
            widgets.Fill.SetPosition(1, new Vector3(Mathf.Lerp(-0.08f, 0.08f, amount), 0f, 0f));
        }

        for (int i = 0; i < widgets.Segments.Count; i++)
        {
            Renderer renderer = widgets.Segments[i];
            if (renderer == null)
            {
                continue;
            }

            bool filled = amount >= (i + 1) / (float)widgets.Segments.Count;
            Color color = filled ? Color.Lerp(new Color(0.35f, 0.95f, 1f), new Color(1f, 0.72f, 0.25f), amount) : new Color(0.16f, 0.18f, 0.2f);
            SetMaterialColor(renderer.material, color, filled ? 1.4f : 0f);
        }
    }

    private static Transform CreateEffectRoot(Transform parent, string name, Vector3 position)
    {
        GameObject root = new GameObject(name);
        if (parent != null)
        {
            root.transform.SetParent(parent, true);
        }
        root.transform.position = position;
        return root.transform;
    }

    private static LineRenderer ConfigureBowLine(GameObject target, Material material, float width, Vector3[] points)
    {
        LineRenderer line = ConfigureLine(target, material, width, false, new Color(0.9f, 0.62f, 0.28f), new Color(0.9f, 0.62f, 0.28f));
        line.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
        {
            line.SetPosition(i, points[i]);
        }
        return line;
    }

    private static LineRenderer ConfigureCircleLine(GameObject target, Material material, float radius, int segments, float width, Color color)
    {
        LineRenderer line = ConfigureLine(target, material, width, false, color, color);
        int count = Mathf.Max(8, segments);
        line.loop = true;
        line.positionCount = count;
        for (int i = 0; i < count; i++)
        {
            float angle = i / (float)count * Mathf.PI * 2f;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
        }
        return line;
    }

    private static LineRenderer ConfigureLine(GameObject target, Material material, float width, bool useWorldSpace, Color startColor, Color endColor)
    {
        LineRenderer line = GetOrAddComponent<LineRenderer>(target);
        line.useWorldSpace = useWorldSpace;
        line.loop = false;
        line.widthMultiplier = width;
        line.numCapVertices = 4;
        line.numCornerVertices = 4;
        line.startColor = startColor;
        line.endColor = endColor;
        if (material != null)
        {
            line.material = material;
        }
        return line;
    }

    private static LineRenderer BuildVariantSilhouette(Transform root, EnemyVariant variant, Material material, Color color)
    {
        Transform silhouetteRoot = FindOrCreateChild(root, "Enemy Silhouette Line", Vector3.zero, Quaternion.identity);
        LineRenderer line = ConfigureLine(silhouetteRoot.gameObject, material, 0.014f, false, color, color);
        line.loop = true;

        if (variant == EnemyVariant.StoneTotem)
        {
            SetLinePoints(line, new[]
            {
                new Vector3(-0.32f, -0.62f, -0.02f),
                new Vector3(0.32f, -0.62f, -0.02f),
                new Vector3(0.24f, 0.48f, -0.02f),
                new Vector3(0f, 0.68f, -0.02f),
                new Vector3(-0.24f, 0.48f, -0.02f)
            });
        }
        else if (variant == EnemyVariant.RuneShard)
        {
            SetLinePoints(line, new[]
            {
                new Vector3(0f, 0.55f, -0.02f),
                new Vector3(0.42f, 0f, -0.02f),
                new Vector3(0f, -0.55f, -0.02f),
                new Vector3(-0.42f, 0f, -0.02f)
            });
        }
        else
        {
            ConfigureCircleLine(silhouetteRoot.gameObject, material, variant == EnemyVariant.FastWisp ? 0.34f : 0.44f, 40, 0.014f, color);
            line = silhouetteRoot.GetComponent<LineRenderer>();
        }

        return line;
    }

    private static void AddVariantAccents(Transform root, EnemyVariant variant, Material accentMaterial, List<Transform> accents)
    {
        if (variant == EnemyVariant.RuneShard)
        {
            AddAccent(root, "Rune Slash A", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 0f, 45f), new Vector3(0.05f, 0.72f, 0.025f), accentMaterial, accents);
            AddAccent(root, "Rune Slash B", PrimitiveType.Cube, Vector3.zero, Quaternion.Euler(0f, 0f, -45f), new Vector3(0.05f, 0.72f, 0.025f), accentMaterial, accents);
        }
        else if (variant == EnemyVariant.WatcherOrb)
        {
            AddAccent(root, "Watcher Upper Lid", PrimitiveType.Cube, new Vector3(0f, 0.13f, -0.44f), Quaternion.identity, new Vector3(0.38f, 0.035f, 0.03f), accentMaterial, accents);
            AddAccent(root, "Watcher Lower Lid", PrimitiveType.Cube, new Vector3(0f, -0.13f, -0.44f), Quaternion.identity, new Vector3(0.38f, 0.035f, 0.03f), accentMaterial, accents);
        }
        else if (variant == EnemyVariant.StoneTotem)
        {
            AddAccent(root, "Totem Crown", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.62f, 0.06f, 0.62f), accentMaterial, accents);
            AddAccent(root, "Totem Base", PrimitiveType.Cylinder, new Vector3(0f, -0.62f, 0f), Quaternion.identity, new Vector3(0.72f, 0.06f, 0.72f), accentMaterial, accents);
            AddAccent(root, "Totem Spine", PrimitiveType.Cube, new Vector3(0f, 0f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.9f, 0.03f), accentMaterial, accents);
        }
        else
        {
            AddAccent(root, "Wisp Tail A", PrimitiveType.Capsule, new Vector3(-0.08f, -0.34f, 0f), Quaternion.Euler(0f, 0f, 22f), new Vector3(0.08f, 0.3f, 0.08f), accentMaterial, accents);
            AddAccent(root, "Wisp Tail B", PrimitiveType.Capsule, new Vector3(0.08f, -0.34f, 0f), Quaternion.Euler(0f, 0f, -22f), new Vector3(0.08f, 0.3f, 0.08f), accentMaterial, accents);
        }
    }

    private static void AddAccent(Transform root, string name, PrimitiveType primitive, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material, List<Transform> accents)
    {
        GameObject accent = FindOrCreatePrimitiveChild(root, name, primitive, localPosition, localRotation, localScale, material);
        RemoveColliderIfPresent(accent);
        accents.Add(accent.transform);
    }

    private static Vector3 GetWeakPointLocalPosition(EnemyVariant variant)
    {
        if (variant == EnemyVariant.StoneTotem)
        {
            return new Vector3(0f, 0.16f, -0.52f);
        }
        if (variant == EnemyVariant.FastWisp)
        {
            return new Vector3(0f, 0.02f, -0.36f);
        }
        return new Vector3(0f, 0f, -0.48f);
    }

    private static void SetLinePoints(LineRenderer line, Vector3[] points)
    {
        line.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
        {
            line.SetPosition(i, points[i]);
        }
    }

    private static Transform FindOrCreateChild(Transform parent, string childName, Vector3 localPosition, Quaternion localRotation)
    {
        Transform existing = FindDirectChild(parent, childName);
        if (existing != null)
        {
            existing.localPosition = localPosition;
            existing.localRotation = localRotation;
            return existing;
        }

        GameObject child = new GameObject(childName);
        if (parent != null)
        {
            child.transform.SetParent(parent, false);
        }
        child.transform.localPosition = localPosition;
        child.transform.localRotation = localRotation;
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

    private static GameObject FindOrCreatePrimitiveChild(Transform parent, string childName, PrimitiveType primitiveType, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material)
    {
        Transform existing = FindDirectChild(parent, childName);
        GameObject child;
        if (existing != null)
        {
            child = existing.gameObject;
        }
        else
        {
            child = GameObject.CreatePrimitive(primitiveType);
            child.name = childName;
            if (parent != null)
            {
                child.transform.SetParent(parent, false);
            }
        }

        child.transform.localPosition = localPosition;
        child.transform.localRotation = localRotation;
        child.transform.localScale = localScale;
        ApplyMaterial(child, material);
        RemoveColliderIfPresent(child);
        return child;
    }

    private static void ApplyMaterial(GameObject target, Material material)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.material = material;
        }
    }

    private static void SetRendererColor(GameObject target, Color color, float emissionMultiplier)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null)
        {
            SetMaterialColor(renderer.material, color, emissionMultiplier);
        }
    }

    private static void SetMaterialColor(Material material, Color color, float emissionMultiplier)
    {
        if (material == null)
        {
            return;
        }

        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
        if (emissionMultiplier > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emissionMultiplier);
        }
    }

    private static Color GetMaterialColor(Material material, Color fallback)
    {
        if (material == null)
        {
            return fallback;
        }
        if (material.HasProperty("_BaseColor"))
        {
            return material.GetColor("_BaseColor");
        }
        return material.color;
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
        if (collider == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(collider);
        }
        else
        {
            Object.DestroyImmediate(collider);
        }
    }
}
