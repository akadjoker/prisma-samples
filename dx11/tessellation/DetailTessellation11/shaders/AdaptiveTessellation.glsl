float GetEdgeDotProduct(vec3 f3EdgeNormal0, vec3 f3EdgeNormal1, vec3 f3ViewVector)
{
    vec3 f3EdgeNormal = normalize((f3EdgeNormal0 + f3EdgeNormal1) * 0.5);

    float fEdgeDotProduct = dot(f3EdgeNormal, f3ViewVector);

    return fEdgeDotProduct;
}

vec2 GetScreenSpacePosition(vec3 f3Position, mat4 f4x4ViewProjection, float fScreenWidth, float fScreenHeight)
{
    vec4 f4ProjectedPosition = vec4(f3Position, 1.0) * f4x4ViewProjection;

    vec2 f2ScreenPosition = f4ProjectedPosition.xy / f4ProjectedPosition.ww;

    f2ScreenPosition = (f2ScreenPosition + 1.0) * 0.5 * vec2(fScreenWidth, -fScreenHeight);

    return f2ScreenPosition;
}

float DistanceFromPlane(vec3 f3Position, vec4 f4PlaneEquation)
{
    float fDistance = dot(vec4(f3Position, 1.0), f4PlaneEquation);

    return fDistance;
}

float GetDistanceAdaptiveScaleFactor(vec3 f3Eye, vec3 f3EdgePosition0, vec3 f3EdgePosition1, float fMinDistance, float fRange)
{
    vec3 f3MidPoint = (f3EdgePosition0 + f3EdgePosition1) * 0.5;

    float fDistance = distance(f3MidPoint, f3Eye) - fMinDistance;

    float fScale = 1.0 - clamp(fDistance / fRange, 0.0, 1.0);

    return fScale;
}

float GetOrientationAdaptiveScaleFactor(float fEdgeDotProduct, float fSilhouetteEpsilon)
{
    float fScale = 1.0 - abs(fEdgeDotProduct);

    fScale = clamp((fScale - fSilhouetteEpsilon) / (1.0 - fSilhouetteEpsilon), 0.0, 1.0);

    return fScale;
}

float GetScreenResolutionAdaptiveScaleFactor(float fCurrentWidth, float fCurrentHeight, float fMaxWidth, float fMaxHeight)
{
    float fMaxArea = fMaxWidth * fMaxHeight;

    float fCurrentArea = fCurrentWidth * fCurrentHeight;

    float fScale = clamp(fCurrentArea / fMaxArea, 0.0, 1.0);

    return fScale;
}

float GetScreenSpaceAdaptiveScaleFactor(vec2 f2EdgeScreenPosition0, vec2 f2EdgeScreenPosition1, float fMaxEdgeTessFactor, float fTargetEdgePrimitiveSize)
{
    float fEdgeScreenLength = distance(f2EdgeScreenPosition0, f2EdgeScreenPosition1);

    float fTargetTessFactor = fEdgeScreenLength / fTargetEdgePrimitiveSize;

    fTargetTessFactor /= fMaxEdgeTessFactor;

    float fScale = clamp(fTargetTessFactor, 0.0, 1.0);

    return fScale;
}

bool BackFaceCull(float fEdgeDotProduct0, float fEdgeDotProduct1, float fEdgeDotProduct2, float fBackFaceEpsilon)
{
    vec3 f3BackFaceCull;

    f3BackFaceCull.x = (fEdgeDotProduct0 > -fBackFaceEpsilon) ? (0.0) : (1.0);
    f3BackFaceCull.y = (fEdgeDotProduct1 > -fBackFaceEpsilon) ? (0.0) : (1.0);
    f3BackFaceCull.z = (fEdgeDotProduct2 > -fBackFaceEpsilon) ? (0.0) : (1.0);

    return all(bvec3(f3BackFaceCull));
}

bool ViewFrustumCull(vec3 f3EdgePosition0, vec3 f3EdgePosition1, vec3 f3EdgePosition2, vec4 f4ViewFrustumPlanes[4], float fCullEpsilon)
{
    vec4 f4PlaneTest;
    float fPlaneTest;

    f4PlaneTest.x = ((DistanceFromPlane(f3EdgePosition0, f4ViewFrustumPlanes[0]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition1, f4ViewFrustumPlanes[0]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition2, f4ViewFrustumPlanes[0]) > -fCullEpsilon) ? 1.0 : 0.0);
    f4PlaneTest.y = ((DistanceFromPlane(f3EdgePosition0, f4ViewFrustumPlanes[1]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition1, f4ViewFrustumPlanes[1]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition2, f4ViewFrustumPlanes[1]) > -fCullEpsilon) ? 1.0 : 0.0);
    f4PlaneTest.z = ((DistanceFromPlane(f3EdgePosition0, f4ViewFrustumPlanes[2]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition1, f4ViewFrustumPlanes[2]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition2, f4ViewFrustumPlanes[2]) > -fCullEpsilon) ? 1.0 : 0.0);
    f4PlaneTest.w = ((DistanceFromPlane(f3EdgePosition0, f4ViewFrustumPlanes[3]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition1, f4ViewFrustumPlanes[3]) > -fCullEpsilon) ? 1.0 : 0.0) +
                    ((DistanceFromPlane(f3EdgePosition2, f4ViewFrustumPlanes[3]) > -fCullEpsilon) ? 1.0 : 0.0);

    return !all(bvec4(f4PlaneTest));
}
