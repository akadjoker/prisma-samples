// Ported from DirectX SDK Samples DetailTessellation11.cpp, DetailTessellation11.hlsl, AdaptiveTessellation.hlsl, POM.hlsl, Particle.hlsl, shader_include.hlsl and
// Grid_Creation11.cpp (MIT, Microsoft; contributed by the AMD Developer Relations Team): detail tessellation of a grid with a density map, against bump mapping
// and parallax occlusion mapping, with the point sprite of the light.
// Run: dx11/tools/run.sh DetailTessellation11 <gl|vulkan|d3d12> [frames N] [width W] [height H] [time T] [method disabled|pom|detail] [grid N]
//      [texture 0-6] [wireframe 0|1] [displacement 0|1] [scheme off|distance|screenspace] [trianglesize 4-20] [density 0|1] [frustumculling 0|1]
//      [tessedges 0.1-15] [tessinside 0.1-15] [link 0|1] [animatedcamera 0|1] [framebasedanimation 0|1] [customdiffuse file] [customnormalheight file]
//      [customheightscale F] [customdensityscale F] [custommeaningfuldifference F] [custombasetexturerepeat F] [--shot file.png]
// Keys (the sample UI): 1, 2 and 3 pick Bump Mapping, Parallax Occlusion Mapping and Detail Tessellation; X picks the next texture; F, M, N, U, L and C toggle
// Wireframe, Displacement, Density-based, Frustum Culling, Link Tess. Factors and Rotating Camera; O, I and R pick the adaptive scheme Off, Distance and Screen
// Space; 4, 5 and 6 raise the Desired Triangle Size, the Tess. Factor (edges) and the Tess. Factor (inside) and Left Shift with the key lowers it; Enter resets
// the camera and the light; W, A, S, D, E and Q move the camera and the left button turns it; the right button turns the light. As in the original, Displacement,
// the adaptive scheme, Density-based and Frustum Culling answer only to Detail Tessellation, and the sliders and Link only when their adaptive scheme allows.

class DetailTessellationTexture
{
    public string DiffuseMap;
    public string NormalHeightMap;
    public string DisplayName;
    public float fHeightScale;
    public float fBaseTextureRepeat;
    public float fDensityScale;
    public float fMeaningfulDifference;

    public DetailTessellationTexture(string diffuseMap, string normalHeightMap, string displayName, float heightScale, float baseTextureRepeat, float densityScale, float meaningfulDifference)
    {
        DiffuseMap = diffuseMap;
        NormalHeightMap = normalHeightMap;
        DisplayName = displayName;
        fHeightScale = heightScale;
        fBaseTextureRepeat = baseTextureRepeat;
        fDensityScale = densityScale;
        fMeaningfulDifference = meaningfulDifference;
    }
}

static class DetailTessellation11
{
    const float GRID_SIZE = 200.0f;
    const float MAX_TESSELLATION_FACTOR = 15.0f;

    const int TESSELLATIONMETHOD_DISABLED = 0;
    const int TESSELLATIONMETHOD_DISABLED_POM = 1;
    const int TESSELLATIONMETHOD_DETAIL_TESSELLATION = 2;

    const int NUM_TEXTURES = 7;

    const int IDC_RADIOBUTTON_DISABLED = 11;
    const int IDC_RADIOBUTTON_POM = 12;
    const int IDC_RADIOBUTTON_DETAILTESSELLATION = 13;
    const int IDC_COMBOBOX_TEXTURE = 15;
    const int IDC_CHECKBOX_WIREFRAME = 16;
    const int IDC_CHECKBOX_DISPLACEMENT = 18;
    const int IDC_CHECKBOX_DENSITYBASED = 19;
    const int IDC_RADIOBUTTON_ADAPTIVESCHEME_OFF = 21;
    const int IDC_RADIOBUTTON_ADAPTIVESCHEME_DISTANCE = 22;
    const int IDC_RADIOBUTTON_ADAPTIVESCHEME_SCREENSPACE = 23;
    const int IDC_SLIDER_DESIRED_TRIANGLE_SIZE = 25;
    const int IDC_CHECKBOX_FRUSTUMCULLING = 26;
    const int IDC_SLIDER_TESS_FACTOR_EDGES = 32;
    const int IDC_SLIDER_TESS_FACTOR_INSIDE = 34;
    const int IDC_CHECKBOX_LINK_TESS_FACTORS = 35;
    const int IDC_CHECKBOX_ROTATING_CAMERA = 36;

    const int CB_MAIN_FLOATS = 140;
    const int CB_MATERIAL_BYTES = 192;
    const int TANGENTSPACEVERTEX_FLOATS = 14;

    const int LIGHT_PIPELINE_KEY = 1 << 20;

    static DetailTessellationTexture[] DetailTessellationTextures = new DetailTessellationTexture[NUM_TEXTURES + 1]
    {
        new DetailTessellationTexture("Textures/rocks.jpg", "Textures/rocks_NM_height.dds", "Rocks", 10.0f, 1.0f, 25.0f, 2.0f / 255.0f),
        new DetailTessellationTexture("Textures/stones.bmp", "Textures/stones_NM_height.dds", "Stones", 5.0f, 1.0f, 10.0f, 5.0f / 255.0f),
        new DetailTessellationTexture("Textures/wall.jpg", "Textures/wall_NM_height.dds", "Wall", 8.0f, 1.0f, 7.0f, 7.0f / 255.0f),
        new DetailTessellationTexture("Textures/wood.jpg", "Textures/four_NM_height.dds", "Four shapes", 30.0f, 1.0f, 35.0f, 2.0f / 255.0f),
        new DetailTessellationTexture("Textures/concrete.bmp", "Textures/bump_NM_height.dds", "Bump", 10.0f, 4.0f, 50.0f, 2.0f / 255.0f),
        new DetailTessellationTexture("Textures/concrete.bmp", "Textures/dent_NM_height.dds", "Dent", 10.0f, 4.0f, 50.0f, 2.0f / 255.0f),
        new DetailTessellationTexture("Textures/wood.jpg", "Textures/saint_NM_height.dds", "Saints", 20.0f, 1.0f, 40.0f, 2.0f / 255.0f),
        new DetailTessellationTexture("", "", "Custom", 5.0f, 1.0f, 10.0f, 2.0f / 255.0f)
    };
    static int g_dwNumTextures = 0;
    static int[] g_pDetailTessellationBaseTextureRV = new int[NUM_TEXTURES + 1];
    static int[] g_pDetailTessellationHeightTextureRV = new int[NUM_TEXTURES + 1];
    static int g_pLightTextureRV = 0;

    static int g_pGridTangentSpaceVB = 0;
    static int g_pGridTangentSpaceIB = 0;
    static int g_pMainCB = 0;
    static int g_pMaterialCB = 0;
    static int[] g_pGridDensityVB = new int[NUM_TEXTURES + 1];
    static int g_pParticleVB = 0;

    static int g_pSamplerStateLinear = 0;

    static int g_pPOMVS = 0;
    static int g_pPOMPS = 0;
    static int g_pDetailTessellationVS = 0;
    static int g_pNoTessellationVS = 0;
    static int g_pDetailTessellationHS = 0;
    static int g_pDetailTessellationDS = 0;
    static int g_pBumpMapPS = 0;
    static int g_pParticleVS = 0;
    static int g_pParticleGS = 0;
    static int g_pParticlePS = 0;

    static float[] g_vecEye = new float[] { 76.099495f, 43.191154f, -110.108971f, 0.0f };
    static float[] g_vecAt = new float[] { 75.590889f, 42.676582f, -109.418678f, 0.0f };
    static float[] g_LightPosition = new float[] { 100.0f, 30.0f, -50.0f, 1.0f };
    static float[] g_pWorldSpaceFrustumPlaneEquation = new float[24];

    static uint g_dwGridTessellation = 50;
    static bool g_bEnableWireFrame = false;
    static float g_fTessellationFactorEdges = 7.0f;
    static float g_fTessellationFactorInside = 7.0f;
    static int g_nTessellationMethod = TESSELLATIONMETHOD_DETAIL_TESSELLATION;
    static int g_nCurrentTexture = 0;
    static bool g_bFrameBasedAnimation = false;
    static bool g_bAnimatedCamera = false;
    static bool g_bDisplacementEnabled = true;
    static bool g_bDensityBasedDetailTessellation = true;
    static bool g_bDistanceAdaptiveDetailTessellation = true;
    static bool g_bScreenSpaceAdaptiveDetailTessellation = false;
    static bool g_bUseFrustumCullingOptimization = true;
    static float g_fDesiredTriangleSize = 10.0f;

    static string g_pszCustomTextureDiffuseFilename = "";
    static string g_pszCustomTextureNormalHeightFilename = "";

    static FirstPersonCamera g_Camera;
    static DirectionWidget g_LightControl = new DirectionWidget();

