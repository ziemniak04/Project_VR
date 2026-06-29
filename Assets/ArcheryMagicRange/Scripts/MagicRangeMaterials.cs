#if UNITY_EDITOR
using UnityEditor;
#endif
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class MagicRangeMaterials
{
    public sealed class MaterialSet
    {
        private readonly Dictionary<MagicRangeTheme.MaterialRole, Material> materials = new Dictionary<MagicRangeTheme.MaterialRole, Material>();
        private readonly List<Texture2D> generatedTextures = new List<Texture2D>();

        public MagicRangeTheme.Theme Theme { get; private set; }
        public bool OwnsRuntimeInstances { get; private set; }

        public Material FloorStone { get { return Get(MagicRangeTheme.MaterialRole.FloorStone); } }
        public Material FloorRune { get { return Get(MagicRangeTheme.MaterialRole.FloorRune); } }
        public Material RadialTrim { get { return Get(MagicRangeTheme.MaterialRole.RadialTrim); } }
        public Material WallStone { get { return Get(MagicRangeTheme.MaterialRole.WallStone); } }
        public Material WallEdge { get { return Get(MagicRangeTheme.MaterialRole.WallEdge); } }
        public Material Buttress { get { return Get(MagicRangeTheme.MaterialRole.Buttress); } }
        public Material Obelisk { get { return Get(MagicRangeTheme.MaterialRole.Obelisk); } }
        public Material CoreStone { get { return Get(MagicRangeTheme.MaterialRole.CoreStone); } }
        public Material RitualGlow { get { return Get(MagicRangeTheme.MaterialRole.RitualGlow); } }
        public Material SkyDome { get { return Get(MagicRangeTheme.MaterialRole.SkyDome); } }
        public Material MistGlass { get { return Get(MagicRangeTheme.MaterialRole.MistGlass); } }

        internal MaterialSet(MagicRangeTheme.Theme theme, bool ownsRuntimeInstances)
        {
            Theme = theme;
            OwnsRuntimeInstances = ownsRuntimeInstances;
        }

        public Material Get(MagicRangeTheme.MaterialRole role)
        {
            Material material;
            materials.TryGetValue(role, out material);
            return material;
        }

        public Material[] ToArray()
        {
            Material[] result = new Material[materials.Count];
            int index = 0;
            foreach (KeyValuePair<MagicRangeTheme.MaterialRole, Material> entry in materials)
            {
                result[index] = entry.Value;
                index++;
            }

            return result;
        }

        public void DestroyRuntimeInstances()
        {
            if (!OwnsRuntimeInstances)
            {
                return;
            }

            foreach (KeyValuePair<MagicRangeTheme.MaterialRole, Material> entry in materials)
            {
                DestroyObject(entry.Value);
            }

            for (int i = 0; i < generatedTextures.Count; i++)
            {
                DestroyObject(generatedTextures[i]);
            }

            materials.Clear();
            generatedTextures.Clear();
            OwnsRuntimeInstances = false;
        }

        internal void Add(MagicRangeTheme.MaterialRole role, Material material, Texture2D generatedTexture)
        {
            materials[role] = material;
            if (generatedTexture != null)
            {
                generatedTextures.Add(generatedTexture);
            }
        }
    }

    public static MaterialSet CreateRuntimeSet()
    {
        return CreateRuntimeSet(MagicRangeTheme.CreateDarkRitualTheme());
    }

    public static MaterialSet CreateRuntimeSet(MagicRangeTheme.Theme theme)
    {
        MagicRangeTheme.Theme activeTheme = theme != null ? theme.Clone() : MagicRangeTheme.CreateDarkRitualTheme();
        MaterialSet set = new MaterialSet(activeTheme, true);
        MagicRangeTheme.MaterialSpec[] specs = activeTheme.Materials;
        if (specs == null)
        {
            return set;
        }

        for (int i = 0; i < specs.Length; i++)
        {
            MagicRangeTheme.MaterialSpec spec = specs[i];
            if (spec == null)
            {
                continue;
            }

            Texture2D texture = CreateProceduralTexture(spec.Name + " Texture", spec.Pattern, spec.BaseColor, spec.DetailColor, MagicRangeTheme.DefaultTextureSize);
            Material material = CreateMaterial(spec, texture);
            set.Add(spec.Role, material, texture);
        }

        return set;
    }

#if UNITY_EDITOR
    public static MaterialSet CreateOrRefreshAssetSet()
    {
        return CreateOrRefreshAssetSet(MagicRangeTheme.CreateDarkRitualTheme());
    }

    public static MaterialSet CreateOrRefreshAssetSet(MagicRangeTheme.Theme theme)
    {
        MagicRangeTheme.Theme activeTheme = theme != null ? theme.Clone() : MagicRangeTheme.CreateDarkRitualTheme();
        EnsureFolderPath(MagicRangeTheme.GeneratedTextureFolder);
        EnsureFolderPath(MagicRangeTheme.GeneratedMaterialFolder);

        MaterialSet set = new MaterialSet(activeTheme, false);
        MagicRangeTheme.MaterialSpec[] specs = activeTheme.Materials;
        if (specs == null)
        {
            return set;
        }

        for (int i = 0; i < specs.Length; i++)
        {
            MagicRangeTheme.MaterialSpec spec = specs[i];
            if (spec == null)
            {
                continue;
            }

            Texture2D texture = LoadOrCreateTextureAsset(spec);
            PaintProceduralTexture(texture, spec.Pattern, spec.BaseColor, spec.DetailColor);
            EditorUtility.SetDirty(texture);

            Material material = LoadOrCreateMaterialAsset(spec);
            ApplyMaterialSpec(material, spec, texture);
            EditorUtility.SetDirty(material);
            set.Add(spec.Role, material, null);
        }

        AssetDatabase.SaveAssets();
        return set;
    }
#endif

    public static Material CreateMaterial(MagicRangeTheme.MaterialSpec spec, Texture texture)
    {
        if (spec == null)
        {
            return null;
        }

        Shader shader = FindShader(spec.UseUnlitShader);
        Material material = new Material(shader);
        ApplyMaterialSpec(material, spec, texture);
        return material;
    }

    public static Texture2D CreateProceduralTexture(string textureName, MagicRangeTheme.TexturePattern pattern, Color baseColor, Color detailColor, int size)
    {
        int textureSize = Mathf.Clamp(size, 16, 512);
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        texture.name = string.IsNullOrEmpty(textureName) ? "Magic Range Texture" : textureName;
        PaintProceduralTexture(texture, pattern, baseColor, detailColor);
        return texture;
    }

    public static void PaintProceduralTexture(Texture2D texture, MagicRangeTheme.TexturePattern pattern, Color baseColor, Color detailColor)
    {
        if (texture == null)
        {
            return;
        }

        int width = texture.width;
        int height = texture.height;
        int size = Mathf.Max(1, Mathf.Min(width, height));
        Vector2 center = new Vector2(width * 0.5f, height * 0.5f);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = pattern == MagicRangeTheme.TexturePattern.RuneBands || pattern == MagicRangeTheme.TexturePattern.ObeliskGlyphs
            ? FilterMode.Point
            : FilterMode.Bilinear;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = width > 1 ? x / (float)(width - 1) : 0f;
                float v = height > 1 ? y / (float)(height - 1) : 0f;
                Color color = EvaluatePattern(pattern, baseColor, detailColor, x, y, u, v, center, size);
                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply(false, false);
    }

    public static void ApplyMaterialSpec(Material material, MagicRangeTheme.MaterialSpec spec, Texture texture)
    {
        if (material == null || spec == null)
        {
            return;
        }

        Shader shader = FindShader(spec.UseUnlitShader);
        if (shader != null)
        {
            material.shader = shader;
        }

        material.name = spec.Name;
        SetColor(material, "_Color", spec.BaseColor);
        SetColor(material, "_BaseColor", spec.BaseColor);
        material.color = spec.BaseColor;

        if (texture != null)
        {
            material.mainTexture = texture;
            SetTexture(material, "_MainTex", texture);
            SetTexture(material, "_BaseMap", texture);
        }

        SetFloat(material, "_Metallic", spec.Metallic);
        SetFloat(material, "_Smoothness", spec.Smoothness);
        SetFloat(material, "_Glossiness", spec.Smoothness);

        if (spec.EmissionIntensity > 0f)
        {
            Color emission = spec.EmissionColor * spec.EmissionIntensity;
            material.EnableKeyword("_EMISSION");
            SetColor(material, "_EmissionColor", emission);
        }
        else
        {
            material.DisableKeyword("_EMISSION");
            SetColor(material, "_EmissionColor", Color.black);
        }

        if (spec.DoubleSided)
        {
            SetFloat(material, "_Cull", 0f);
            SetFloat(material, "_CullMode", 0f);
        }

        ConfigureTransparency(material, spec.BaseColor.a);
    }

    private static Color EvaluatePattern(MagicRangeTheme.TexturePattern pattern, Color baseColor, Color detailColor, int x, int y, float u, float v, Vector2 center, int size)
    {
        float distance = Vector2.Distance(new Vector2(x, y), center) / Mathf.Max(1f, size * 0.5f);
        float noise = Mathf.PerlinNoise(u * 8.5f + 13.1f, v * 8.5f + 4.7f);
        float fineNoise = Mathf.PerlinNoise(u * 31.0f + 2.2f, v * 31.0f + 9.4f);
        float mask = 0f;

        if (pattern == MagicRangeTheme.TexturePattern.ObsidianVeins)
        {
            float vein = Mathf.Abs(Mathf.Sin((u * 9.5f + v * 4.3f + noise * 1.8f) * Mathf.PI));
            mask = Mathf.SmoothStep(0.72f, 0.98f, vein) * 0.5f + fineNoise * 0.22f;
        }
        else if (pattern == MagicRangeTheme.TexturePattern.RuneBands)
        {
            float ring = Mathf.Abs(distance - 0.58f);
            float radial = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(v - 0.5f, u - 0.5f) / (Mathf.PI * 2f) * 24f, 1f) - 0.5f);
            float stripe = Mathf.Abs(Mathf.Repeat((u + v) * 12f, 1f) - 0.5f);
            mask = ring < 0.035f || radial < 0.055f && distance > 0.38f && distance < 0.78f || stripe < 0.030f && distance > 0.48f && distance < 0.69f ? 1f : 0.12f;
        }
        else if (pattern == MagicRangeTheme.TexturePattern.WeatheredWall)
        {
            float block = Mathf.Abs(Mathf.Repeat(u * 5f, 1f) - 0.5f) < 0.035f || Mathf.Abs(Mathf.Repeat(v * 4f, 1f) - 0.5f) < 0.025f ? 0.58f : 0f;
            float crack = fineNoise > 0.76f ? 0.36f : 0f;
            mask = Mathf.Clamp01(block + crack + noise * 0.32f);
        }
        else if (pattern == MagicRangeTheme.TexturePattern.TarnishedMetal)
        {
            float brushed = Mathf.Abs(Mathf.Sin((u * 42f + noise * 3f) * Mathf.PI)) * 0.22f;
            mask = Mathf.Clamp01(0.22f + brushed + fineNoise * 0.35f);
        }
        else if (pattern == MagicRangeTheme.TexturePattern.ObeliskGlyphs)
        {
            float column = Mathf.Abs(Mathf.Repeat(u * 5f, 1f) - 0.5f);
            float cut = Mathf.Abs(Mathf.Repeat((v + Mathf.Floor(u * 5f) * 0.17f) * 8f, 1f) - 0.5f);
            mask = column < 0.09f && cut < 0.11f ? 1f : noise * 0.2f;
        }
        else if (pattern == MagicRangeTheme.TexturePattern.CrackedStone)
        {
            float crackA = Mathf.Abs(Mathf.Sin((u * 7f - v * 10f + noise) * Mathf.PI));
            float crackB = Mathf.Abs(Mathf.Sin((u * 17f + v * 6f + fineNoise) * Mathf.PI));
            mask = crackA > 0.94f || crackB > 0.965f ? 1f : noise * 0.18f;
        }
        else if (pattern == MagicRangeTheme.TexturePattern.SkyFog)
        {
            float horizon = Mathf.SmoothStep(0f, 1f, 1f - v);
            mask = Mathf.Clamp01(horizon * 0.5f + noise * 0.30f + fineNoise * 0.12f);
        }
        else
        {
            float pulse = Mathf.SmoothStep(0.98f, 0.1f, distance) + noise * 0.28f;
            mask = Mathf.Clamp01(pulse);
        }

        return Color.Lerp(baseColor, detailColor, Mathf.Clamp01(mask));
    }

    private static Shader FindShader(bool unlit)
    {
        Shader shader = null;
        if (unlit)
        {
            shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
        }

        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Lit");
        }
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }
        if (shader == null)
        {
            shader = Shader.Find("Diffuse");
        }

        return shader;
    }

    private static void ConfigureTransparency(Material material, float alpha)
    {
        if (material == null || alpha >= 0.999f)
        {
            return;
        }

        SetFloat(material, "_Surface", 1f);
        SetFloat(material, "_Blend", 0f);
        SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
        SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        SetFloat(material, "_ZWrite", 0f);
        SetFloat(material, "_Mode", 3f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private static void SetColor(Material material, string propertyName, Color value)
    {
        if (material.HasProperty(propertyName))
        {
            material.SetColor(propertyName, value);
        }
    }

    private static void SetFloat(Material material, string propertyName, float value)
    {
        if (material.HasProperty(propertyName))
        {
            material.SetFloat(propertyName, value);
        }
    }

    private static void SetTexture(Material material, string propertyName, Texture value)
    {
        if (material.HasProperty(propertyName))
        {
            material.SetTexture(propertyName, value);
        }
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

#if UNITY_EDITOR
    private static Texture2D LoadOrCreateTextureAsset(MagicRangeTheme.MaterialSpec spec)
    {
        string path = MagicRangeTheme.GeneratedTextureFolder + "/" + MakeSafeAssetName(spec.Name) + "_Texture.asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(MagicRangeTheme.DefaultTextureSize, MagicRangeTheme.DefaultTextureSize, TextureFormat.RGBA32, false);
            AssetDatabase.CreateAsset(texture, path);
        }

        texture.name = spec.Name + " Texture";
        return texture;
    }

    private static Material LoadOrCreateMaterialAsset(MagicRangeTheme.MaterialSpec spec)
    {
        string path = MagicRangeTheme.GeneratedMaterialFolder + "/" + MakeSafeAssetName(spec.Name) + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(FindShader(spec.UseUnlitShader));
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static void EnsureFolderPath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        string[] parts = path.Split('/');
        if (parts.Length == 0)
        {
            return;
        }

        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static string MakeSafeAssetName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "MagicRangeMaterial";
        }

        char[] invalid = System.IO.Path.GetInvalidFileNameChars();
        string result = name;
        for (int i = 0; i < invalid.Length; i++)
        {
            result = result.Replace(invalid[i], '_');
        }

        return result.Replace(' ', '_');
    }
#endif
}
