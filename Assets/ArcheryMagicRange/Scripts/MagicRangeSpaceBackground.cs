using UnityEngine;

public static class MagicRangeSpaceBackground
{
    private const string SpaceTextureResourcePath = "Skyboxes/SpaceBackground";
    private static Material cachedSkyboxMaterial;

    public static void Apply()
    {
        Texture2D spaceTexture = Resources.Load<Texture2D>(SpaceTextureResourcePath);
        if (spaceTexture == null)
        {
            return;
        }

        Material skybox = GetOrCreateSkyboxMaterial(spaceTexture);
        if (skybox == null)
        {
            return;
        }

        RenderSettings.skybox = skybox;
        DynamicGI.UpdateEnvironment();
    }

    private static Material GetOrCreateSkyboxMaterial(Texture2D spaceTexture)
    {
        if (cachedSkyboxMaterial != null && cachedSkyboxMaterial.GetTexture("_MainTex") == spaceTexture)
        {
            return cachedSkyboxMaterial;
        }

        Shader shader = Shader.Find("Skybox/Panoramic");
        if (shader == null)
        {
            return null;
        }

        cachedSkyboxMaterial = new Material(shader)
        {
            name = "Runtime Space Background"
        };
        cachedSkyboxMaterial.SetTexture("_MainTex", spaceTexture);
        cachedSkyboxMaterial.SetColor("_Tint", Color.white);
        cachedSkyboxMaterial.SetFloat("_Exposure", 1.15f);
        cachedSkyboxMaterial.SetFloat("_Rotation", 0f);
        return cachedSkyboxMaterial;
    }
}