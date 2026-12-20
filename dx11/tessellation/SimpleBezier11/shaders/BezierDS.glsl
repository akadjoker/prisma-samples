// BezierDS (SimpleBezier11.hlsl), included by the three evaluation shaders, one per partitioning mode
// (BEZIER_HS_PARTITION in the original).

layout(set = 0, binding = 0, std140) uniform cbPerFrame
{
    mat4 g_mViewProjection;
    vec3 g_vCameraPosWorld;
    float g_fTessellationFactor;
};

layout(location = 0) in vec3 vBezierPos[];

layout(location = 0) out vec3 vWorldPos;
layout(location = 1) out vec3 vNormal;

vec4 BernsteinBasis(float t)
{
    float invT = 1.0 - t;

    return vec4(invT * invT * invT,
                3.0 * t * invT * invT,
                3.0 * t * t * invT,
                t * t * t);
}

vec4 dBernsteinBasis(float t)
{
    float invT = 1.0 - t;

    return vec4(-3.0 * invT * invT,
                3.0 * invT * invT - 6.0 * t * invT,
                6.0 * t * invT - 3.0 * t * t,
                3.0 * t * t);
}

vec3 EvaluateBezier(vec4 BasisU, vec4 BasisV)
{
    vec3 Value = vec3(0.0);
    Value = BasisV.x * (vBezierPos[0] * BasisU.x + vBezierPos[1] * BasisU.y + vBezierPos[2] * BasisU.z + vBezierPos[3] * BasisU.w);
    Value += BasisV.y * (vBezierPos[4] * BasisU.x + vBezierPos[5] * BasisU.y + vBezierPos[6] * BasisU.z + vBezierPos[7] * BasisU.w);
    Value += BasisV.z * (vBezierPos[8] * BasisU.x + vBezierPos[9] * BasisU.y + vBezierPos[10] * BasisU.z + vBezierPos[11] * BasisU.w);
    Value += BasisV.w * (vBezierPos[12] * BasisU.x + vBezierPos[13] * BasisU.y + vBezierPos[14] * BasisU.z + vBezierPos[15] * BasisU.w);

    return Value;
}

void main()
{
    vec2 UV = gl_TessCoord.xy;
    vec4 BasisU = BernsteinBasis(UV.x);
    vec4 BasisV = BernsteinBasis(UV.y);
    vec4 dBasisU = dBernsteinBasis(UV.x);
    vec4 dBasisV = dBernsteinBasis(UV.y);

    vec3 WorldPos = EvaluateBezier(BasisU, BasisV);
    vec3 Tangent = EvaluateBezier(dBasisU, BasisV);
    vec3 BiTangent = EvaluateBezier(BasisU, dBasisV);
    vec3 Norm = normalize(cross(Tangent, BiTangent));

    gl_Position = vec4(WorldPos, 1.0) * g_mViewProjection;
    vWorldPos = WorldPos;
    vNormal = Norm;
}
