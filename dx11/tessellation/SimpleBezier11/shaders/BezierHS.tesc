#version 450

// BezierHS and BezierConstantHS (SimpleBezier11.hlsl): 16 control points in and out, all tessellation factors from
// g_fTessellationFactor. The partitioning, which HLSL sets on the hull shader, is on the evaluation shaders in GLSL.

layout(vertices = 16) out;

layout(set = 0, binding = 0, std140) uniform cbPerFrame
{
    mat4 g_mViewProjection;
    vec3 g_vCameraPosWorld;
    float g_fTessellationFactor;
};

layout(location = 0) in vec3 vControlPoint[];
layout(location = 0) out vec3 vBezierPos[];

void main()
{
    vBezierPos[gl_InvocationID] = vControlPoint[gl_InvocationID];
    if (gl_InvocationID == 0)
    {
        float TessAmount = g_fTessellationFactor;
        gl_TessLevelOuter[0] = TessAmount;
        gl_TessLevelOuter[1] = TessAmount;
        gl_TessLevelOuter[2] = TessAmount;
        gl_TessLevelOuter[3] = TessAmount;
        gl_TessLevelInner[0] = TessAmount;
        gl_TessLevelInner[1] = TessAmount;
    }
}