    static ComboBox g_TextureCombo;
    static CheckBox g_WireframeCheck = new CheckBox(false);
    static CheckBox g_DisplacementCheck = new CheckBox(true);
    static CheckBox g_DensityBasedCheck = new CheckBox(true);
    static CheckBox g_FrustumCullingCheck = new CheckBox(true);
    static CheckBox g_LinkTessFactorsCheck = new CheckBox(true);
    static CheckBox g_RotatingCameraCheck = new CheckBox(false);
    static Slider g_DesiredTriangleSizeSlider = new Slider(4 * 10, 20 * 10, 10 * 10);
    static Slider g_TessFactorEdgesSlider = new Slider(1, (int)(MAX_TESSELLATION_FACTOR * 10), 7 * 10);
    static Slider g_TessFactorInsideSlider = new Slider(1, (int)(MAX_TESSELLATION_FACTOR * 10), 7 * 10);

    static bool g_bDetailControlsEnabled = true;
    static bool g_bDesiredTriangleSizeEnabled = false;
    static bool g_bTessFactorsEnabled = true;

    static float[] g_GridVertices;
    static ushort[] g_GridIndices;

    static Dictionary<int, int> g_Pipelines = new Dictionary<int, int>();

    static string Error()
    {
        byte[] text = new byte[1024];
        int n = ZP.zp_error(text, text.Length);
        string s = "";
        for (int i = 0; i < n && i < text.Length; i++)
        {
            s += (char)text[i];
        }
        return s;
    }

    static bool g_bSay = true;

    static void Say(string text)
    {
        if (g_bSay)
        {
            Console.WriteLine(text);
        }
    }

    static string OnOff(bool value)
    {
        return value ? "on" : "off";
    }

    static string MethodName(int method)
    {
        if (method == TESSELLATIONMETHOD_DISABLED) return "Bump Mapping";
        if (method == TESSELLATIONMETHOD_DISABLED_POM) return "Parallax Occlusion Mapping";
        return "Detail Tessellation";
    }

    static string SchemeName()
    {
        if (g_bDistanceAdaptiveDetailTessellation) return "Distance";
        if (g_bScreenSpaceAdaptiveDetailTessellation) return "Screen Space";
        return "Off";
    }

    static string FindMediaFile(string media, string name)
    {
        if (File.Exists(name))
        {
            return name;
        }
        return media + "/" + name;
    }

    static string TessFactorText(string label, float value)
    {
        return $"{label} {value:F2}";
    }

    // the hull shader variant: bit 0 DENSITY_BASED_TESSELLATION, 1 DISTANCE_ADAPTIVE_TESSELLATION, 2 SCREEN_SPACE_ADAPTIVE_TESSELLATION, 3 FRUSTUM_CULLING_OPTIMIZATION
    static int GetShaderSwitches()
    {
        int switches = 0;

        if (g_bDensityBasedDetailTessellation)
        {
            switches |= 0x1;
        }
        if (g_bDistanceAdaptiveDetailTessellation)
        {
            switches |= 0x2;
        }
        if (g_bScreenSpaceAdaptiveDetailTessellation)
        {
            switches |= 0x4;
        }
        if (g_bUseFrustumCullingOptimization)
        {
            switches |= 0x8;
        }
        return switches;
    }

    static void TangentSpaceVertexLayout()
    {
        ZP.zp_pipeline_vertex_buffer(0, TANGENTSPACEVERTEX_FLOATS * 4, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT2, 12, 0);
        ZP.zp_pipeline_attribute(2, ZP.ZP_VERTEX_FLOAT3, 20, 0);
        ZP.zp_pipeline_attribute(3, ZP.ZP_VERTEX_FLOAT3, 32, 0);
        ZP.zp_pipeline_attribute(4, ZP.ZP_VERTEX_FLOAT3, 44, 0);
    }

