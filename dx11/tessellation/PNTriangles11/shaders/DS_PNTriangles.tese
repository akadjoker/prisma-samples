#version 450
#extension GL_GOOGLE_include_directive : require

#include "PNTriangles11.glsl"

layout(triangles, fractional_odd_spacing, ccw) in;

struct HS_ControlPointOutput
{
    vec3 f3Position;
    vec3 f3Normal;
    vec2 f2TexCoord;
};

layout(location = 0) in vec3 vPosition[];
layout(location = 1) in vec3 vNormal[];
layout(location = 2) in vec2 vTexCoord[];

layout(location = 3) patch in vec3 f3B210;
layout(location = 4) patch in vec3 f3B120;
layout(location = 5) patch in vec3 f3B021;
layout(location = 6) patch in vec3 f3B012;
layout(location = 7) patch in vec3 f3B102;
layout(location = 8) patch in vec3 f3B201;
layout(location = 9) patch in vec3 f3B111;
layout(location = 10) patch in vec3 f3N110;
layout(location = 11) patch in vec3 f3N011;
layout(location = 12) patch in vec3 f3N101;

layout(location = 0) out vec2 oTexCoord;
layout(location = 1) out vec4 oDiffuse;

void main()
{
    HS_ControlPointOutput I[3];
    for (int i = 0; i < 3; i++)
    {
        I[i].f3Position = vPosition[i];
        I[i].f3Normal = vNormal[i];
        I[i].f2TexCoord = vTexCoord[i];
    }

    vec3 f3BarycentricCoords = gl_TessCoord;

    float fU = f3BarycentricCoords.x;
    float fV = f3BarycentricCoords.y;
    float fW = f3BarycentricCoords.z;

    float fUU = fU * fU;
    float fVV = fV * fV;
    float fWW = fW * fW;
    float fUU3 = fUU * 3.0;
    float fVV3 = fVV * 3.0;
    float fWW3 = fWW * 3.0;

    vec3 f3Position = I[0].f3Position * fWW * fW +
                      I[1].f3Position * fUU * fU +
                      I[2].f3Position * fVV * fV +
                      f3B210 * fWW3 * fU +
                      f3B120 * fW * fUU3 +
                      f3B201 * fWW3 * fV +
                      f3B021 * fUU3 * fV +
                      f3B102 * fW * fVV3 +
                      f3B012 * fU * fVV3 +
                      f3B111 * 6.0 * fW * fU * fV;

    vec3 f3Normal = I[0].f3Normal * fWW +
                    I[1].f3Normal * fUU +
                    I[2].f3Normal * fVV +
                    f3N110 * fW * fU +
                    f3N011 * fU * fV +
                    f3N101 * fW * fV;

    f3Normal = normalize(f3Normal);

    oTexCoord = I[0].f2TexCoord * fW + I[1].f2TexCoord * fU + I[2].f2TexCoord * fV;

    oDiffuse.rgb = (g_f4MaterialDiffuseColor * g_f4LightDiffuse * max(0.0, dot(f3Normal, g_f4LightDir.xyz)) + g_f4MaterialAmbientColor).rgb;
    oDiffuse.a = 1.0;

    gl_Position = vec4(f3Position.xyz, 1.0) * g_f4x4ViewProjection;
}
