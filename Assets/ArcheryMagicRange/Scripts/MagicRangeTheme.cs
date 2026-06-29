using UnityEngine;

public static class MagicRangeTheme
{
    public const float DefaultArenaRadius = 13f;
    public const string DefaultEnvironmentRootName = "Dark Ritual Range Environment";
    public const string GeneratedArtFolder = "Assets/ArcheryMagicRange/Art/Generated";
    public const string GeneratedTextureFolder = GeneratedArtFolder + "/Textures";
    public const string GeneratedMaterialFolder = GeneratedArtFolder + "/Materials";
    public const int DefaultTextureSize = 128;

    public enum MaterialRole
    {
        FloorStone,
        FloorRune,
        RadialTrim,
        WallStone,
        WallEdge,
        Buttress,
        Obelisk,
        CoreStone,
        RitualGlow,
        SkyDome,
        MistGlass
    }

    public enum TexturePattern
    {
        ObsidianVeins,
        RuneBands,
        WeatheredWall,
        TarnishedMetal,
        ObeliskGlyphs,
        CrackedStone,
        SkyFog,
        PlainGlow
    }

    public sealed class Theme
    {
        public string Name;
        public ArenaSettings Arena;
        public AtmosphereSettings Atmosphere;
        public MaterialSpec[] Materials;

        public Theme Clone()
        {
            Theme clone = new Theme();
            clone.Name = Name;
            clone.Arena = Arena != null ? Arena.Clone() : null;
            clone.Atmosphere = Atmosphere != null ? Atmosphere.Clone() : null;

            if (Materials != null)
            {
                clone.Materials = new MaterialSpec[Materials.Length];
                for (int i = 0; i < Materials.Length; i++)
                {
                    clone.Materials[i] = Materials[i] != null ? Materials[i].Clone() : null;
                }
            }

            return clone;
        }
    }

    public sealed class ArenaSettings
    {
        public string EnvironmentRootName = DefaultEnvironmentRootName;
        public float ArenaRadius = DefaultArenaRadius;
        public float FloorRadius = DefaultArenaRadius + 0.65f;
        public float InnerRingRadius = 2.2f;
        public float MiddleRingInnerRadius = 5.3f;
        public float MiddleRingOuterRadius = 5.75f;
        public float OuterRingInnerRadius = DefaultArenaRadius - 1.65f;
        public float OuterRingOuterRadius = DefaultArenaRadius - 1.1f;
        public float WallRadius = DefaultArenaRadius + 0.55f;
        public float WallThickness = 0.44f;
        public int RingSegments = 96;
        public int WallSegments = 28;
        public int RadialTrimCount = 32;
        public int ObeliskCount = 8;
        public float ObeliskRadius = DefaultArenaRadius - 1.8f;
        public float ObeliskHeight = 3.35f;
        public float SkyDomeRadius = 58f;

        public ArenaSettings Clone()
        {
            return (ArenaSettings)MemberwiseClone();
        }
    }

    public sealed class AtmosphereSettings
    {
        public string AtmosphereRootName = "Dark Ritual Atmosphere";
        public Color FogColor = new Color(0.015f, 0.014f, 0.025f);
        public FogMode FogMode = FogMode.ExponentialSquared;
        public float FogDensity = 0.027f;
        public Color AmbientColor = new Color(0.045f, 0.035f, 0.065f);
        public Color DirectionalLightColor = new Color(0.55f, 0.64f, 0.95f);
        public Vector3 DirectionalLightEuler = new Vector3(52f, -31f, 4f);
        public float DirectionalLightIntensity = 0.42f;
        public Color RimLightColor = new Color(0.14f, 0.78f, 1f);
        public Vector3 RimLightPosition = new Vector3(-6.5f, 5.2f, -5.4f);
        public float RimLightIntensity = 2.9f;
        public float RimLightRange = 18f;
        public Color BloodFillColor = new Color(1f, 0.12f, 0.09f);
        public Vector3 BloodFillPosition = new Vector3(5.5f, 2.1f, 4.5f);
        public float BloodFillIntensity = 1.2f;
        public float BloodFillRange = 13f;
        public Color CoreGlowColor = new Color(0.2f, 0.95f, 1f);
        public Vector3 CoreGlowPosition = new Vector3(0f, 1.35f, 0f);
        public float CoreGlowIntensity = 2.4f;
        public float CoreGlowRange = 7f;

        public AtmosphereSettings Clone()
        {
            return (AtmosphereSettings)MemberwiseClone();
        }
    }

    public sealed class MaterialSpec
    {
        public MaterialRole Role;
        public string Name;
        public Color BaseColor;
        public Color DetailColor;
        public Color EmissionColor;
        public float EmissionIntensity;
        public float Metallic;
        public float Smoothness;
        public TexturePattern Pattern;
        public bool UseUnlitShader;
        public bool DoubleSided;

        public MaterialSpec Clone()
        {
            return (MaterialSpec)MemberwiseClone();
        }
    }

    public static Theme CreateDarkRitualTheme()
    {
        Theme theme = new Theme();
        theme.Name = "Dark Ritual Range";
        theme.Arena = new ArenaSettings();
        theme.Atmosphere = new AtmosphereSettings();
        theme.Materials = CreateDarkRitualMaterials();
        return theme;
    }