    static int MakePipeline(int method, bool bWireframe, int switches)
    {
        int vertexShader = g_pNoTessellationVS;
        int pixelShader = g_pBumpMapPS;
        if (method == TESSELLATIONMETHOD_DISABLED_POM)
        {
            vertexShader = g_pPOMVS;
            pixelShader = g_pPOMPS;
        }
        else if (method == TESSELLATIONMETHOD_DETAIL_TESSELLATION)
        {
            vertexShader = g_pDetailTessellationVS;
        }
        ZP.zp_pipeline_begin(vertexShader, pixelShader);
        if (method == TESSELLATIONMETHOD_DETAIL_TESSELLATION)
        {
            ZP.zp_pipeline_tessellation(g_pDetailTessellationHS, g_pDetailTessellationDS, 3);
            for (int i = 0; i < 4; i++)
            {
                ZP.zp_pipeline_specialization_int(i, (switches >> i) & 1);
            }
        }
        TangentSpaceVertexLayout();
        ZP.zp_pipeline_topology(method == TESSELLATIONMETHOD_DETAIL_TESSELLATION ? ZP.ZP_TOPOLOGY_PATCHES : ZP.ZP_TOPOLOGY_TRIANGLES);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, bWireframe);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS_EQUAL);
        SrgbTarget.PipelineTargets();
        return ZP.zp_pipeline_make("DetailTessellation11");
    }

    static int MakeLightPipeline()
    {
        ZP.zp_pipeline_begin(g_pParticleVS, g_pParticlePS);
        ZP.zp_pipeline_geometry(g_pParticleGS);
        ZP.zp_pipeline_vertex_buffer(0, 12, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_POINTS);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS_EQUAL);
        ZP.zp_pipeline_blend(0, true, ZP.ZP_BLEND_ONE, ZP.ZP_BLEND_ONE, ZP.ZP_BLEND_OP_ADD, ZP.ZP_BLEND_ZERO, ZP.ZP_BLEND_ZERO, ZP.ZP_BLEND_OP_ADD, ZP.ZP_COLOR_ALL);
        SrgbTarget.PipelineTargets();
        return ZP.zp_pipeline_make("DetailTessellation11 light");
    }

    static int GetPipeline(int method, bool bWireframe, int switches)
    {
        int key = method | (bWireframe ? 4 : 0) | ((method == TESSELLATIONMETHOD_DETAIL_TESSELLATION ? switches : 0) << 3);
        if (g_Pipelines.ContainsKey(key))
        {
            return g_Pipelines[key];
        }
        int pipeline = MakePipeline(method, bWireframe, switches);
        g_Pipelines[key] = pipeline;
        return pipeline;
    }

    static int GetLightPipeline()
    {
        if (g_Pipelines.ContainsKey(LIGHT_PIPELINE_KEY))
        {
            return g_Pipelines[LIGHT_PIPELINE_KEY];
        }
        int pipeline = MakeLightPipeline();
        g_Pipelines[LIGHT_PIPELINE_KEY] = pipeline;
        return pipeline;
    }

    // NormalizePlane l.2412
    static void NormalizePlane(float[] pPlaneEquation, int at)
    {
        float mag;

        mag = MathF.Sqrt(pPlaneEquation[at] * pPlaneEquation[at] +
                         pPlaneEquation[at + 1] * pPlaneEquation[at + 1] +
                         pPlaneEquation[at + 2] * pPlaneEquation[at + 2]);

        pPlaneEquation[at] = pPlaneEquation[at] / mag;
        pPlaneEquation[at + 1] = pPlaneEquation[at + 1] / mag;
        pPlaneEquation[at + 2] = pPlaneEquation[at + 2] / mag;
        pPlaneEquation[at + 3] = pPlaneEquation[at + 3] / mag;
    }

    // ExtractPlanesFromFrustum l.2430: pMatrix->_ij is pMatrix[(i - 1) * 4 + (j - 1)]
    static void ExtractPlanesFromFrustum(float[] pPlaneEquation, float[] pMatrix)
    {
        pPlaneEquation[0] = pMatrix[3] + pMatrix[0];
        pPlaneEquation[1] = pMatrix[7] + pMatrix[4];
        pPlaneEquation[2] = pMatrix[11] + pMatrix[8];
        pPlaneEquation[3] = pMatrix[15] + pMatrix[12];

        pPlaneEquation[4] = pMatrix[3] - pMatrix[0];
        pPlaneEquation[5] = pMatrix[7] - pMatrix[4];
        pPlaneEquation[6] = pMatrix[11] - pMatrix[8];
        pPlaneEquation[7] = pMatrix[15] - pMatrix[12];

        pPlaneEquation[8] = pMatrix[3] - pMatrix[1];
        pPlaneEquation[9] = pMatrix[7] - pMatrix[5];
        pPlaneEquation[10] = pMatrix[11] - pMatrix[9];
        pPlaneEquation[11] = pMatrix[15] - pMatrix[13];

        pPlaneEquation[12] = pMatrix[3] + pMatrix[1];
        pPlaneEquation[13] = pMatrix[7] + pMatrix[5];
        pPlaneEquation[14] = pMatrix[11] + pMatrix[9];
        pPlaneEquation[15] = pMatrix[15] + pMatrix[13];

        pPlaneEquation[16] = pMatrix[2];
        pPlaneEquation[17] = pMatrix[6];
        pPlaneEquation[18] = pMatrix[10];
        pPlaneEquation[19] = pMatrix[14];

        pPlaneEquation[20] = pMatrix[3] - pMatrix[2];
        pPlaneEquation[21] = pMatrix[7] - pMatrix[6];
        pPlaneEquation[22] = pMatrix[11] - pMatrix[10];
        pPlaneEquation[23] = pMatrix[15] - pMatrix[14];

        NormalizePlane(pPlaneEquation, 0);
        NormalizePlane(pPlaneEquation, 4);
        NormalizePlane(pPlaneEquation, 8);
        NormalizePlane(pPlaneEquation, 12);
        NormalizePlane(pPlaneEquation, 16);
        NormalizePlane(pPlaneEquation, 20);
    }

    // FillGrid_Indexed_WithTangentSpace (Grid_Creation11.cpp l.616): the vertices are TANGENTSPACEVERTEX (x y z u v nx ny nz bx by bz tx ty tz)
    static void FillGrid_Indexed_WithTangentSpace(uint dwWidth, uint dwLength, float fGridSizeX, float fGridSizeZ)
    {
        uint nNumVertex = (dwWidth + 1) * (dwLength + 1);
        uint nNumIndex = 3 * 2 * dwWidth * dwLength;
        float fStepX = fGridSizeX / dwWidth;
        float fStepZ = fGridSizeZ / dwLength;

        g_GridVertices = new float[nNumVertex * TANGENTSPACEVERTEX_FLOATS];
        int at = 0;

        for (uint i = 0; i <= dwLength; ++i)
        {
            for (uint j = 0; j <= dwWidth; ++j)
            {
                g_GridVertices[at + 0] = -fGridSizeX / 2.0f + j * fStepX;
                g_GridVertices[at + 1] = 0.0f;
                g_GridVertices[at + 2] = fGridSizeZ / 2.0f - i * fStepZ;
                g_GridVertices[at + 3] = 0.0f + ((float)j / dwWidth);
                g_GridVertices[at + 4] = 0.0f + ((float)i / dwLength);

                g_GridVertices[at + 5] = 0.0f;
                g_GridVertices[at + 6] = 1.0f;
                g_GridVertices[at + 7] = 0.0f;
                g_GridVertices[at + 8] = 0.0f;
                g_GridVertices[at + 9] = 0.0f;
                g_GridVertices[at + 10] = -1.0f;
                g_GridVertices[at + 11] = 1.0f;
                g_GridVertices[at + 12] = 0.0f;
                g_GridVertices[at + 13] = 0.0f;
                at += TANGENTSPACEVERTEX_FLOATS;
            }
        }

        g_GridIndices = new ushort[nNumIndex];
        int index = 0;

        for (uint i = 0; i < dwLength; ++i)
        {
            for (uint j = 0; j < dwWidth; ++j)
            {
                g_GridIndices[index++] = (ushort)(i * (dwWidth + 1) + j);
                g_GridIndices[index++] = (ushort)(i * (dwWidth + 1) + j + 1);
                g_GridIndices[index++] = (ushort)((i + 1) * (dwWidth + 1) + j);

                g_GridIndices[index++] = (ushort)((i + 1) * (dwWidth + 1) + j);
                g_GridIndices[index++] = (ushort)(i * (dwWidth + 1) + j + 1);
                g_GridIndices[index++] = (ushort)((i + 1) * (dwWidth + 1) + j + 1);
            }
        }

        g_pGridTangentSpaceVB = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, g_GridVertices.Length * 4);
        g_pGridTangentSpaceIB = ZP.zp_buffer_create(ZP.ZP_BUFFER_INDEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, g_GridIndices.Length * 2);
        if (g_pGridTangentSpaceVB != 0 && g_pGridTangentSpaceIB != 0)
        {
            ZP.zp_buffer_update_f32(g_pGridTangentSpaceVB, 0, g_GridVertices, g_GridVertices.Length);
            ZP.zp_buffer_update_u16(g_pGridTangentSpaceIB, 0, g_GridIndices, g_GridIndices.Length);
        }
    }

    // CreateDensityMapFromHeightMap l.1902: the height is the alpha of the normal and height map, and the density map is kept as the first byte of every pixel (the
    // one that GetMaximumDensityAlongEdge reads, rgbBlue); the other mip levels, the GPU copy and the file that the original saves are not needed
    static byte[] CreateDensityMapFromHeightMap(byte[] pHeightMap, int width, int height, float fDensityScale, float fMeaningfulDifference)
    {
        byte[] pDensityMap = new byte[width * height];

        for (int j = 0; j <= height - 1; ++j)
        {
            for (int i = 0; i <= width - 1; ++i)
            {
                if ((j == 0) ||
                    (i == 0) ||
                    (j == (height - 1)) ||
                    (i == (width - 1)))
                {
                    pDensityMap[j * width + i] = 1;
                    continue;
                }

                float fCurrentPixelHeight = (pHeightMap[(j * width + i) * 4 + 3] / 255.0f);
                float fCurrentPixelLeftHeight = (pHeightMap[(j * width + (i - 1)) * 4 + 3] / 255.0f);
                float fCurrentPixelRightHeight = (pHeightMap[(j * width + (i + 1)) * 4 + 3] / 255.0f);
                float fCurrentPixelTopHeight = (pHeightMap[((j - 1) * width + i) * 4 + 3] / 255.0f);
                float fCurrentPixelBottomHeight = (pHeightMap[((j + 1) * width + i) * 4 + 3] / 255.0f);
                float fCurrentPixelTopRightHeight = (pHeightMap[((j - 1) * width + (i + 1)) * 4 + 3] / 255.0f);
                float fCurrentPixelBottomRightHeight = (pHeightMap[((j + 1) * width + (i + 1)) * 4 + 3] / 255.0f);
                float fCurrentPixelTopLeftHeight = (pHeightMap[((j - 1) * width + (i - 1)) * 4 + 3] / 255.0f);
                float fCurrentPixelBottomLeftHeight = (pHeightMap[((j + 1) * width + (i - 1)) * 4 + 3] / 255.0f);

                float fDensity = 0.0f;
                float fHorizontalVariation = MathF.Abs((fCurrentPixelRightHeight - fCurrentPixelHeight) -
                                                       (fCurrentPixelHeight - fCurrentPixelLeftHeight));
                float fVerticalVariation = MathF.Abs((fCurrentPixelBottomHeight - fCurrentPixelHeight) -
                                                     (fCurrentPixelHeight - fCurrentPixelTopHeight));
                float fFirstDiagonalVariation = MathF.Abs((fCurrentPixelTopRightHeight - fCurrentPixelHeight) -
                                                          (fCurrentPixelHeight - fCurrentPixelBottomLeftHeight));
                float fSecondDiagonalVariation = MathF.Abs((fCurrentPixelBottomRightHeight - fCurrentPixelHeight) -
                                                           (fCurrentPixelHeight - fCurrentPixelTopLeftHeight));
                if (fHorizontalVariation >= fMeaningfulDifference) fDensity += 0.293f * fHorizontalVariation;
                if (fVerticalVariation >= fMeaningfulDifference) fDensity += 0.293f * fVerticalVariation;
                if (fFirstDiagonalVariation >= fMeaningfulDifference) fDensity += 0.207f * fFirstDiagonalVariation;
                if (fSecondDiagonalVariation >= fMeaningfulDifference) fDensity += 0.207f * fSecondDiagonalVariation;

                fDensity *= fDensityScale;

                fDensity = MathF.Max(MathF.Min(fDensity, 1.0f), 1.0f / 255.0f);

                pDensityMap[j * width + i] = (byte)(int)(fDensity * 255.0f);
            }
        }

        return pDensityMap;
    }

    static int FROUND(float x)
    {
        return (int)((double)x + 0.5);
    }

    // GetMaximumDensityAlongEdge l.2059
    static float GetMaximumDensityAlongEdge(byte[] pTexture2D, int dwWidth, int dwHeight, float fTexcoord0x, float fTexcoord0y, float fTexcoord1x, float fTexcoord1y)
    {
        int nU0 = FROUND(fTexcoord0x * (dwWidth - 1));
        int nV0 = FROUND(fTexcoord0y * (dwHeight - 1));
        int nU1 = FROUND(fTexcoord1x * (dwWidth - 1));
        int nV1 = FROUND(fTexcoord1y * (dwHeight - 1));

        nU0 = nU0 % dwWidth;
        nV0 = nV0 % dwHeight;
        nU1 = nU1 % dwWidth;
        nV1 = nV1 % dwHeight;

        int nNumTexelsOnEdge = Math.Max(Math.Abs(nU1 - nU0), Math.Abs(nV1 - nV0)) + 1;

        float fU, fV;
        float fMaxDensity = 0.0f;
        for (int i = 0; i < nNumTexelsOnEdge; ++i)
        {
            float fA = ((float)i) / (nNumTexelsOnEdge - 1);
            fU = (float)nU0 * (1.0f - fA) + (float)nU1 * fA;
            fV = (float)nV0 * (1.0f - fA) + (float)nV1 * fA;

            int nCurrentU = FROUND(fU);
            int nCurrentV = FROUND(fV);

            fMaxDensity = MathF.Max(fMaxDensity, pTexture2D[nCurrentV * dwWidth + nCurrentU] / 255.0f);
        }

        return fMaxDensity;
    }

    // CreateEdgeDensityVertexStream l.2104: the vertices and indices are the CPU arrays that FillGrid_Indexed_WithTangentSpace made (the original copies the buffers to
    // staging buffers and maps them), and the result is a storage buffer that the hull shader reads where the original has a Buffer<float4>
    static int CreateEdgeDensityVertexStream(byte[] pDensityMap, int width, int height, float fBaseTextureRepeat)
    {
        uint dwNumIndices = 3 * 2 * g_dwGridTessellation * g_dwGridTessellation;
        uint dwNumTriangles = dwNumIndices / 3;

        float[] pEdgeDensityBuffer = new float[dwNumTriangles * 4];

        for (uint i = 0; i < dwNumTriangles; ++i)
        {
            uint wIndex0 = g_GridIndices[3 * i + 0];
            uint wIndex1 = g_GridIndices[3 * i + 1];
            uint wIndex2 = g_GridIndices[3 * i + 2];

            float vTexcoord0x = g_GridVertices[wIndex0 * TANGENTSPACEVERTEX_FLOATS + 3];
            float vTexcoord0y = g_GridVertices[wIndex0 * TANGENTSPACEVERTEX_FLOATS + 4];
            float vTexcoord1x = g_GridVertices[wIndex1 * TANGENTSPACEVERTEX_FLOATS + 3];
            float vTexcoord1y = g_GridVertices[wIndex1 * TANGENTSPACEVERTEX_FLOATS + 4];
            float vTexcoord2x = g_GridVertices[wIndex2 * TANGENTSPACEVERTEX_FLOATS + 3];
            float vTexcoord2y = g_GridVertices[wIndex2 * TANGENTSPACEVERTEX_FLOATS + 4];

            vTexcoord0x *= fBaseTextureRepeat;
            vTexcoord0y *= fBaseTextureRepeat;
            vTexcoord1x *= fBaseTextureRepeat;
            vTexcoord1y *= fBaseTextureRepeat;
            vTexcoord2x *= fBaseTextureRepeat;
            vTexcoord2y *= fBaseTextureRepeat;

            float fEdgeDensity0 = GetMaximumDensityAlongEdge(pDensityMap, width, height, vTexcoord0x, vTexcoord0y, vTexcoord1x, vTexcoord1y);
            float fEdgeDensity1 = GetMaximumDensityAlongEdge(pDensityMap, width, height, vTexcoord1x, vTexcoord1y, vTexcoord2x, vTexcoord2y);
            float fEdgeDensity2 = GetMaximumDensityAlongEdge(pDensityMap, width, height, vTexcoord2x, vTexcoord2y, vTexcoord0x, vTexcoord0y);

            pEdgeDensityBuffer[i * 4 + 0] = fEdgeDensity0;
            pEdgeDensityBuffer[i * 4 + 1] = fEdgeDensity1;
            pEdgeDensityBuffer[i * 4 + 2] = fEdgeDensity2;
            pEdgeDensityBuffer[i * 4 + 3] = MathF.Max(MathF.Max(fEdgeDensity0, fEdgeDensity1), fEdgeDensity2);
        }

        int buffer = ZP.zp_buffer_create(ZP.ZP_BUFFER_STORAGE, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, (int)dwNumTriangles * 16);
        if (buffer != 0)
        {
            ZP.zp_buffer_update_f32(buffer, 0, pEdgeDensityBuffer, pEdgeDensityBuffer.Length);
        }
        return buffer;
    }

    // the stand-in for D3DX11CreateShaderResourceViewFromFile: RGBA8 pixels of a .jpg, .bmp, .tga or an uncompressed 32-bit .dds, first row at the top
    static RgbaImage LoadImage(string path)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine("DetailTessellation11: cannot read " + path);
            return null;
        }
        string lower = path.ToLower();
        if (lower.EndsWith(".jpg") || lower.EndsWith(".jpeg"))
        {
            JpegImage jpeg = Jpeg.Load(path);
            if (jpeg == null)
            {
                return null;
            }
            RgbaImage image = new RgbaImage();
            image.Width = jpeg.Width;
            image.Height = jpeg.Height;
            image.Rgba = jpeg.Rgba;
            return image;
        }
        if (lower.EndsWith(".bmp"))
        {
            return Bmp.Load(path);
        }
        if (lower.EndsWith(".tga"))
        {
            return Tga.Load(path);
        }
        if (lower.EndsWith(".dds"))
        {
            return ReadDds(path);
        }
        Console.WriteLine("DetailTessellation11: " + path + " is not a .jpg, .bmp, .tga or .dds file");
        return null;
    }

    static int Read32(byte[] data, int at)
    {
        return data[at] | (data[at + 1] << 8) | (data[at + 2] << 16) | (data[at + 3] << 24);
    }

    static RgbaImage ReadDds(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data == null || data.Length < 128 || Read32(data, 0) != 0x20534444 || Read32(data, 4) != 124)
        {
            Console.WriteLine("DetailTessellation11: " + path + " is not a DDS file");
            return null;
        }
        int height = Read32(data, 12);
        int width = Read32(data, 16);
        int pixelFlags = Read32(data, 80);
        int bitCount = Read32(data, 88);
        int redMask = Read32(data, 92);
        int greenMask = Read32(data, 96);
        int blueMask = Read32(data, 100);
        int alphaMask = Read32(data, 104);
        bool bgr = redMask == 0xff0000 && blueMask == 0xff;
        bool rgb = redMask == 0xff && blueMask == 0xff0000;
        if ((pixelFlags & 64) == 0 || bitCount != 32 || greenMask != 0xff00 || alphaMask != -16777216 || (!bgr && !rgb))
        {
            Console.WriteLine("DetailTessellation11: " + path + " is not an uncompressed 32-bit file with alpha");
            return null;
        }
        int size = width * height * 4;
        if (128 + size > data.Length)
        {
            Console.WriteLine("DetailTessellation11: " + path + " is cut short");
            return null;
        }
        RgbaImage image = new RgbaImage();
        image.Width = width;
        image.Height = height;
        image.Rgba = new byte[size];
        Array.Copy(data, 128, image.Rgba, 0, size);
        if (bgr)
        {
            for (int i = 0; i < size; i += 4)
            {
                byte blue = image.Rgba[i];
                image.Rgba[i] = image.Rgba[i + 2];
                image.Rgba[i + 2] = blue;
            }
        }
        return image;
    }

    // OnD3D11CreateDevice l.1011: the textures, the density maps and the edge density streams
    // D3DX11 gives these textures a whole mip chain; building it here with a box filter gives every backend the same levels
    static int CreateMippedTexture(RgbaImage image)
    {
        int levels = 1;
        for (int size = Math.Max(image.Width, image.Height); size > 1; size >>= 1) levels++;
        int texture = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_RGBA8, image.Width, image.Height, 1, levels, 1, ZP.ZP_TEXTURE_SAMPLED);
        byte[] src = image.Rgba;
        int w = image.Width;
        int h = image.Height;
        for (int level = 0; level < levels; level++)
        {
            ZP.zp_texture_update(texture, level, 0, src, w * h * 4);
            int nw = Math.Max(w >> 1, 1);
            int nh = Math.Max(h >> 1, 1);
            byte[] dst = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
            {
                for (int x = 0; x < nw; x++)
                {
                    int x0 = Math.Min(x * 2, w - 1);
                    int x1 = Math.Min(x * 2 + 1, w - 1);
                    int y0 = Math.Min(y * 2, h - 1);
                    int y1 = Math.Min(y * 2 + 1, h - 1);
                    for (int c = 0; c < 4; c++)
                    {
                        int sum = src[(y0 * w + x0) * 4 + c] + src[(y0 * w + x1) * 4 + c] + src[(y1 * w + x0) * 4 + c] + src[(y1 * w + x1) * 4 + c];
                        dst[(y * nw + x) * 4 + c] = (byte)((sum + 2) / 4);
                    }
                }
            }
            src = dst;
            w = nw;
            h = nh;
        }
        return texture;
    }

    static bool LoadTextures(string media)
    {
        g_dwNumTextures = NUM_TEXTURES;

        if ((DetailTessellationTextures[NUM_TEXTURES].DiffuseMap.Length != 0) &&
            (DetailTessellationTextures[NUM_TEXTURES].NormalHeightMap.Length != 0))
        {
            g_dwNumTextures += 1;
        }

        for (int i = 0; i < g_dwNumTextures; ++i)
        {
            RgbaImage baseImage = LoadImage(FindMediaFile(media, DetailTessellationTextures[i].DiffuseMap));
            if (baseImage == null)
            {
                return false;
            }
            g_pDetailTessellationBaseTextureRV[i] = CreateMippedTexture(baseImage);

            RgbaImage heightImage = LoadImage(FindMediaFile(media, DetailTessellationTextures[i].NormalHeightMap));
            if (heightImage == null)
            {
                return false;
            }
            g_pDetailTessellationHeightTextureRV[i] = CreateMippedTexture(heightImage);
            if (g_pDetailTessellationBaseTextureRV[i] == 0 || g_pDetailTessellationHeightTextureRV[i] == 0)
            {
                return false;
            }

            byte[] pDensityMap = CreateDensityMapFromHeightMap(heightImage.Rgba, heightImage.Width, heightImage.Height, DetailTessellationTextures[i].fDensityScale,
                                                               DetailTessellationTextures[i].fMeaningfulDifference);

            g_pGridDensityVB[i] = CreateEdgeDensityVertexStream(pDensityMap, heightImage.Width, heightImage.Height, DetailTessellationTextures[i].fBaseTextureRepeat);
            if (g_pGridDensityVB[i] == 0)
            {
                return false;
            }
        }

        g_pLightTextureRV = Dds.LoadWithMips(media + "/Textures/Particle.dds");
        return g_pLightTextureRV != 0;
    }

    static void ResetLight()
    {
        g_LightPosition = new float[] { 100.0f, 30.0f, -50.0f, 1.0f };
        float[] vLightDirection = DxMath.XMVector3Normalize(DxMath.XMVectorSet(-g_LightPosition[0], -g_LightPosition[1], -g_LightPosition[2], 0.0f));
        g_LightControl.SetLightDirection(vLightDirection);
    }

    // OnGUIEvent l.782
    static void OnGUIEvent(int nControlID)
    {
        if (nControlID == IDC_RADIOBUTTON_DISABLED)
        {
            g_nTessellationMethod = TESSELLATIONMETHOD_DISABLED;
            g_bDetailControlsEnabled = false;
            g_bDesiredTriangleSizeEnabled = false;
            g_bTessFactorsEnabled = false;
            Say("Method: " + MethodName(g_nTessellationMethod));
        }
        else if (nControlID == IDC_RADIOBUTTON_POM)
        {
            g_nTessellationMethod = TESSELLATIONMETHOD_DISABLED_POM;
            g_bDetailControlsEnabled = false;
            g_bDesiredTriangleSizeEnabled = false;
            g_bTessFactorsEnabled = false;
            Say("Method: " + MethodName(g_nTessellationMethod));
        }
        else if (nControlID == IDC_RADIOBUTTON_DETAILTESSELLATION)
        {
            g_nTessellationMethod = TESSELLATIONMETHOD_DETAIL_TESSELLATION;
            g_bDetailControlsEnabled = true;
            g_bDesiredTriangleSizeEnabled = true;
            g_bTessFactorsEnabled = true;
            Say("Method: " + MethodName(g_nTessellationMethod));
        }
        else if (nControlID == IDC_COMBOBOX_TEXTURE)
        {
            g_nCurrentTexture = g_TextureCombo.Selected;
            Say("Texture: " + DetailTessellationTextures[g_nCurrentTexture].DisplayName);
        }
        else if (nControlID == IDC_CHECKBOX_WIREFRAME)
        {
            g_bEnableWireFrame = g_WireframeCheck.Checked;
            Say("Wireframe: " + OnOff(g_bEnableWireFrame));
        }
        else if (nControlID == IDC_CHECKBOX_DISPLACEMENT)
        {
            g_bDisplacementEnabled = g_DisplacementCheck.Checked;
            Say("Displacement: " + OnOff(g_bDisplacementEnabled));
        }
        else if (nControlID == IDC_CHECKBOX_DENSITYBASED)
        {
            g_bDensityBasedDetailTessellation = g_DensityBasedCheck.Checked;
            Say("Density-based: " + OnOff(g_bDensityBasedDetailTessellation));
        }
        else if (nControlID == IDC_RADIOBUTTON_ADAPTIVESCHEME_OFF)
        {
            g_bDistanceAdaptiveDetailTessellation = false;
            g_bScreenSpaceAdaptiveDetailTessellation = false;
            g_bDesiredTriangleSizeEnabled = false;
            g_bTessFactorsEnabled = true;
            Say("Adaptive scheme: " + SchemeName());
        }
        else if (nControlID == IDC_RADIOBUTTON_ADAPTIVESCHEME_DISTANCE)
        {
            g_bDistanceAdaptiveDetailTessellation = true;
            g_bScreenSpaceAdaptiveDetailTessellation = !g_bDistanceAdaptiveDetailTessellation;
            g_bDesiredTriangleSizeEnabled = !g_bDistanceAdaptiveDetailTessellation;
            g_bTessFactorsEnabled = g_bDistanceAdaptiveDetailTessellation;
            Say("Adaptive scheme: " + SchemeName());
        }
        else if (nControlID == IDC_RADIOBUTTON_ADAPTIVESCHEME_SCREENSPACE)
        {
            g_bScreenSpaceAdaptiveDetailTessellation = true;
            g_bDistanceAdaptiveDetailTessellation = !g_bScreenSpaceAdaptiveDetailTessellation;
            g_bDesiredTriangleSizeEnabled = g_bScreenSpaceAdaptiveDetailTessellation;
            g_bTessFactorsEnabled = !g_bScreenSpaceAdaptiveDetailTessellation;
            Say("Adaptive scheme: " + SchemeName());
        }
        else if (nControlID == IDC_SLIDER_DESIRED_TRIANGLE_SIZE)
        {
            g_fDesiredTriangleSize = g_DesiredTriangleSizeSlider.Value / 10.0f;
            Say("Desired Triangle Size " + (int)g_fDesiredTriangleSize);
        }
        else if (nControlID == IDC_CHECKBOX_FRUSTUMCULLING)
        {
            g_bUseFrustumCullingOptimization = g_FrustumCullingCheck.Checked;
            Say("Frustum Culling: " + OnOff(g_bUseFrustumCullingOptimization));
        }
        else if (nControlID == IDC_SLIDER_TESS_FACTOR_EDGES)
        {
            g_fTessellationFactorEdges = g_TessFactorEdgesSlider.Value / 10.0f;
            Say(TessFactorText("Tess. Factor (edges)", g_fTessellationFactorEdges));
            if (g_LinkTessFactorsCheck.Checked)
            {
                g_fTessellationFactorInside = g_fTessellationFactorEdges;
                g_TessFactorInsideSlider.Value = (int)(g_fTessellationFactorInside * 10.0f);
                Say(TessFactorText("Tess. Factor (inside)", g_fTessellationFactorInside));
            }
        }
        else if (nControlID == IDC_SLIDER_TESS_FACTOR_INSIDE)
        {
            g_fTessellationFactorInside = g_TessFactorInsideSlider.Value / 10.0f;
            Say(TessFactorText("Tess. Factor (inside)", g_fTessellationFactorInside));
            if (g_LinkTessFactorsCheck.Checked)
            {
                g_fTessellationFactorEdges = g_fTessellationFactorInside;
                g_TessFactorEdgesSlider.Value = (int)(g_fTessellationFactorEdges * 10.0f);
                Say(TessFactorText("Tess. Factor (edges)", g_fTessellationFactorEdges));
            }
        }
        else if (nControlID == IDC_CHECKBOX_LINK_TESS_FACTORS)
        {
            Say("Link Tess. Factors: " + OnOff(g_LinkTessFactorsCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_ROTATING_CAMERA)
        {
            g_bAnimatedCamera = g_RotatingCameraCheck.Checked;
            Say("Rotating Camera: " + OnOff(g_bAnimatedCamera));
        }
    }

    static int Step(int key)
    {
        if (Keys.Down(key))
        {
            return ZP.zp_key_down(Keys.KEY_LEFT_SHIFT) ? -1 : 1;
        }
        return 0;
    }

    static bool Adjust(Slider slider, int step)
    {
        if (step == 0)
        {
            return false;
        }
        int value = Math.Max(slider.Min, Math.Min(slider.Max, slider.Value + step));
        if (value == slider.Value)
        {
            return false;
        }
        slider.Value = value;
        return true;
    }

    static bool Hotkey(int key)
    {
        return ZP.zp_key_released(key);
    }

    static void HandleControls()
    {
        if (Hotkey(Keys.KEY_1))
        {
            OnGUIEvent(IDC_RADIOBUTTON_DISABLED);
        }
        if (Hotkey(Keys.KEY_2))
        {
            OnGUIEvent(IDC_RADIOBUTTON_POM);
        }
        if (Hotkey(Keys.KEY_3))
        {
            OnGUIEvent(IDC_RADIOBUTTON_DETAILTESSELLATION);
        }
        if (g_TextureCombo.HandleKeyboard())
        {
            OnGUIEvent(IDC_COMBOBOX_TEXTURE);
        }
        if (ZP.zp_caps_wireframe() && g_WireframeCheck.HandleKeyboardKey(Keys.KEY_F))
        {
            OnGUIEvent(IDC_CHECKBOX_WIREFRAME);
        }
        if (g_bDetailControlsEnabled && g_DisplacementCheck.HandleKeyboardKey(Keys.KEY_M))
        {
            OnGUIEvent(IDC_CHECKBOX_DISPLACEMENT);
        }
        if (g_bDetailControlsEnabled && Hotkey(Keys.KEY_O))
        {
            OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_OFF);
        }
        if (g_bDetailControlsEnabled && Hotkey(Keys.KEY_I))
        {
            OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_DISTANCE);
        }
        if (g_bDetailControlsEnabled && Hotkey(Keys.KEY_R))
        {
            OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_SCREENSPACE);
        }
        if (g_bDesiredTriangleSizeEnabled && Adjust(g_DesiredTriangleSizeSlider, Step(Keys.KEY_4)))
        {
            OnGUIEvent(IDC_SLIDER_DESIRED_TRIANGLE_SIZE);
        }
        if (g_bDetailControlsEnabled && g_DensityBasedCheck.HandleKeyboardKey(Keys.KEY_N))
        {
            OnGUIEvent(IDC_CHECKBOX_DENSITYBASED);
        }
        if (g_bDetailControlsEnabled && g_FrustumCullingCheck.HandleKeyboardKey(Keys.KEY_U))
        {
            OnGUIEvent(IDC_CHECKBOX_FRUSTUMCULLING);
        }
        if (g_bTessFactorsEnabled && Adjust(g_TessFactorEdgesSlider, Step(Keys.KEY_5)))
        {
            OnGUIEvent(IDC_SLIDER_TESS_FACTOR_EDGES);
        }
        if (g_bTessFactorsEnabled && Adjust(g_TessFactorInsideSlider, Step(Keys.KEY_6)))
        {
            OnGUIEvent(IDC_SLIDER_TESS_FACTOR_INSIDE);
        }
        if (g_bTessFactorsEnabled && g_LinkTessFactorsCheck.HandleKeyboardKey(Keys.KEY_L))
        {
            OnGUIEvent(IDC_CHECKBOX_LINK_TESS_FACTORS);
        }
        if (g_RotatingCameraCheck.HandleKeyboardKey(Keys.KEY_C))
        {
            OnGUIEvent(IDC_CHECKBOX_ROTATING_CAMERA);
        }
        if (Hotkey(Keys.KEY_ENTER))
        {
            g_Camera.SetViewParams(g_vecEye, g_vecAt);
            ResetLight();
        }
    }

    static int SliderFromArgument(float value, float scale, int min, int max)
    {
        return Math.Max(min, Math.Min(max, (int)(value * scale)));
    }

    static void Release()
    {
        foreach (KeyValuePair<int, int> entry in g_Pipelines)
        {
            if (entry.Value != 0)
            {
                ZP.zp_pipeline_destroy(entry.Value);
            }
        }
        g_Pipelines.Clear();
        if (g_pLightTextureRV != 0) ZP.zp_texture_destroy(g_pLightTextureRV);
        for (int i = 0; i < g_dwNumTextures; ++i)
        {
            if (g_pGridDensityVB[i] != 0) ZP.zp_buffer_destroy(g_pGridDensityVB[i]);
            if (g_pDetailTessellationHeightTextureRV[i] != 0) ZP.zp_texture_destroy(g_pDetailTessellationHeightTextureRV[i]);
            if (g_pDetailTessellationBaseTextureRV[i] != 0) ZP.zp_texture_destroy(g_pDetailTessellationBaseTextureRV[i]);
        }
        if (g_pParticleVB != 0) ZP.zp_buffer_destroy(g_pParticleVB);
        if (g_pGridTangentSpaceIB != 0) ZP.zp_buffer_destroy(g_pGridTangentSpaceIB);
        if (g_pGridTangentSpaceVB != 0) ZP.zp_buffer_destroy(g_pGridTangentSpaceVB);
        if (g_pMaterialCB != 0) ZP.zp_buffer_destroy(g_pMaterialCB);
        if (g_pMainCB != 0) ZP.zp_buffer_destroy(g_pMainCB);
        if (g_pSamplerStateLinear != 0) ZP.zp_sampler_destroy(g_pSamplerStateLinear);
        if (g_pParticlePS != 0) ZP.zp_shader_destroy(g_pParticlePS);
        if (g_pParticleGS != 0) ZP.zp_shader_destroy(g_pParticleGS);
        if (g_pParticleVS != 0) ZP.zp_shader_destroy(g_pParticleVS);
        if (g_pBumpMapPS != 0) ZP.zp_shader_destroy(g_pBumpMapPS);
        if (g_pDetailTessellationDS != 0) ZP.zp_shader_destroy(g_pDetailTessellationDS);
        if (g_pDetailTessellationHS != 0) ZP.zp_shader_destroy(g_pDetailTessellationHS);
        if (g_pDetailTessellationVS != 0) ZP.zp_shader_destroy(g_pDetailTessellationVS);
        if (g_pNoTessellationVS != 0) ZP.zp_shader_destroy(g_pNoTessellationVS);
        if (g_pPOMPS != 0) ZP.zp_shader_destroy(g_pPOMPS);
        if (g_pPOMVS != 0) ZP.zp_shader_destroy(g_pPOMVS);
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        float fixedStep = -1.0f;
        string shot = null;
        int uWidth = 1024;
        int uHeight = 768;
        int textureArg = -1;
        string schemeArg = "";
        bool displacementArg = true;
        bool densityArg = true;
        bool frustumArg = true;
        bool linkArg = true;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "time" && i + 1 < args.Length) fixedStep = float.Parse(args[++i]);
            else if (args[i] == "width" && i + 1 < args.Length) uWidth = int.Parse(args[++i]);
            else if (args[i] == "height" && i + 1 < args.Length) uHeight = int.Parse(args[++i]);
            else if (args[i] == "method" && i + 1 < args.Length)
            {
                string name = args[++i];
                if (name == "disabled") g_nTessellationMethod = TESSELLATIONMETHOD_DISABLED;
                else if (name == "pom") g_nTessellationMethod = TESSELLATIONMETHOD_DISABLED_POM;
                else if (name == "detail") g_nTessellationMethod = TESSELLATIONMETHOD_DETAIL_TESSELLATION;
            }
            else if (args[i] == "grid" && i + 1 < args.Length) g_dwGridTessellation = uint.Parse(args[++i]);
            else if (args[i] == "texture" && i + 1 < args.Length) textureArg = int.Parse(args[++i]);
            else if (args[i] == "wireframe" && i + 1 < args.Length) g_bEnableWireFrame = int.Parse(args[++i]) != 0;
            else if (args[i] == "displacement" && i + 1 < args.Length) displacementArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "scheme" && i + 1 < args.Length) schemeArg = args[++i];
            else if (args[i] == "trianglesize" && i + 1 < args.Length)
            {
                g_DesiredTriangleSizeSlider.Value = SliderFromArgument(float.Parse(args[++i]), 10.0f, g_DesiredTriangleSizeSlider.Min, g_DesiredTriangleSizeSlider.Max);
                g_fDesiredTriangleSize = g_DesiredTriangleSizeSlider.Value / 10.0f;
            }
            else if (args[i] == "density" && i + 1 < args.Length) densityArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "frustumculling" && i + 1 < args.Length) frustumArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "tessedges" && i + 1 < args.Length)
            {
                g_fTessellationFactorEdges = float.Parse(args[++i]);
                g_TessFactorEdgesSlider.Value = SliderFromArgument(g_fTessellationFactorEdges, 10.0f, g_TessFactorEdgesSlider.Min, g_TessFactorEdgesSlider.Max);
            }
            else if (args[i] == "tessinside" && i + 1 < args.Length)
            {
                g_fTessellationFactorInside = float.Parse(args[++i]);
                g_TessFactorInsideSlider.Value = SliderFromArgument(g_fTessellationFactorInside, 10.0f, g_TessFactorInsideSlider.Min, g_TessFactorInsideSlider.Max);
            }
            else if (args[i] == "link" && i + 1 < args.Length) linkArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "framebasedanimation" && i + 1 < args.Length) g_bFrameBasedAnimation = int.Parse(args[++i]) != 0;
            else if (args[i] == "animatedcamera" && i + 1 < args.Length) g_bAnimatedCamera = int.Parse(args[++i]) != 0;
            else if (args[i] == "customdiffuse" && i + 1 < args.Length)
            {
                g_pszCustomTextureDiffuseFilename = args[++i];
                DetailTessellationTextures[NUM_TEXTURES].DiffuseMap = g_pszCustomTextureDiffuseFilename;
            }
            else if (args[i] == "customnormalheight" && i + 1 < args.Length)
            {
                g_pszCustomTextureNormalHeightFilename = args[++i];
                DetailTessellationTextures[NUM_TEXTURES].NormalHeightMap = g_pszCustomTextureNormalHeightFilename;
            }
            else if (args[i] == "customheightscale" && i + 1 < args.Length) DetailTessellationTextures[NUM_TEXTURES].fHeightScale = float.Parse(args[++i]);
            else if (args[i] == "customdensityscale" && i + 1 < args.Length) DetailTessellationTextures[NUM_TEXTURES].fDensityScale = float.Parse(args[++i]);
            else if (args[i] == "custommeaningfuldifference" && i + 1 < args.Length) DetailTessellationTextures[NUM_TEXTURES].fMeaningfulDifference = float.Parse(args[++i]);
            else if (args[i] == "custombasetexturerepeat" && i + 1 < args.Length) DetailTessellationTextures[NUM_TEXTURES].fBaseTextureRepeat = float.Parse(args[++i]);
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
        }
        if (g_dwGridTessellation < 1 || g_dwGridTessellation > 254)
        {
            Console.WriteLine("DetailTessellation11: grid must be 1 to 254, the grid vertices are indexed with 16 bits.");
            return 1;
        }

        // InitApp l.501
        int textureCount = NUM_TEXTURES;
        if (g_pszCustomTextureDiffuseFilename.Length != 0 && g_pszCustomTextureNormalHeightFilename.Length != 0)
        {
            textureCount = NUM_TEXTURES + 1;
            g_nCurrentTexture = NUM_TEXTURES;
        }
        if (textureArg >= 0)
        {
            g_nCurrentTexture = Math.Min(textureCount - 1, textureArg);
        }
        g_TextureCombo = new ComboBox(textureCount, g_nCurrentTexture, Keys.KEY_X);
        g_WireframeCheck.Checked = g_bEnableWireFrame;
        g_DisplacementCheck.Checked = displacementArg;
        g_bDisplacementEnabled = displacementArg;
        g_DensityBasedCheck.Checked = densityArg;
        g_bDensityBasedDetailTessellation = densityArg;
        g_FrustumCullingCheck.Checked = frustumArg;
        g_bUseFrustumCullingOptimization = frustumArg;
        g_LinkTessFactorsCheck.Checked = linkArg;
        g_RotatingCameraCheck.Checked = g_bAnimatedCamera;
        g_bDesiredTriangleSizeEnabled = !g_bDistanceAdaptiveDetailTessellation;
        g_bTessFactorsEnabled = g_bDistanceAdaptiveDetailTessellation;

        g_bSay = false;
        if (schemeArg == "off") OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_OFF);
        else if (schemeArg == "distance") OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_DISTANCE);
        else if (schemeArg == "screenspace") OnGUIEvent(IDC_RADIOBUTTON_ADAPTIVESCHEME_SCREENSPACE);
        g_bSay = true;

        g_Camera = new FirstPersonCamera();
        g_Camera.SetRotateButtons(true, false, false, false);
        g_Camera.SetEnablePositionMovement(true);
        g_Camera.IgnoreNavigationKeys = true;
        g_Camera.SetViewParams(g_vecEye, g_vecAt);
        g_Camera.SetScalers(0.005f, 100.0f);
        ResetLight();
        g_LightControl.SetRadius(GRID_SIZE / 2.0f);

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "DetailTessellation11 v1.14", uWidth, uHeight, false))
        {
            Console.WriteLine("DetailTessellation11: " + Error());
            return 1;
        }

        if (!ZP.zp_caps_tessellation() || ZP.zp_caps_max_patch_control_points() < 3)
        {
            Console.WriteLine("SKIP: DetailTessellation11: this device has no tessellation stages with 3 control points a patch.");
            ZP.zp_close();
            return 0;
        }
        if (!ZP.zp_caps_storage_buffers_in_graphics())
        {
            Console.WriteLine("SKIP: DetailTessellation11: this backend has no storage buffers in the tessellation stages, where the edge density stream is read.");
            ZP.zp_close();
            return 0;
        }
        if (!ZP.zp_caps_geometry_shaders())
        {
            Console.WriteLine("SKIP: DetailTessellation11: this backend has no geometry shader stage in prisma, so the light source sprite cannot be drawn here.");
            ZP.zp_close();
            return 0;
        }
        if (g_bEnableWireFrame && !ZP.zp_caps_wireframe())
        {
            Console.WriteLine("DetailTessellation11: this device has no wireframe fill, so Wireframe stays off.");
            g_bEnableWireFrame = false;
            g_WireframeCheck.Checked = false;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        string media = dir + "/../../media";

        g_pPOMVS = ZP.zp_shader_load(dir + "/shaders/RenderSceneVS.vert.zps");
        g_pPOMPS = ZP.zp_shader_load(dir + "/shaders/RenderScenePS.frag.zps");
        g_pNoTessellationVS = ZP.zp_shader_load(dir + "/shaders/VS_NoTessellation.vert.zps");
        g_pDetailTessellationVS = ZP.zp_shader_load(dir + "/shaders/VS.vert.zps");
        g_pDetailTessellationHS = ZP.zp_shader_load(dir + "/shaders/HS.tesc.zps");
        g_pDetailTessellationDS = ZP.zp_shader_load(dir + "/shaders/DS.tese.zps");
        g_pBumpMapPS = ZP.zp_shader_load(dir + "/shaders/BumpMapPS.frag.zps");
        g_pParticleVS = ZP.zp_shader_load(dir + "/shaders/VSPassThrough.vert.zps");
        g_pParticleGS = ZP.zp_shader_load(dir + "/shaders/GSPointSprite.geom.zps");
        g_pParticlePS = ZP.zp_shader_load(dir + "/shaders/PSConstantColor.frag.zps");
        if (g_pPOMVS == 0 || g_pPOMPS == 0 || g_pNoTessellationVS == 0 || g_pDetailTessellationVS == 0 || g_pDetailTessellationHS == 0 || g_pDetailTessellationDS == 0 ||
            g_pBumpMapPS == 0 || g_pParticleVS == 0 || g_pParticleGS == 0 || g_pParticlePS == 0)
        {
            Console.WriteLine("DetailTessellation11: " + Error());
            Release();
            ZP.zp_close();
            return 1;
        }

        g_pMainCB = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, CB_MAIN_FLOATS * 4);
        g_pMaterialCB = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, CB_MATERIAL_BYTES);
        g_pParticleVB = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 12);
        g_pSamplerStateLinear = ZP.zp_sampler_create(ZP.ZP_FILTER_LINEAR, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, 1.0f, -1);
        if (g_pMainCB == 0 || g_pMaterialCB == 0 || g_pParticleVB == 0 || g_pSamplerStateLinear == 0)
        {
            Console.WriteLine("DetailTessellation11: " + Error());
            Release();
            ZP.zp_close();
            return 1;
        }

        FillGrid_Indexed_WithTangentSpace(g_dwGridTessellation, g_dwGridTessellation, GRID_SIZE, GRID_SIZE);
        if (g_pGridTangentSpaceVB == 0 || g_pGridTangentSpaceIB == 0 || !LoadTextures(media))
        {
            Console.WriteLine("DetailTessellation11: " + Error());
            Release();
            ZP.zp_close();
            return 1;
        }

        SrgbTarget.Samples = ZP.zp_caps_max_samples() >= 4 ? 4 : 1;
        SrgbTarget srgbTarget = new SrgbTarget();
        if (!srgbTarget.Create(dir + "/.."))
        {
            Console.WriteLine("DetailTessellation11: " + Error());
            Release();
            ZP.zp_close();
            return 1;
        }

        int width = ZP.zp_width();
        int height = ZP.zp_height();
        float fAspectRatio = width / (float)height;
        g_Camera.SetProjParams(DxMath.XM_PI / 4, fAspectRatio, 2.0f, 100000.0f);
        g_LightControl.SetWindow(width, height);

        Console.WriteLine("Method: " + MethodName(g_nTessellationMethod));
        Console.WriteLine("Texture: " + DetailTessellationTextures[g_nCurrentTexture].DisplayName);
        Console.WriteLine("Wireframe: " + OnOff(g_bEnableWireFrame));
        Console.WriteLine("Displacement: " + OnOff(g_bDisplacementEnabled));
        Console.WriteLine("Adaptive scheme: " + SchemeName());
        Console.WriteLine("Desired Triangle Size " + (int)g_fDesiredTriangleSize);
        Console.WriteLine("Density-based: " + OnOff(g_bDensityBasedDetailTessellation));
        Console.WriteLine("Frustum Culling: " + OnOff(g_bUseFrustumCullingOptimization));
        Console.WriteLine(TessFactorText("Tess. Factor (edges)", g_fTessellationFactorEdges));
        Console.WriteLine(TessFactorText("Tess. Factor (inside)", g_fTessellationFactorInside));
        Console.WriteLine("Link Tess. Factors: " + OnOff(g_LinkTessFactorsCheck.Checked));
        Console.WriteLine("Rotating Camera: " + OnOff(g_bAnimatedCamera));

        float[] cb = new float[CB_MAIN_FLOATS];
        float[] material = new float[44];
        int[] materialSamples = new int[4];
        float[] lightVertex = new float[3];
        float fTick = 0.0f;
        double lastTime = ZP.zp_time();
        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

            HandleControls();

            double now = ZP.zp_time();
            float fElapsedTime = fixedStep >= 0.0f ? fixedStep : (frames > 0 ? 1.0f / 60.0f : (float)(now - lastTime));
            float fTime = (float)now;
            lastTime = now;

            g_LightControl.Poll();

            // OnFrameMove l.645
            g_Camera.FrameMove(fElapsedTime);

            // OnD3D11FrameRender l.1398
            float[] mProj = g_Camera.GetProjMatrix();

            float[] mView;
            float[] vFrom;
            if (g_bAnimatedCamera)
            {
                float fRPS = 0.1f;
                float fAngleRAD;
                if (g_bFrameBasedAnimation)
                {
                    fTick += 1.0f / 60.0f;
                    fTime = fTick;
                }
                fAngleRAD = (float)(fRPS * fTime * 2.0f * DxMath.XM_PI);
                float fRadius = (3.0f / 4.0f) * GRID_SIZE;
                vFrom = DxMath.XMVectorSet(fRadius * MathF.Cos(fAngleRAD), 80.0f, fRadius * MathF.Sin(fAngleRAD), 0.0f);
                float[] vAt = DxMath.XMVectorSet(0.0f, 0.0f, 0.0f, 0.0f);
                float[] vUp = DxMath.XMVectorSet(0.0f, 1.0f, 0.0f, 0.0f);
                mView = DxMath.XMMatrixLookAtLH(vFrom, vAt, vUp);
            }
            else
            {
                vFrom = g_Camera.GetEyePt();
                mView = g_Camera.GetViewMatrix();
            }

            float[] mWorld = DxMath.XMMatrixIdentity();

            float[] mWorldViewProjection = DxMath.XMMatrixMultiply(DxMath.XMMatrixMultiply(mWorld, mView), mProj);
            float[] mViewProjection = DxMath.XMMatrixMultiply(mView, mProj);
            float[] mInvView = DxMath.XMMatrixInverse(mView);

            ExtractPlanesFromFrustum(g_pWorldSpaceFrustumPlaneEquation, mViewProjection);

            float[] tProj = DxMath.XMMatrixTranspose(mProj);
            float[] tView = DxMath.XMMatrixTranspose(mView);
            float[] tWorld = DxMath.XMMatrixTranspose(mWorld);
            float[] tWorldViewProjection = DxMath.XMMatrixTranspose(mWorldViewProjection);
            float[] tViewProjection = DxMath.XMMatrixTranspose(mViewProjection);
            float[] tInvView = DxMath.XMMatrixTranspose(mInvView);

            float[] vLightDirection = g_LightControl.GetLightDirection();
            g_LightPosition[0] = -(GRID_SIZE / 2.0f) * vLightDirection[0];
            g_LightPosition[1] = -(GRID_SIZE / 2.0f) * vLightDirection[1];
            g_LightPosition[2] = -(GRID_SIZE / 2.0f) * vLightDirection[2];

            // the CONSTANT_BUFFER_STRUCT of l.39
            for (int i = 0; i < 16; i++)
            {
                cb[i] = tWorld[i];
                cb[16 + i] = tView[i];
                cb[32 + i] = tProj[i];
                cb[48 + i] = tWorldViewProjection[i];
                cb[64 + i] = tViewProjection[i];
                cb[80 + i] = tInvView[i];
            }
            cb[96] = (float)ZP.zp_width();
            cb[97] = (float)ZP.zp_height();
            cb[98] = 1.0f / (float)ZP.zp_width();
            cb[99] = 1.0f / (float)ZP.zp_height();
            cb[100] = 1.0f;
            cb[101] = 1.0f;
            cb[102] = 1.0f;
            cb[103] = 1.0f;
            cb[104] = g_fTessellationFactorEdges;
            cb[105] = g_fTessellationFactorInside;
            cb[106] = g_fTessellationFactorEdges / 2.0f;
            cb[107] = 1.0f / g_fDesiredTriangleSize;
            if (g_bDisplacementEnabled)
            {
                cb[108] = DetailTessellationTextures[g_nCurrentTexture].fHeightScale;
                cb[109] = 0.0f;
                cb[110] = 0.0f;
                cb[111] = 0.0f;
            }
            else
            {
                cb[108] = 1.0f;
                cb[109] = 1.0f;
                cb[110] = 1.0f;
                cb[111] = 1.0f;
            }
            cb[112] = GRID_SIZE;
            cb[113] = GRID_SIZE;
            cb[114] = 1.0f / GRID_SIZE;
            cb[115] = 1.0f / GRID_SIZE;
            cb[116] = 1.0f;
            cb[117] = 1.0f;
            cb[118] = 1.0f;
            cb[119] = 1.0f;
            cb[120] = 0.0f;
            cb[121] = 0.0f;
            cb[122] = 0.0f;
            cb[123] = 0.0f;
            for (int i = 0; i < 16; i++)
            {
                cb[124 + i] = g_pWorldSpaceFrustumPlaneEquation[i];
            }
            ZP.zp_buffer_update_f32(g_pMainCB, 0, cb, cb.Length);

            // the MATERIAL_CB_STRUCT of l.57
            material[0] = 0.35f;
            material[1] = 0.35f;
            material[2] = 0.35f;
            material[3] = 0.0f;
            material[4] = 1.0f;
            material[5] = 1.0f;
            material[6] = 1.0f;
            material[7] = 1.0f;
            material[8] = 1.0f;
            material[9] = 1.0f;
            material[10] = 1.0f;
            material[11] = 1.0f;
            material[12] = 60.0f;
            material[13] = 0.0f;
            material[14] = 0.0f;
            material[15] = 0.0f;
            material[16] = g_LightPosition[0];
            material[17] = g_LightPosition[1];
            material[18] = g_LightPosition[2];
            material[19] = g_LightPosition[3];
            material[20] = 1.0f;
            material[21] = 1.0f;
            material[22] = 1.0f;
            material[23] = 1.0f;
            material[24] = 1.0f;
            material[25] = 1.0f;
            material[26] = 1.0f;
            material[27] = 1.0f;
            material[28] = vFrom[0];
            material[29] = vFrom[1];
            material[30] = vFrom[2];
            material[31] = 0.0f;
            material[32] = DetailTessellationTextures[g_nCurrentTexture].fBaseTextureRepeat;
            material[33] = 0.0f;
            material[34] = 0.0f;
            material[35] = 0.0f;
            float fPomHeightScale = (DetailTessellationTextures[g_nCurrentTexture].fHeightScale * DetailTessellationTextures[g_nCurrentTexture].fBaseTextureRepeat) / GRID_SIZE;
            material[36] = fPomHeightScale;
            material[37] = 0.0f;
            material[38] = 0.0f;
            material[39] = 0.0f;
            material[40] = 0.58f;
            material[41] = 0.0f;
            material[42] = 0.0f;
            material[43] = 0.0f;
            materialSamples[0] = 8;
            materialSamples[1] = 50;
            materialSamples[2] = 0;
            materialSamples[3] = 0;
            ZP.zp_buffer_update_f32(g_pMaterialCB, 0, material, material.Length);
            ZP.zp_buffer_update_i32(g_pMaterialCB, 176, materialSamples, materialSamples.Length);

            lightVertex[0] = g_LightPosition[0];
            lightVertex[1] = g_LightPosition[1];
            lightVertex[2] = g_LightPosition[2];
            ZP.zp_buffer_update_f32(g_pParticleVB, 0, lightVertex, lightVertex.Length);

            bool bWireframe = g_bEnableWireFrame;
            int switches = GetShaderSwitches();

            // the clear color of l.1584
            if (!srgbTarget.BeginPass(0.05f, 0.05f, 0.05f, 1.0f))
            {
                Console.WriteLine("DetailTessellation11: " + Error());
                status = 1;
                ZP.zp_frame_end();
                break;
            }
            ZP.zp_bind_uniform_buffer(0, g_pMainCB, 0, CB_MAIN_FLOATS * 4);
            ZP.zp_bind_uniform_buffer(1, g_pMaterialCB, 0, CB_MATERIAL_BYTES);

            ZP.zp_bind_vertex_buffer(0, g_pGridTangentSpaceVB, 0);
            ZP.zp_bind_index_buffer(g_pGridTangentSpaceIB);

            ZP.zp_bind_pipeline(GetPipeline(g_nTessellationMethod, bWireframe, switches));
            ZP.zp_bind_texture(0, g_pDetailTessellationBaseTextureRV[g_nCurrentTexture], g_pSamplerStateLinear);
            ZP.zp_bind_texture(1, g_pDetailTessellationHeightTextureRV[g_nCurrentTexture], g_pSamplerStateLinear);
            if (g_nTessellationMethod == TESSELLATIONMETHOD_DETAIL_TESSELLATION)
            {
                ZP.zp_bind_storage_buffer(0, g_pGridDensityVB[g_nCurrentTexture], 0, (int)(2 * g_dwGridTessellation * g_dwGridTessellation) * 16);
            }

            ZP.zp_draw_indexed((int)(3 * 2 * g_dwGridTessellation * g_dwGridTessellation), 0, 1, 0, 0);

            // the light source
            ZP.zp_bind_pipeline(GetLightPipeline());
            ZP.zp_bind_texture(0, g_pLightTextureRV, g_pSamplerStateLinear);
            ZP.zp_bind_vertex_buffer(0, g_pParticleVB, 0);
            ZP.zp_draw(1, 0, 1, 0);

            ZP.zp_pass_close();
            srgbTarget.CopyToWindow();

            frame++;
            if (frames > 0 && frame >= frames)
            {
                if (shot != null && !ZP.zp_screenshot(shot))
                {
                    Console.WriteLine("DetailTessellation11: " + Error());
                    status = 1;
                }
                ZP.zp_set_should_close(true);
            }
            ZP.zp_frame_end();
            ZP.zp_present();
        }

        srgbTarget.Destroy();
        Release();
        ZP.zp_close();
        return status;
    }
}
