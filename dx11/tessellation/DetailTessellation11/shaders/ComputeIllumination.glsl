vec4 ComputeIllumination(vec2 texCoord, vec3 vLightTS, vec3 vViewTS)
{
    vec3 vNormalTS = normalize(texture(g_nmhTexture, texCoord) * 2.0 - 1.0).xyz;

    vec4 cBaseColor = texture(g_baseTexture, texCoord);

    vec4 cDiffuse = clamp(dot(vNormalTS, vLightTS), 0.0, 1.0) * g_materialDiffuseColor;

    vec4 cSpecular = vec4(0.0);

    vec4 cFinalColor = (g_materialAmbientColor + cDiffuse) * cBaseColor + cSpecular;

    return cFinalColor;
}