    public static ArenaSettings CreateDefaultArenaSettings()
    {
        return CreateDarkRitualTheme().Arena;
    }

    public static AtmosphereSettings CreateDefaultAtmosphereSettings()
    {
        return CreateDarkRitualTheme().Atmosphere;
    }

    public static MaterialSpec[] CreateDarkRitualMaterials()
    {
        return new[]
        {
            Material(MaterialRole.FloorStone, "Ritual Obsidian Floor", new Color(0.026f, 0.031f, 0.039f), new Color(0.10f, 0.12f, 0.16f), new Color(0.02f, 0.07f, 0.09f), 0.05f, 0.0f, 0.34f, TexturePattern.ObsidianVeins, false, false),
            Material(MaterialRole.FloorRune, "Cyan Rune Floor Inlay", new Color(0.035f, 0.18f, 0.20f), new Color(0.50f, 1.0f, 0.96f), new Color(0.22f, 0.95f, 1f), 1.65f, 0.0f, 0.55f, TexturePattern.RuneBands, false, false),
            Material(MaterialRole.RadialTrim, "Tarnished Bronze Radial Trim", new Color(0.58f, 0.37f, 0.17f), new Color(0.94f, 0.68f, 0.28f), new Color(0.80f, 0.42f, 0.12f), 0.08f, 0.55f, 0.42f, TexturePattern.TarnishedMetal, false, false),
            Material(MaterialRole.WallStone, "Charred Broken Wall Stone", new Color(0.050f, 0.047f, 0.060f), new Color(0.17f, 0.15f, 0.18f), new Color(0.10f, 0.02f, 0.025f), 0.03f, 0.0f, 0.22f, TexturePattern.WeatheredWall, false, false),
            Material(MaterialRole.WallEdge, "Bloodlit Wall Fractures", new Color(0.28f, 0.035f, 0.035f), new Color(1.0f, 0.16f, 0.08f), new Color(1.0f, 0.12f, 0.06f), 1.15f, 0.0f, 0.36f, TexturePattern.CrackedStone, false, false),
            Material(MaterialRole.Buttress, "Ashen Buttress Stone", new Color(0.070f, 0.067f, 0.078f), new Color(0.19f, 0.17f, 0.20f), new Color(0.03f, 0.02f, 0.04f), 0.02f, 0.0f, 0.18f, TexturePattern.WeatheredWall, false, false),
            Material(MaterialRole.Obelisk, "Glyph Cut Obelisk", new Color(0.035f, 0.030f, 0.050f), new Color(0.33f, 0.12f, 0.58f), new Color(0.52f, 0.18f, 1.0f), 0.72f, 0.0f, 0.30f, TexturePattern.ObeliskGlyphs, false, false),
            Material(MaterialRole.CoreStone, "Cold Core Platform", new Color(0.075f, 0.10f, 0.12f), new Color(0.18f, 0.26f, 0.28f), new Color(0.08f, 0.32f, 0.36f), 0.35f, 0.0f, 0.48f, TexturePattern.ObsidianVeins, false, false),
            Material(MaterialRole.RitualGlow, "Ritual Cyan Flame", new Color(0.18f, 0.78f, 0.92f), new Color(0.72f, 1f, 0.95f), new Color(0.32f, 1f, 0.95f), 2.4f, 0.0f, 0.65f, TexturePattern.PlainGlow, false, false),
            Material(MaterialRole.SkyDome, "Starless Ritual Sky Dome", new Color(0.010f, 0.009f, 0.018f), new Color(0.08f, 0.07f, 0.14f), new Color(0.018f, 0.045f, 0.070f), 0.18f, 0.0f, 0.0f, TexturePattern.SkyFog, true, true),
            Material(MaterialRole.MistGlass, "Low Ritual Mist", new Color(0.13f, 0.18f, 0.20f, 0.42f), new Color(0.20f, 0.45f, 0.48f, 0.55f), new Color(0.12f, 0.45f, 0.48f), 0.45f, 0.0f, 0.12f, TexturePattern.SkyFog, true, true)
        };
    }

    public static MaterialSpec FindMaterialSpec(Theme theme, MaterialRole role)
    {
        if (theme == null || theme.Materials == null)
        {
            return null;
        }

        for (int i = 0; i < theme.Materials.Length; i++)
        {
            MaterialSpec spec = theme.Materials[i];
            if (spec != null && spec.Role == role)
            {
                return spec;
            }
        }

        return null;
    }

    private static MaterialSpec Material(MaterialRole role, string name, Color baseColor, Color detailColor, Color emissionColor, float emissionIntensity, float metallic, float smoothness, TexturePattern pattern, bool useUnlitShader, bool doubleSided)
    {
        MaterialSpec spec = new MaterialSpec();
        spec.Role = role;
        spec.Name = name;
        spec.BaseColor = baseColor;
        spec.DetailColor = detailColor;
        spec.EmissionColor = emissionColor;
        spec.EmissionIntensity = emissionIntensity;
        spec.Metallic = metallic;
        spec.Smoothness = smoothness;
        spec.Pattern = pattern;
        spec.UseUnlitShader = useUnlitShader;
        spec.DoubleSided = doubleSided;
        return spec;
    }
}
