layout(set = 0, binding = 0, std140) uniform cbMain
{
    mat4 g_mWorld;
    mat4 g_mView;
    mat4 g_mProjection;
    mat4 g_mWorldViewProjection;
    mat4 g_mViewProjection;
    mat4 g_mInvView;
    vec4 g_vScreenResolution;
    vec4 g_vMeshColor;
    vec4 g_vTessellationFactor;
    vec4 g_vDetailTessellationHeightScale;
    vec4 g_vGridSize;
    vec4 g_vDebugColorMultiply;
    vec4 g_vDebugColorAdd;
    vec4 g_vFrustumPlaneEquation[4];
};

layout(set = 0, binding = 1, std140) uniform cbMaterial
{
    vec4 g_materialAmbientColor;
    vec4 g_materialDiffuseColor;
    vec4 g_materialSpecularColor;
    vec4 g_fSpecularExponent;

    vec4 g_LightPosition;
    vec4 g_LightDiffuse;
    vec4 g_LightAmbient;

    vec4 g_vEye;
    vec4 g_fBaseTextureRepeat;
    vec4 g_fPOMHeightMapScale;

    vec4 g_fShadowSoftening;

    int g_nMinSamples;
    int g_nMaxSamples;
};
