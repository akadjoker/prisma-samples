// Ported from DirectX SDK Samples ParallaxOcclusionMapping.fx (Direct3D 9, ATI Research, Natalya Tatarchuk): RenderSceneParallaxMappingPS
#version 450

layout(set = 0, binding = 0, std140, row_major) uniform Parameters
{
    mat4 g_mWorldViewProjection;
    mat4 g_mWorld;
    vec4 g_vEye;
    vec4 g_LightDir;
    vec4 g_materialAmbientColor;
    vec4 g_materialDiffuseColor;
    vec4 g_materialSpecularColor;
    vec4 g_vTextureDims;
    vec4 g_fParams;     // x g_fSpecularExponent, y g_fBaseTextureRepeat, z g_fHeightMapScale, w g_fShadowSoftening
    ivec4 g_nParams;    // x g_nLODThreshold, y g_nMinSamples, z g_nMaxSamples, w g_bAddSpecular
    ivec4 g_bParams;    // x g_bVisualizeLOD, y g_bVisualizeMipLevel, z g_bDisplayShadows
    vec4 g_vPixelOffset;
};

layout(set = 1, binding = 0) uniform sampler2D tBase;               // g_baseTexture
layout(set = 1, binding = 1) uniform sampler2D tNormalHeightMap;    // g_nmhTexture

layout(location = 0) in vec2 texCoord;
layout(location = 1) in vec3 vLightTSIn;
layout(location = 2) in vec3 vViewTSIn;
layout(location = 3) in vec2 vParallaxOffsetTS;
layout(location = 4) in vec3 vNormalWSIn;
layout(location = 5) in vec3 vViewWSIn;

layout(location = 0) out vec4 outColor;

float saturate(float x)
{
    return clamp(x, 0.0, 1.0);
}

// Function:    ComputeIllumination
// Description: Computes phong illumination for the given pixel using its attribute textures and a light vector.
vec4 ComputeIllumination(vec2 texCoord, vec3 vLightTS, vec3 vViewTS, float fOcclusionShadow)
{
    // Sample the normal from the normal map for the given texture sample: normalize of a float4, then the first three components
    vec3 vNormalTS = normalize(texture(tNormalHeightMap, texCoord) * 2.0 - 1.0).xyz;

    // Sample base map:
    vec4 cBaseColor = texture(tBase, texCoord);

    // Compute diffuse color component:
    vec3 vLightTSAdj = vec3(vLightTS.x, -vLightTS.y, vLightTS.z);

    vec4 cDiffuse = saturate(dot(vNormalTS, vLightTSAdj)) * g_materialDiffuseColor;

    // Compute the specular component if desired:
    vec4 cSpecular = vec4(0.0);
    if (g_nParams.w != 0)
    {
        vec3 vReflectionTS = normalize(2.0 * dot(vViewTS, vNormalTS) * vNormalTS - vViewTS);

        float fRdotL = saturate(dot(vReflectionTS, vLightTSAdj));
        cSpecular = saturate(pow(fRdotL, g_fParams.x)) * g_materialSpecularColor;
    }

    // Composite the final color:
    vec4 cFinalColor = ((g_materialAmbientColor + cDiffuse) * cBaseColor + cSpecular) * fOcclusionShadow;

    return cFinalColor;
}

// Apply parallax mapping with offset limiting technique to the current pixel
void main()
{
    const float sfHeightBias = 0.01;

    // Normalize the interpolated vectors:
    vec3 vViewTS = normalize(vViewTSIn);
    vec3 vLightTS = normalize(vLightTSIn);

    // Sample the height map at the current texture coordinate:
    float fCurrentHeight = texture(tNormalHeightMap, texCoord).a;

    // Scale and bias this height map value:
    float fHeight = fCurrentHeight * g_fParams.z + sfHeightBias;

    // Perform offset limiting if desired:
    fHeight /= vViewTS.z;

    // Compute the offset vector for approximating parallax:
    vec2 texSample = texCoord + vViewTS.xy * fHeight;

    vec4 cResultColor = vec4(0.0, 0.0, 0.0, 1.0);

    // Compute resulting color for the pixel:
    cResultColor = ComputeIllumination(texSample, vLightTS, vViewTS, 1.0);

    outColor = cResultColor;
}
