#version 450
#extension GL_GOOGLE_include_directive : require

// BezierDS with [partitioning("fractional_even")] on the hull shader of the original.
layout(quads, fractional_even_spacing, ccw) in;

#include "BezierDS.glsl"
