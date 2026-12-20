#version 450
#extension GL_GOOGLE_include_directive : require

// BezierDS with [partitioning("integer")] on the hull shader of the original.
layout(quads, equal_spacing, ccw) in;

#include "BezierDS.glsl"
