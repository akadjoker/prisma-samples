#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"
#include "shader_textures.glsl"
#include "ComputeIllumination.glsl"

layout(location = 0) in vec2 texCoord;
layout(location = 1) in vec3 vLightTSIn;
layout(location = 2) in vec3 vViewTSIn;
layout(location = 3) in vec2 vParallaxOffsetTS;
layout(location = 4) in vec3 vNormalWSIn;
layout(location = 5) in vec3 vViewWSIn;

layout(location = 0) out vec4 oColor;

void main()
{
    vec3 vViewTS = normalize(vViewTSIn);
    vec3 vViewWS = normalize(vViewWSIn);
    vec3 vLightTS = normalize(vLightTSIn);
    vec3 vNormalWS = normalize(vNormalWSIn);

    vec4 cResultColor = vec4(0.0, 0.0, 0.0, 1.0);

    vec2 dx = dFdx(texCoord);
    vec2 dy = dFdy(texCoord);

    int nNumSteps = int(float(g_nMaxSamples) + dot(vViewWS, vNormalWS) * (float(g_nMinSamples) - float(g_nMaxSamples)));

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

        fCurrHeight = textureGrad(g_nmhTexture, vTexCurrentOffset, dx, dy).a;

        fCurrentBound -= fStepSize;

        if (fCurrHeight > fCurrentBound)
        {
            pt1 = vec2(fCurrentBound, fCurrHeight);
            pt2 = vec2(fCurrentBound + fStepSize, fPrevHeight);

            texOffset2 = vTexCurrentOffset - vTexOffsetPerStep;

            nStepIndex = nNumSteps + 1;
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

    if (fDenominator == 0.0)
    {
        fParallaxAmount = 0.0;
    }
    else
    {
        fParallaxAmount = (pt1.x * fDelta2 - pt2.x * fDelta1) / fDenominator;
    }

    vec2 vParallaxOffset = vParallaxOffsetTS * (1.0 - fParallaxAmount);

    vec2 texSample = texCoord - vParallaxOffset;

    cResultColor = ComputeIllumination(texSample, vLightTS, vViewTS);

    oColor = cResultColor;
}
