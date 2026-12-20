layout(set = 0, binding = 0, std140) uniform cbPNTriangles
{
    mat4 g_f4x4World;
    mat4 g_f4x4ViewProjection;
    mat4 g_f4x4WorldViewProjection;
    vec4 g_f4LightDir;
    vec4 g_f4Eye;
    vec4 g_f4ViewVector;
    vec4 g_f4TessFactors;
    vec4 g_f4ScreenParams;
    vec4 g_f4GUIParams1;
    vec4 g_f4GUIParams2;
    vec4 g_f4ViewFrustumPlanes[4];
};

const vec4 g_f4MaterialDiffuseColor = vec4(1.0, 1.0, 1.0, 1.0);
const vec4 g_f4LightDiffuse = vec4(1.0, 1.0, 1.0, 1.0);
const vec4 g_f4MaterialAmbientColor = vec4(0.2, 0.2, 0.2, 1.0);

const float g_fMaxScreenWidth = 2560.0;
const float g_fMaxScreenHeight = 1600.0;
