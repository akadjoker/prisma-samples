// Ported from DirectX SDK Samples ParallaxOcclusionMapping.fx (Direct3D 9, ATI Research, Natalya Tatarchuk): RenderScenePS, parallax occlusion mapping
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

// Parallax occlusion mapping pixel shader
void main()
{
    // Normalize the interpolated vectors:
    vec3 vViewTS = normalize(vViewTSIn);
    vec3 vViewWS = normalize(vViewWSIn);
    vec3 vLightTS = normalize(vLightTSIn);
    vec3 vNormalWS = normalize(vNormalWSIn);

    vec4 cResultColor = vec4(0.0, 0.0, 0.0, 1.0);

    // Adaptive in-shader level-of-detail system implementation. Compute the current mip level explicitly in the pixel shader and use this information
    // to transition between different levels of detail from the full effect to simple bump mapping.

    // Compute the current gradients:
    vec2 fTexCoordsPerSize = texCoord * g_vTextureDims.xy;

    // Compute all 4 derivatives in x and y in a single instruction to optimize:
    vec4 dxAll = dFdx(vec4(fTexCoordsPerSize, texCoord));
    vec4 dyAll = dFdy(vec4(fTexCoordsPerSize, texCoord));
    vec2 dxSize = dxAll.xy;
    vec2 dx = dxAll.zw;
    vec2 dySize = dyAll.xy;
    vec2 dy = dyAll.zw;

    float fMipLevel;
    float fMipLevelInt;   // mip level integer portion
    float fMipLevelFrac;  // mip level fractional amount for blending in between levels

    float fMinTexCoordDelta;
    vec2 dTexCoords;

    // Find min of change in u and v across quad: compute du and dv magnitude across quad
    dTexCoords = dxSize * dxSize + dySize * dySize;

    // Standard mipmapping uses max here
    fMinTexCoordDelta = max(dTexCoords.x, dTexCoords.y);

    // Compute the current mip level (* 0.5 is effectively computing a square root before)
    // The original takes log2 of the delta directly; log2(0) is -infinity in HLSL and the max() then gives level 0. In GLSL log2(0)
    // is undefined, so a zero delta (a constant texture coordinate across the quad) is given level 0 explicitly: the same result.
    fMipLevel = fMinTexCoordDelta > 0.0 ? max(0.5 * log2(fMinTexCoordDelta), 0.0) : 0.0;

    // Start the current sample located at the input texture coordinate, which would correspond to computing a bump mapping result:
    vec2 texSample = texCoord;

    // Multiplier for visualizing the level of detail
    vec4 cLODColoring = vec4(1.0, 1.0, 3.0, 1.0);

    float fOcclusionShadow = 1.0;

    if (fMipLevel <= float(g_nParams.x))
    {
        // Parallax occlusion mapping offset computation

        // Utilize dynamic flow control to change the number of samples per ray depending on the viewing angle for the surface. Oblique angles require
        // smaller step sizes to achieve more accurate precision for computing displacement. We express the sampling rate as a linear function of the
        // angle between the geometric normal and the view direction ray:
        float fMaxSamples = float(g_nParams.z);
        float fMinSamples = float(g_nParams.y);
        int nNumSteps = int(fMaxSamples + dot(vViewWS, vNormalWS) * (fMinSamples - fMaxSamples));

        // Intersect the view ray with the height field profile along the direction of the parallax offset ray (computed in the vertex shader). In the
        // steps below the height field profile is a piecewise linear curve: find the pair of endpoints between which the intersection between the
        // height field profile and the view ray is found and then compute line segment intersection for the view ray and the line segment formed by
        // the two endpoints. This intersection is the displacement offset from the original texture coordinate.
        float fCurrHeight = 0.0;
        float fStepSize = 1.0 / float(nNumSteps);
        float fPrevHeight = 1.0;
        float fNextHeight = 0.0;

        int nStepIndex = 0;
        bool bCondition = true;

        vec2 vTexOffsetPerStep = fStepSize * vParallaxOffsetTS;
        vec2 vTexCurrentOffset = texCoord;
        float fCurrentBound = 1.0;
        float fParallaxAmount = 0.0;

        vec2 pt1 = vec2(0.0);
        vec2 pt2 = vec2(0.0);

        vec2 texOffset2 = vec2(0.0);

        while (nStepIndex < nNumSteps)
        {
            vTexCurrentOffset -= vTexOffsetPerStep;

            // Sample height map which in this case is stored in the alpha channel of the normal map:
            fCurrHeight = textureGrad(tNormalHeightMap, vTexCurrentOffset, dx, dy).a;

            fCurrentBound -= fStepSize;

            if (fCurrHeight > fCurrentBound)
            {
                pt1 = vec2(fCurrentBound, fCurrHeight);
                pt2 = vec2(fCurrentBound + fStepSize, fPrevHeight);

                texOffset2 = vTexCurrentOffset - vTexOffsetPerStep;

                nStepIndex = nNumSteps + 1;
                fPrevHeight = fCurrHeight;
            }
            else
            {
                nStepIndex++;
                fPrevHeight = fCurrHeight;
            }
        }

        float fDelta2 = pt2.x - pt2.y;
        float fDelta1 = pt1.x - pt1.y;

        float fDenominator = fDelta2 - fDelta1;

        // SM 3.0 requires a check for divide by zero, since that operation will generate an 'Inf' number instead of 0
        if (fDenominator == 0.0)
        {
            fParallaxAmount = 0.0;
        }
        else
        {
            fParallaxAmount = (pt1.x * fDelta2 - pt2.x * fDelta1) / fDenominator;
        }

        vec2 vParallaxOffset = vParallaxOffsetTS * (1.0 - fParallaxAmount);

        // The computed texture offset for the displaced point on the pseudo-extruded surface:
        vec2 texSampleBase = texCoord - vParallaxOffset;
        texSample = texSampleBase;

        // Lerp to bump mapping only if we are in between, transition section:
        cLODColoring = vec4(1.0, 1.0, 1.0, 1.0);

        if (fMipLevel > float(g_nParams.x - 1))
        {
            // Lerp based on the fractional part:
            fMipLevelFrac = modf(fMipLevel, fMipLevelInt);

            if (g_bParams.x != 0)
            {
                // For visualizing: lerping from regular POM-resulted color through blue color for transition layer:
                cLODColoring = vec4(1.0, 1.0, max(1.0, 2.0 * fMipLevelFrac), 1.0);
            }

            // Lerp the texture coordinate from parallax occlusion mapped coordinate to bump mapping smoothly based on the current mip level:
            texSample = texSampleBase + fMipLevelFrac * (texCoord - texSampleBase);
        }

        if (g_bParams.z != 0)
        {
            vec2 vLightRayTS = vLightTS.xy * g_fParams.z;

            // Compute the soft blurry shadows taking into account self-occlusion for features of the height field:
            float fShadowSoftening = g_fParams.w;
            float sh0 = textureGrad(tNormalHeightMap, texSampleBase, dx, dy).a;
            float shA = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.88, dx, dy).a - sh0 - 0.88) * 1.0 * fShadowSoftening;
            float sh9 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.77, dx, dy).a - sh0 - 0.77) * 2.0 * fShadowSoftening;
            float sh8 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.66, dx, dy).a - sh0 - 0.66) * 4.0 * fShadowSoftening;
            float sh7 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.55, dx, dy).a - sh0 - 0.55) * 6.0 * fShadowSoftening;
            float sh6 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.44, dx, dy).a - sh0 - 0.44) * 8.0 * fShadowSoftening;
            float sh5 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.33, dx, dy).a - sh0 - 0.33) * 10.0 * fShadowSoftening;
            float sh4 = (textureGrad(tNormalHeightMap, texSampleBase + vLightRayTS * 0.22, dx, dy).a - sh0 - 0.22) * 12.0 * fShadowSoftening;

            // Compute the actual shadow strength:
            fOcclusionShadow = 1.0 - max(max(max(max(max(max(shA, sh9), sh8), sh7), sh6), sh5), sh4);

            // The previous computation overbrightens the image, let's adjust for that:
            fOcclusionShadow = fOcclusionShadow * 0.6 + 0.4;
        }
    }

    // Compute resulting color for the pixel:
    cResultColor = ComputeIllumination(texSample, vLightTS, vViewTS, fOcclusionShadow);

    if (g_bParams.x != 0)
    {
        cResultColor *= cLODColoring;
    }

    // Visualize currently computed mip level, tinting the color blue if we are in the region outside of the threshold level:
    if (g_bParams.y != 0)
    {
        cResultColor = vec4(fMipLevel);
    }

    outColor = cResultColor;
}
