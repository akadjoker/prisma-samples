// Ported from DirectX SDK Samples ParallaxOcclusionMapping.fx (Direct3D 9, ATI Research, Natalya Tatarchuk): RenderSceneVS
#version 450

// g_mWorldViewProjection ... g_fHeightMapScale of the effect. Every uniform slot is global across the stages, so both stages declare the same block.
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
    vec4 g_vPixelOffset; // xy: the Direct3D 9 half pixel, (1 / width, -1 / height) in clip space units per w
};

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec2 inTexCoord;
layout(location = 2) in vec3 vInNormalOS;
layout(location = 3) in vec3 vInTangentOS;
layout(location = 4) in vec3 vInBinormalOS;

layout(location = 0) out vec2 texCoord;
layout(location = 1) out vec3 vLightTS;           // light vector in tangent space, denormalized
layout(location = 2) out vec3 vViewTS;            // view vector in tangent space, denormalized
layout(location = 3) out vec2 vParallaxOffsetTS;  // Parallax offset vector in tangent space
layout(location = 4) out vec3 vNormalWSOut;       // Normal vector in world space
layout(location = 5) out vec3 vViewWS;            // View vector in world space

void main()
{
    // float4 inPositionOS : POSITION from a float3 element: w is 1
    vec4 inPositionOS = vec4(inPosition, 1.0);

    // Transform and output input position
    gl_Position = inPositionOS * g_mWorldViewProjection;
    // Direct3D 9 puts the pixel centres on the integer coordinates, Direct3D 10 and later half a pixel further: shift the whole picture by half a pixel
    gl_Position.xy += g_vPixelOffset.xy * gl_Position.w;

    // Propagate texture coordinate through:
    texCoord = inTexCoord * g_fParams.y;

    // Transform the normal, tangent and binormal vectors from object space to homogeneous projection space:
    mat3 mWorld3 = mat3(g_mWorld);
    vec3 vNormalWS = vInNormalOS * mWorld3;
    vec3 vTangentWS = vInTangentOS * mWorld3;
    vec3 vBinormalWS = vInBinormalOS * mWorld3;

    // Propagate the world space vertex normal through:
    vNormalWSOut = vNormalWS;

    vNormalWS = normalize(vNormalWS);
    vTangentWS = normalize(vTangentWS);
    vBinormalWS = normalize(vBinormalWS);

    // Compute position in world space:
    vec4 vPositionWS = inPositionOS * g_mWorld;

    // Compute and output the world view vector (unnormalized):
    vec3 vViewWSLocal = g_vEye.xyz - vPositionWS.xyz;
    vViewWS = vViewWSLocal;

    // Compute denormalized light vector in world space:
    vec3 vLightWS = g_LightDir.xyz;

    // float3x3( vTangentWS, vBinormalWS, vNormalWS ) has the three vectors as rows: GLSL builds a matrix from columns, so this is its transpose.
    // mul( vLightWS, mWorldToTangent ) is the sum of the rows weighted by the light, mul( mWorldToTangent, vViewWS ) the dot products with the rows.
    mat3 mTangentRows = mat3(vTangentWS, vBinormalWS, vNormalWS);

    // Propagate the view and the light vectors (in tangent space):
    vLightTS = mTangentRows * vLightWS;
    vViewTS = vViewWSLocal * mTangentRows;

    // Compute initial parallax displacement direction:
    vec2 vParallaxDirection = normalize(vViewTS.xy);

    // The length of this vector determines the furthest amount of displacement:
    float fLength = length(vViewTS);
    float fParallaxLength = sqrt(fLength * fLength - vViewTS.z * vViewTS.z) / vViewTS.z;

    // Compute the actual reverse parallax displacement vector:
    vParallaxOffsetTS = vParallaxDirection * fParallaxLength;

    // Need to scale the amount of displacement to account for different height ranges in height maps.
    vParallaxOffsetTS *= g_fParams.z;
}
