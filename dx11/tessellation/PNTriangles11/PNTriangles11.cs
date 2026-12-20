// Ported from DirectX SDK Samples PNTriangles11.cpp, PNTriangles11.hlsl and AdaptiveTessellation.hlsl (MIT, Microsoft; contributed by the AMD Developer
// Relations Team): PN-Triangles tessellation of the Tiny, Tiger and Teapot meshes with culling and adaptive tessellation techniques.
// Run: dx11/tools/run.sh PNTriangles11 <gl|vulkan|d3d12> [frames N] [width W] [height H] [mesh tiny|tiger|teapot|user] [wireframe 0|1]
//      [textured 0|1] [tessellation 0|1] [tessfactor 1-9] [backface 0|1] [backepsilon 0-1] [viewfrustum 0|1] [frustumepsilon 0-2] [screenspace 0|1]
//      [edgesize 0-100] [distance 0|1] [rangescale 0-2] [screenresolution 0|1] [resolutionscale 0-2] [orientation 0|1] [silhouette 0-1] [--shot file.png]
// Keys (the sample UI): M picks the mesh; W, T and Space toggle Wireframe, Textured and Tessellation; the arrows, Page Up/Down, Home and End move the
// tessellation factor slider; B, F, S, D, R and O toggle Back Face Cull, View Frustum Cull, Screen Space, Distance, Screen Resolution and Orientation;
// 1 to 6 raise the back face epsilon, view frustum epsilon, edge size, range scale, resolution scale and silhouette epsilon, and Left Shift with the
// key lowers it; Backspace resets the cameras. Mouse as the original: the left button turns the camera, the middle one the model, the right button the
// light, the wheel zooms.

static class PNTriangles11
{
    const int MESH_TYPE_TINY = 0;
    const int MESH_TYPE_TIGER = 1;
    const int MESH_TYPE_TEAPOT = 2;
    const int MESH_TYPE_USER = 3;
    const int MESH_TYPE_MAX = 4;

    const int IDC_COMBOBOX_MESH = 6;
    const int IDC_CHECKBOX_TESSELLATION = 9;
    const int IDC_CHECKBOX_DISTANCE_ADAPTIVE = 10;
    const int IDC_SLIDER_TESS_FACTOR = 13;
    const int IDC_CHECKBOX_BACK_FACE_CULL = 14;
    const int IDC_CHECKBOX_VIEW_FRUSTUM_CULL = 15;
    const int IDC_CHECKBOX_SCREEN_SPACE_ADAPTIVE = 16;
    const int IDC_SLIDER_BACK_FACE_CULL_EPSILON = 18;
    const int IDC_SLIDER_SILHOUTTE_EPSILON = 20;
    const int IDC_SLIDER_RANGE_SCALE = 24;
    const int IDC_SLIDER_EDGE_SIZE = 26;
    const int IDC_CHECKBOX_SCREEN_RESOLUTION_ADAPTIVE = 27;
    const int IDC_SLIDER_SCREEN_RESOLUTION_SCALE = 29;
    const int IDC_SLIDER_VIEW_FRUSTUM_CULL_EPSILON = 32;
    const int IDC_CHECKBOX_ORIENTATION_ADAPTIVE = 11;

    const int CB_PNTRIANGLES_FLOATS = 92;

    static ModelViewerCamera[] g_Camera = new ModelViewerCamera[MESH_TYPE_MAX];
    static ModelViewerCamera g_LightCamera = new ModelViewerCamera();

    static SdkMesh[] g_SceneMesh = new SdkMesh[MESH_TYPE_MAX];
    static int g_eMeshType = MESH_TYPE_TINY;
    static float[][] g_m4x4MeshMatrix = new float [MESH_TYPE_MAX][];
    static float[][] g_v3AdaptiveTessParams = new float [MESH_TYPE_MAX][];

    static int g_pSampleLinear = 0;

    static int g_pSceneVS = 0;
    static int g_pSceneWithTessellationVS = 0;
    static int g_pPNTrianglesHS = 0;
    static int g_pPNTrianglesDS = 0;
    static int g_pScenePS = 0;
    static int g_pTexturedScenePS = 0;

    static int g_pcbPNTriangles = 0;

    static bool g_bUserMesh = false;
    static int g_pDiffuseTextureSRV = 0;
    static int g_pBlackTexture = 0;

    static int g_uTessFactor = 5;
    static float g_fBackFaceCullEpsilon = 0.5f;
    static float g_fSilhoutteEpsilon = 0.25f;
    static float g_fRangeScale = 1.0f;
    static int g_uEdgeSize = 16;
    static float g_fResolutionScale = 1.0f;
    static float g_fViewFrustumCullEpsilon = 0.5f;

    static ComboBox g_MeshCombo = new ComboBox(MESH_TYPE_MAX, 0, Keys.KEY_M);
    static CheckBox g_WireframeCheck = new CheckBox(false);
    static CheckBox g_TexturedCheck = new CheckBox(true);
    static CheckBox g_TessellationCheck = new CheckBox(true);
    static CheckBox g_BackFaceCullCheck = new CheckBox(false);
    static CheckBox g_ViewFrustumCullCheck = new CheckBox(false);
    static CheckBox g_ScreenSpaceCheck = new CheckBox(false);
    static CheckBox g_DistanceCheck = new CheckBox(false);
    static CheckBox g_ScreenResolutionCheck = new CheckBox(false);
    static CheckBox g_OrientationCheck = new CheckBox(false);
    static Slider g_TessFactorSlider = new Slider(1, 5, 1 + (5 - 1) / 2);
    static Slider g_BackFaceCullEpsilonSlider = new Slider(0, 100, (int)(0.5f * 100.0f));
    static Slider g_ViewFrustumCullEpsilonSlider = new Slider(0, 100, (int)(0.5f * 100.0f));
    static Slider g_EdgeSizeSlider = new Slider(0, 100, 16);
    static Slider g_RangeScaleSlider = new Slider(0, 100, (int)(1.0f * 50.0f));
    static Slider g_ResolutionScaleSlider = new Slider(0, 100, (int)(1.0f * 50.0f));
    static Slider g_SilhoutteEpsilonSlider = new Slider(0, 100, (int)(0.25f * 100.0f));

    static bool g_bTexturedEnabled = true;
    static bool g_bDistanceEnabled = true;
    static bool g_bOrientationEnabled = true;
    static bool g_bTessFactorEnabled = true;
    static bool g_bBackFaceCullEnabled = true;
    static bool g_bViewFrustumCullEnabled = true;
    static bool g_bScreenSpaceEnabled = true;
    static bool g_bBackFaceCullEpsilonEnabled = true;
    static bool g_bSilhoutteEpsilonEnabled = true;
    static bool g_bRangeScaleEnabled = true;
    static bool g_bEdgeSizeEnabled = true;
    static bool g_bScreenResolutionEnabled = true;
    static bool g_bResolutionScaleEnabled = true;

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

    static string MeshName(int mesh)
    {
        if (mesh == MESH_TYPE_TIGER) return "Tiger";
        if (mesh == MESH_TYPE_TEAPOT) return "Teapot";
        if (mesh == MESH_TYPE_USER) return "User";
        return "Tiny";
    }

    static bool FileExists(string path)
    {
        return File.Exists(path);
    }

    static int GetNumMeshes(int meshType)
    {
        if (meshType == MESH_TYPE_USER && !g_bUserMesh)
        {
            return 0;
        }
        return g_SceneMesh[meshType].GetNumMeshes();
    }

    // CreateHullShader l.1466: the switches of the hull shader variant; bit i is the specialization constant i of HS_PNTriangles.tesc
    static int CreateHullShader()
    {
        int switches = 0;

        if (g_BackFaceCullCheck.Checked)
        {
            switches |= 0x1;
        }
        if (g_ViewFrustumCullCheck.Checked)
        {
            switches |= 0x2;
        }
        if (g_ScreenSpaceCheck.Checked)
        {
            switches |= 0x4;
        }
        if (g_DistanceCheck.Checked)
        {
            switches |= 0x8;
        }
        if (g_ScreenResolutionCheck.Checked)
        {
            switches |= 0x10;
        }
        if (g_OrientationCheck.Checked)
        {
            switches |= 0x20;
        }
        return switches;
    }

    static int MakePipeline(bool bTessellation, bool bWireframe, bool bTextured, int switches, int stride, int topology)
    {
        ZP.zp_pipeline_begin(bTessellation ? g_pSceneWithTessellationVS : g_pSceneVS, bTextured ? g_pTexturedScenePS : g_pScenePS);
        if (bTessellation)
        {
            ZP.zp_pipeline_tessellation(g_pPNTrianglesHS, g_pPNTrianglesDS, 3);
            for (int i = 0; i < 6; i++)
            {
                ZP.zp_pipeline_specialization_int(i, (switches >> i) & 1);
            }
        }
        ZP.zp_pipeline_vertex_buffer(0, stride, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT3, 12, 0);
        ZP.zp_pipeline_attribute(2, ZP.ZP_VERTEX_FLOAT2, 24, 0);
        ZP.zp_pipeline_topology(bTessellation ? ZP.ZP_TOPOLOGY_PATCHES : topology);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_NONE, ZP.ZP_FRONT_CW, bWireframe);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS);
        ZP.zp_pipeline_targets_window();
        return ZP.zp_pipeline_make("PNTriangles11");
    }

    static int GetPipeline(bool bTessellation, bool bWireframe, bool bTextured, int switches, int stride, int topology)
    {
        int key = (bTessellation ? 1 : 0) | (bWireframe ? 2 : 0) | (bTextured ? 4 : 0) | ((bTessellation ? switches : 0) << 3) | ((stride / 4) << 9) | (topology << 17);
        if (g_Pipelines.ContainsKey(key))
        {
            return g_Pipelines[key];
        }
        int pipeline = MakePipeline(bTessellation, bWireframe, bTextured, switches, stride, topology);
        g_Pipelines[key] = pipeline;
        return pipeline;
    }

    // NormalizePlane l.1567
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

    // ExtractPlanesFromFrustum l.1585: pMatrix->_ij is pMatrix[(i - 1) * 4 + (j - 1)]
    static float[] ExtractPlanesFromFrustum(float[] pMatrix)
    {
        float[] pPlaneEquation = new float[24];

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

        return pPlaneEquation;
    }

    static void PrintTessFactor()
    {
        Say("Tessellation Factor: " + g_uTessFactor);
    }

    static void PrintMesh()
    {
        Say("Mesh: " + MeshName(g_eMeshType));
    }

    static void PrintTextured()
    {
        Say("Textured: " + OnOff(g_TexturedCheck.Checked && g_bTexturedEnabled));
    }

    // OnGUIEvent l.436
    static void OnGUIEvent(int nControlID)
    {
        bool bEnable;

        if (nControlID == IDC_SLIDER_TESS_FACTOR)
        {
            g_uTessFactor = (g_TessFactorSlider.Value - 1) * 2 + 1;
            PrintTessFactor();
        }
        else if (nControlID == IDC_COMBOBOX_MESH)
        {
            g_eMeshType = g_MeshCombo.Selected;
            if (MESH_TYPE_USER == g_eMeshType)
            {
                g_bTexturedEnabled = g_pDiffuseTextureSRV != 0;
                g_TexturedCheck.Checked = g_pDiffuseTextureSRV != 0 ? g_TexturedCheck.Checked : false;
            }
            else
            {
                if (MESH_TYPE_TEAPOT == g_eMeshType)
                {
                    g_bTexturedEnabled = false;
                }
                else
                {
                    g_bTexturedEnabled = true;
                }
            }
            PrintMesh();
            PrintTextured();
        }
        else if (nControlID == IDC_CHECKBOX_TESSELLATION)
        {
            bEnable = g_TessellationCheck.Checked;
            g_bDistanceEnabled = bEnable;
            g_bOrientationEnabled = bEnable;
            g_bTessFactorEnabled = bEnable;
            g_bBackFaceCullEnabled = bEnable;
            g_bViewFrustumCullEnabled = bEnable;
            g_bScreenSpaceEnabled = bEnable;
            g_bBackFaceCullEpsilonEnabled = bEnable;
            g_bSilhoutteEpsilonEnabled = bEnable;
            g_bRangeScaleEnabled = bEnable;
            g_bEdgeSizeEnabled = bEnable;
            g_bScreenResolutionEnabled = bEnable;
            g_bResolutionScaleEnabled = bEnable;
            Say("Tessellation: " + OnOff(bEnable));
        }
        else if (nControlID == IDC_CHECKBOX_BACK_FACE_CULL)
        {
            Say("Back Face Cull: " + OnOff(g_BackFaceCullCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_VIEW_FRUSTUM_CULL)
        {
            Say("View Frustum Cull: " + OnOff(g_ViewFrustumCullCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_SCREEN_RESOLUTION_ADAPTIVE)
        {
            Say("Screen Resolution: " + OnOff(g_ScreenResolutionCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_ORIENTATION_ADAPTIVE)
        {
            Say("Orientation: " + OnOff(g_OrientationCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_SCREEN_SPACE_ADAPTIVE)
        {
            if (g_ScreenSpaceCheck.Checked)
            {
                g_DistanceCheck.Checked = false;
                g_ScreenResolutionCheck.Checked = false;
                g_bDistanceEnabled = false;
                g_bScreenResolutionEnabled = false;
                g_bRangeScaleEnabled = false;
                g_bResolutionScaleEnabled = false;
            }
            else
            {
                g_bDistanceEnabled = true;
                g_bScreenResolutionEnabled = true;
                g_bRangeScaleEnabled = true;
                g_bResolutionScaleEnabled = true;
            }
            Say("Screen Space: " + OnOff(g_ScreenSpaceCheck.Checked));
        }
        else if (nControlID == IDC_CHECKBOX_DISTANCE_ADAPTIVE)
        {
            if (g_DistanceCheck.Checked)
            {
                g_ScreenSpaceCheck.Checked = false;
                g_bScreenSpaceEnabled = false;
                g_bEdgeSizeEnabled = false;
            }
            else
            {
                g_bScreenSpaceEnabled = true;
                g_bEdgeSizeEnabled = true;
            }
            Say("Distance: " + OnOff(g_DistanceCheck.Checked));
        }
        else if (nControlID == IDC_SLIDER_BACK_FACE_CULL_EPSILON)
        {
            g_fBackFaceCullEpsilon = (float)g_BackFaceCullEpsilonSlider.Value / 100.0f;
            Say($"Back Face Cull Epsilon: {g_fBackFaceCullEpsilon:F2}");
        }
        else if (nControlID == IDC_SLIDER_SILHOUTTE_EPSILON)
        {
            g_fSilhoutteEpsilon = (float)g_SilhoutteEpsilonSlider.Value / 100.0f;
            Say($"Silhouette Epsilon: {g_fSilhoutteEpsilon:F2}");
        }
        else if (nControlID == IDC_SLIDER_RANGE_SCALE)
        {
            g_fRangeScale = (float)g_RangeScaleSlider.Value / 50.0f;
            Say($"Range Scale: {g_fRangeScale:F2}");
        }
        else if (nControlID == IDC_SLIDER_EDGE_SIZE)
        {
            g_uEdgeSize = g_EdgeSizeSlider.Value;
            Say("Edge Size: " + g_uEdgeSize);
        }
        else if (nControlID == IDC_SLIDER_SCREEN_RESOLUTION_SCALE)
        {
            g_fResolutionScale = (float)g_ResolutionScaleSlider.Value / 50.0f;
            Say($"Screen Resolution Scale: {g_fResolutionScale:F2}");
        }
        else if (nControlID == IDC_SLIDER_VIEW_FRUSTUM_CULL_EPSILON)
        {
            g_fViewFrustumCullEpsilon = (float)g_ViewFrustumCullEpsilonSlider.Value / 50.0f;
            Say($"View Frustum Cull Epsilon: {g_fViewFrustumCullEpsilon:F2}");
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

    static void HandleControls()
    {
        if (g_MeshCombo.HandleKeyboard())
        {
            OnGUIEvent(IDC_COMBOBOX_MESH);
        }
        if (ZP.zp_caps_wireframe() && g_WireframeCheck.HandleKeyboardKey(Keys.KEY_W))
        {
            Console.WriteLine("Wireframe: " + OnOff(g_WireframeCheck.Checked));
        }
        if (g_bTexturedEnabled && g_TexturedCheck.HandleKeyboardKey(Keys.KEY_T))
        {
            PrintTextured();
        }
        if (g_TessellationCheck.HandleKeyboard())
        {
            OnGUIEvent(IDC_CHECKBOX_TESSELLATION);
        }
        if (g_bTessFactorEnabled && g_TessFactorSlider.HandleKeyboard())
        {
            OnGUIEvent(IDC_SLIDER_TESS_FACTOR);
        }
        if (g_bBackFaceCullEnabled && g_BackFaceCullCheck.HandleKeyboardKey(Keys.KEY_B))
        {
            OnGUIEvent(IDC_CHECKBOX_BACK_FACE_CULL);
        }
        if (g_bViewFrustumCullEnabled && g_ViewFrustumCullCheck.HandleKeyboardKey(Keys.KEY_F))
        {
            OnGUIEvent(IDC_CHECKBOX_VIEW_FRUSTUM_CULL);
        }
        if (g_bScreenSpaceEnabled && g_ScreenSpaceCheck.HandleKeyboardKey(Keys.KEY_S))
        {
            OnGUIEvent(IDC_CHECKBOX_SCREEN_SPACE_ADAPTIVE);
        }
        if (g_bDistanceEnabled && g_DistanceCheck.HandleKeyboardKey(Keys.KEY_D))
        {
            OnGUIEvent(IDC_CHECKBOX_DISTANCE_ADAPTIVE);
        }
        if (g_bScreenResolutionEnabled && g_ScreenResolutionCheck.HandleKeyboardKey(Keys.KEY_R))
        {
            OnGUIEvent(IDC_CHECKBOX_SCREEN_RESOLUTION_ADAPTIVE);
        }
        if (g_bOrientationEnabled && g_OrientationCheck.HandleKeyboardKey(Keys.KEY_O))
        {
            OnGUIEvent(IDC_CHECKBOX_ORIENTATION_ADAPTIVE);
        }
        if (g_bBackFaceCullEpsilonEnabled && Adjust(g_BackFaceCullEpsilonSlider, Step(Keys.KEY_1)))
        {
            OnGUIEvent(IDC_SLIDER_BACK_FACE_CULL_EPSILON);
        }
        if (Adjust(g_ViewFrustumCullEpsilonSlider, Step(Keys.KEY_2)))
        {
            OnGUIEvent(IDC_SLIDER_VIEW_FRUSTUM_CULL_EPSILON);
        }
        if (g_bEdgeSizeEnabled && Adjust(g_EdgeSizeSlider, Step(Keys.KEY_3)))
        {
            OnGUIEvent(IDC_SLIDER_EDGE_SIZE);
        }
        if (g_bRangeScaleEnabled && Adjust(g_RangeScaleSlider, Step(Keys.KEY_4)))
        {
            OnGUIEvent(IDC_SLIDER_RANGE_SCALE);
        }
        if (g_bResolutionScaleEnabled && Adjust(g_ResolutionScaleSlider, Step(Keys.KEY_5)))
        {
            OnGUIEvent(IDC_SLIDER_SCREEN_RESOLUTION_SCALE);
        }
        if (g_bSilhoutteEpsilonEnabled && Adjust(g_SilhoutteEpsilonSlider, Step(Keys.KEY_6)))
        {
            OnGUIEvent(IDC_SLIDER_SILHOUTTE_EPSILON);
        }
    }

    static int SliderFromArgument(float value, float scale, int min, int max)
    {
        return Math.Max(min, Math.Min(max, (int)(value * scale + 0.5f)));
    }

    // RenderMesh l.1374, with the topology override of the caller and the diffuse slot 0
    static void RenderMesh(SdkMesh pDXUTMesh, int uMesh, bool bTessellation, bool bWireframe, bool bTextured, int switches, bool bOverrideDiffuse, ref int lastDiffuse)
    {
        SdkMeshEntry pMesh = pDXUTMesh.GetMesh(uMesh);
        int stride = pDXUTMesh.GetVertexStride(uMesh, 0);

        ZP.zp_bind_vertex_buffer(0, pDXUTMesh.GetVB(uMesh, 0), 0);
        ZP.zp_bind_index_buffer(pDXUTMesh.GetIB(uMesh));

        int PrimType = -1;
        for (int uSubset = 0; uSubset < pMesh.Subsets.Length; uSubset++)
        {
            SdkSubset pSubset = pDXUTMesh.GetSubset(uMesh, uSubset);

            if (bTessellation)
            {
                PrimType = ZP.ZP_TOPOLOGY_PATCHES;
            }
            else if (PrimType < 0)
            {
                PrimType = pDXUTMesh.GetPrimitiveType(pSubset.PrimitiveType);
            }
            ZP.zp_bind_pipeline(GetPipeline(bTessellation, bWireframe, bTextured, switches, stride, PrimType));

            SdkMaterial pMat = pDXUTMesh.GetMaterial(pSubset.MaterialID);
            if (!bOverrideDiffuse && !SdkMesh.IsErrorResource(pMat.DiffuseRV))
            {
                lastDiffuse = pMat.DiffuseRV;
            }
            if (bTextured)
            {
                ZP.zp_bind_texture(0, lastDiffuse == 0 ? g_pBlackTexture : lastDiffuse, g_pSampleLinear);
            }

            ZP.zp_draw_indexed(pSubset.IndexCount, pSubset.IndexStart, 1, pSubset.VertexStart, 0);
        }
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        string shot = null;
        int uWidth = 1024;
        int uHeight = 768;
        int meshArg = MESH_TYPE_TINY;
        bool wireframeArg = false;
        bool texturedArg = true;
        bool tessellationArg = true;
        bool backFaceArg = false;
        bool viewFrustumArg = false;
        bool screenSpaceArg = false;
        bool distanceArg = false;
        bool screenResolutionArg = false;
        bool orientationArg = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "width" && i + 1 < args.Length) uWidth = int.Parse(args[++i]);
            else if (args[i] == "height" && i + 1 < args.Length) uHeight = int.Parse(args[++i]);
            else if (args[i] == "mesh" && i + 1 < args.Length)
            {
                string name = args[++i];
                if (name == "tiger") meshArg = MESH_TYPE_TIGER;
                else if (name == "teapot") meshArg = MESH_TYPE_TEAPOT;
                else if (name == "user") meshArg = MESH_TYPE_USER;
                else meshArg = MESH_TYPE_TINY;
            }
            else if (args[i] == "wireframe" && i + 1 < args.Length) wireframeArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "textured" && i + 1 < args.Length) texturedArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "tessellation" && i + 1 < args.Length) tessellationArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "tessfactor" && i + 1 < args.Length)
            {
                g_TessFactorSlider.Value = Math.Max(1, Math.Min(5, 1 + (int.Parse(args[++i]) - 1) / 2));
            }
            else if (args[i] == "backface" && i + 1 < args.Length) backFaceArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "backepsilon" && i + 1 < args.Length)
            {
                g_BackFaceCullEpsilonSlider.Value = SliderFromArgument(float.Parse(args[++i]), 100.0f, 0, 100);
                g_fBackFaceCullEpsilon = (float)g_BackFaceCullEpsilonSlider.Value / 100.0f;
            }
            else if (args[i] == "viewfrustum" && i + 1 < args.Length) viewFrustumArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "frustumepsilon" && i + 1 < args.Length)
            {
                g_ViewFrustumCullEpsilonSlider.Value = SliderFromArgument(float.Parse(args[++i]), 50.0f, 0, 100);
                g_fViewFrustumCullEpsilon = (float)g_ViewFrustumCullEpsilonSlider.Value / 50.0f;
            }
            else if (args[i] == "screenspace" && i + 1 < args.Length) screenSpaceArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "edgesize" && i + 1 < args.Length)
            {
                g_EdgeSizeSlider.Value = Math.Max(0, Math.Min(100, int.Parse(args[++i])));
                g_uEdgeSize = g_EdgeSizeSlider.Value;
            }
            else if (args[i] == "distance" && i + 1 < args.Length) distanceArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "rangescale" && i + 1 < args.Length)
            {
                g_RangeScaleSlider.Value = SliderFromArgument(float.Parse(args[++i]), 50.0f, 0, 100);
                g_fRangeScale = (float)g_RangeScaleSlider.Value / 50.0f;
            }
            else if (args[i] == "screenresolution" && i + 1 < args.Length) screenResolutionArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "resolutionscale" && i + 1 < args.Length)
            {
                g_ResolutionScaleSlider.Value = SliderFromArgument(float.Parse(args[++i]), 50.0f, 0, 100);
                g_fResolutionScale = (float)g_ResolutionScaleSlider.Value / 50.0f;
            }
            else if (args[i] == "orientation" && i + 1 < args.Length) orientationArg = int.Parse(args[++i]) != 0;
            else if (args[i] == "silhouette" && i + 1 < args.Length)
            {
                g_SilhoutteEpsilonSlider.Value = SliderFromArgument(float.Parse(args[++i]), 100.0f, 0, 100);
                g_fSilhoutteEpsilon = (float)g_SilhoutteEpsilonSlider.Value / 100.0f;
            }
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
        }
        g_uTessFactor = (g_TessFactorSlider.Value - 1) * 2 + 1;

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "PN-Triangles Direct3D 11", uWidth, uHeight, false))
        {
            Console.WriteLine("PNTriangles11: " + Error());
            return 1;
        }

        if (!ZP.zp_caps_tessellation() || ZP.zp_caps_max_patch_control_points() < 3)
        {
            Console.WriteLine("SKIP: PNTriangles11: this device has no tessellation stages with 3 control points a patch.");
            ZP.zp_close();
            return 0;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        string media = dir + "/../../media";

        g_pSceneVS = ZP.zp_shader_load(dir + "/shaders/VS_RenderScene.vert.zps");
        g_pSceneWithTessellationVS = ZP.zp_shader_load(dir + "/shaders/VS_RenderSceneWithTessellation.vert.zps");
        g_pPNTrianglesHS = ZP.zp_shader_load(dir + "/shaders/HS_PNTriangles.tesc.zps");
        g_pPNTrianglesDS = ZP.zp_shader_load(dir + "/shaders/DS_PNTriangles.tese.zps");
        g_pScenePS = ZP.zp_shader_load(dir + "/shaders/PS_RenderScene.frag.zps");
        g_pTexturedScenePS = ZP.zp_shader_load(dir + "/shaders/PS_RenderSceneTextured.frag.zps");
        if (g_pSceneVS == 0 || g_pSceneWithTessellationVS == 0 || g_pPNTrianglesHS == 0 || g_pPNTrianglesDS == 0 || g_pScenePS == 0 || g_pTexturedScenePS == 0)
        {
            Console.WriteLine("PNTriangles11: " + Error());
            ZP.zp_close();
            return 1;
        }

        g_pcbPNTriangles = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, CB_PNTRIANGLES_FLOATS * 4);

        g_pSampleLinear = ZP.zp_sampler_create(ZP.ZP_FILTER_LINEAR, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, 1.0f, -1);
        g_pBlackTexture = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_RGBA8, 1, 1, 1, 1, 1, ZP.ZP_TEXTURE_SAMPLED);
        if (g_pcbPNTriangles == 0 || g_pSampleLinear == 0 || g_pBlackTexture == 0)
        {
            Console.WriteLine("PNTriangles11: " + Error());
            ZP.zp_close();
            return 1;
        }
        ZP.zp_texture_update(g_pBlackTexture, 0, 0, new byte[] { 0, 0, 0, 0 }, 4);

        for (int i = 0; i < MESH_TYPE_MAX; i++)
        {
            g_Camera[i] = new ModelViewerCamera();
            g_SceneMesh[i] = new SdkMesh();
        }

        float[] vecAt = DxMath.XMVectorSet(0.0f, 0.0f, 0.0f, 0.0f);
        g_Camera[MESH_TYPE_TINY].SetViewParams(DxMath.XMVectorSet(0.0f, 0.0f, -700.0f, 0.0f), vecAt);
        g_Camera[MESH_TYPE_TIGER].SetViewParams(DxMath.XMVectorSet(0.0f, 0.0f, -4.0f, 0.0f), vecAt);
        g_Camera[MESH_TYPE_TEAPOT].SetViewParams(DxMath.XMVectorSet(0.0f, 0.0f, -4.0f, 0.0f), vecAt);
        g_Camera[MESH_TYPE_USER].SetViewParams(DxMath.XMVectorSet(0.0f, 0.0f, -3.0f, 0.0f), vecAt);

        for (int i = 0; i < MESH_TYPE_MAX; i++)
        {
            g_v3AdaptiveTessParams[i] = new float[3];
        }
        g_v3AdaptiveTessParams[MESH_TYPE_TINY][0] = 1.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TINY][1] = 1000.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TINY][2] = 700.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TIGER][0] = 1.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TIGER][1] = 10.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TIGER][2] = 4.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TEAPOT][0] = 1.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TEAPOT][1] = 10.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_TEAPOT][2] = 4.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_USER][0] = 1.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_USER][1] = 10.0f;
        g_v3AdaptiveTessParams[MESH_TYPE_USER][2] = 3.0f;

        g_m4x4MeshMatrix[MESH_TYPE_TINY] = DxMath.XMMatrixMultiply(DxMath.XMMatrixRotationX(-DxMath.XM_PI / 2), DxMath.XMMatrixRotationY(DxMath.XM_PI));
        g_m4x4MeshMatrix[MESH_TYPE_TIGER] = DxMath.XMMatrixMultiply(DxMath.XMMatrixRotationX(-DxMath.XM_PI / 36), DxMath.XMMatrixRotationY(DxMath.XM_PI / 4));
        g_m4x4MeshMatrix[MESH_TYPE_TEAPOT] = DxMath.XMMatrixIdentity();
        g_m4x4MeshMatrix[MESH_TYPE_USER] = DxMath.XMMatrixTranslation(0.0f, -1.0f, 0.0f);

        g_LightCamera.SetViewParams(DxMath.XMVectorSet(0.0f, -1.0f, -1.0f, 0.0f), vecAt);

        bool meshesOk = g_SceneMesh[MESH_TYPE_TINY].Create(media + "/Tiny/tiny.sdkmesh", false);
        meshesOk = meshesOk && g_SceneMesh[MESH_TYPE_TIGER].Create(media + "/Tiger/tiger.sdkmesh", false);
        meshesOk = meshesOk && g_SceneMesh[MESH_TYPE_TEAPOT].Create(media + "/Teapot/Teapot.sdkmesh", false);
        if (!meshesOk)
        {
            Console.WriteLine("PNTriangles11: " + Error());
            ZP.zp_close();
            return 1;
        }

        g_bUserMesh = false;
        g_pDiffuseTextureSRV = 0;
        if (FileExists(media + "/user.sdkmesh"))
        {
            if (!g_SceneMesh[MESH_TYPE_USER].Create(media + "/user.sdkmesh", false))
            {
                Console.WriteLine("PNTriangles11: " + Error());
                ZP.zp_close();
                return 1;
            }
            g_bUserMesh = true;
        }
        if (FileExists(media + "/user/diffuse.dds"))
        {
            g_pDiffuseTextureSRV = Dds.Load(media + "/user/diffuse.dds", false);
            if (g_pDiffuseTextureSRV == 0)
            {
                Console.WriteLine("PNTriangles11: " + Error());
                ZP.zp_close();
                return 1;
            }
        }

        bool wireframeCaps = ZP.zp_caps_wireframe();
        if (!wireframeCaps && wireframeArg)
        {
            Console.WriteLine("PNTriangles11: this device has no wireframe fill, so Wireframe stays off.");
            wireframeArg = false;
        }

        int width = ZP.zp_width();
        int height = ZP.zp_height();
        float fAspectRatio = width / (float)height;
        for (int iMeshType = 0; iMeshType < MESH_TYPE_MAX; iMeshType++)
        {
            g_Camera[iMeshType].SetProjParams(DxMath.XM_PI / 4, fAspectRatio, 1.0f, 5000.0f);
            g_Camera[iMeshType].SetWindow(width, height);
            g_Camera[iMeshType].SetButtonMasks(ModelViewerCamera.MOUSE_MIDDLE_BUTTON, ModelViewerCamera.MOUSE_WHEEL, ModelViewerCamera.MOUSE_LEFT_BUTTON);
            g_Camera[iMeshType].ResetKey = Keys.KEY_BACKSPACE;
        }
        g_LightCamera.SetProjParams(DxMath.XM_PI / 4, fAspectRatio, 1.0f, 5000.0f);
        g_LightCamera.SetWindow(width, height);
        g_LightCamera.SetButtonMasks(ModelViewerCamera.MOUSE_RIGHT_BUTTON, ModelViewerCamera.MOUSE_WHEEL, ModelViewerCamera.MOUSE_RIGHT_BUTTON);
        g_LightCamera.ResetKey = Keys.KEY_BACKSPACE;

        g_MeshCombo.Selected = meshArg;
        g_WireframeCheck.Checked = wireframeArg;
        g_TexturedCheck.Checked = texturedArg;
        g_TessellationCheck.Checked = tessellationArg;
        g_BackFaceCullCheck.Checked = backFaceArg;
        g_ViewFrustumCullCheck.Checked = viewFrustumArg;
        g_OrientationCheck.Checked = orientationArg;
        g_ScreenResolutionCheck.Checked = screenResolutionArg;
        g_DistanceCheck.Checked = distanceArg;
        g_ScreenSpaceCheck.Checked = screenSpaceArg;

        g_bSay = false;
        OnGUIEvent(IDC_COMBOBOX_MESH);
        if (g_ScreenSpaceCheck.Checked)
        {
            OnGUIEvent(IDC_CHECKBOX_SCREEN_SPACE_ADAPTIVE);
        }
        else if (g_DistanceCheck.Checked)
        {
            OnGUIEvent(IDC_CHECKBOX_DISTANCE_ADAPTIVE);
        }
        if (!g_TessellationCheck.Checked)
        {
            OnGUIEvent(IDC_CHECKBOX_TESSELLATION);
        }
        g_bSay = true;

        PrintMesh();
        Console.WriteLine("Wireframe: " + OnOff(g_WireframeCheck.Checked));
        PrintTextured();
        Console.WriteLine("Tessellation: " + OnOff(g_TessellationCheck.Checked));
        PrintTessFactor();
        Console.WriteLine("Back Face Cull: " + OnOff(g_BackFaceCullCheck.Checked));
        Console.WriteLine($"Back Face Cull Epsilon: {g_fBackFaceCullEpsilon:F2}");
        Console.WriteLine("View Frustum Cull: " + OnOff(g_ViewFrustumCullCheck.Checked));
        Console.WriteLine($"View Frustum Cull Epsilon: {g_fViewFrustumCullEpsilon:F2}");
        Console.WriteLine("Screen Space: " + OnOff(g_ScreenSpaceCheck.Checked));
        Console.WriteLine("Edge Size: " + g_uEdgeSize);
        Console.WriteLine("Distance: " + OnOff(g_DistanceCheck.Checked));
        Console.WriteLine($"Range Scale: {g_fRangeScale:F2}");
        Console.WriteLine("Screen Resolution: " + OnOff(g_ScreenResolutionCheck.Checked));
        Console.WriteLine($"Screen Resolution Scale: {g_fResolutionScale:F2}");
        Console.WriteLine("Orientation: " + OnOff(g_OrientationCheck.Checked));
        Console.WriteLine($"Silhouette Epsilon: {g_fSilhoutteEpsilon:F2}");

        float[] cb = new float[CB_PNTRIANGLES_FLOATS];
        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

            HandleControls();

            g_Camera[g_eMeshType].Poll();
            g_LightCamera.Poll();
            g_Camera[g_eMeshType].FrameMove();
            g_LightCamera.FrameMove();

            float[] mWorld = DxMath.XMMatrixMultiply(g_m4x4MeshMatrix[g_eMeshType], g_Camera[g_eMeshType].GetWorldMatrix());
            float[] mView = g_Camera[g_eMeshType].GetViewMatrix();
            float[] mProj = g_Camera[g_eMeshType].GetProjMatrix();
            float[] mWorldViewProjection = DxMath.XMMatrixMultiply(DxMath.XMMatrixMultiply(mWorld, mView), mProj);
            float[] mViewProjection = DxMath.XMMatrixMultiply(mView, mProj);

            float[] v3LightDir = DxMath.XMVector3Normalize(DxMath.XMVectorSubtract(g_LightCamera.GetEyePt(), g_LightCamera.GetLookAtPt()));
            float[] v3ViewVector = DxMath.XMVector3Normalize(DxMath.XMVectorSubtract(g_Camera[g_eMeshType].GetEyePt(), g_Camera[g_eMeshType].GetLookAtPt()));
            float[] f4ViewFrustumPlanes = ExtractPlanesFromFrustum(mViewProjection);

            float[] tWorld = DxMath.XMMatrixTranspose(mWorld);
            float[] tViewProjection = DxMath.XMMatrixTranspose(mViewProjection);
            float[] tWorldViewProjection = DxMath.XMMatrixTranspose(mWorldViewProjection);
            float[] eyePt = g_Camera[g_eMeshType].GetEyePt();
            for (int i = 0; i < 16; i++)
            {
                cb[i] = tWorld[i];
                cb[16 + i] = tViewProjection[i];
                cb[32 + i] = tWorldViewProjection[i];
            }
            cb[48] = v3LightDir[0];
            cb[49] = v3LightDir[1];
            cb[50] = v3LightDir[2];
            cb[51] = 0.0f;
            cb[52] = eyePt[0];
            cb[53] = eyePt[1];
            cb[54] = eyePt[2];
            cb[56] = v3ViewVector[0];
            cb[57] = v3ViewVector[1];
            cb[58] = v3ViewVector[2];
            cb[60] = (float)g_uTessFactor;
            cb[61] = (float)g_uTessFactor;
            cb[62] = g_v3AdaptiveTessParams[g_eMeshType][0];
            cb[63] = g_v3AdaptiveTessParams[g_eMeshType][1];
            cb[64] = (float)ZP.zp_width();
            cb[65] = (float)ZP.zp_height();
            cb[68] = g_fBackFaceCullEpsilon;
            cb[69] = (g_fSilhoutteEpsilon > 0.99f) ? (0.99f) : (g_fSilhoutteEpsilon);
            cb[70] = g_fRangeScale;
            cb[71] = (float)g_uEdgeSize;
            cb[72] = g_fResolutionScale;
            cb[73] = ((g_fViewFrustumCullEpsilon * 2.0f) - 1.0f) * g_v3AdaptiveTessParams[g_eMeshType][2];
            for (int i = 0; i < 16; i++)
            {
                cb[76 + i] = f4ViewFrustumPlanes[i];
            }
            ZP.zp_buffer_update_f32(g_pcbPNTriangles, 0, cb, cb.Length);

            bool bTessellation = g_TessellationCheck.Checked;
            bool bTextured = g_TexturedCheck.Checked && g_bTexturedEnabled;
            bool bWireframe = g_WireframeCheck.Checked;
            int switches = CreateHullShader();

            bool bOverrideDiffuse = (g_eMeshType == MESH_TYPE_USER) && (0 != g_pDiffuseTextureSRV);
            int lastDiffuse = g_pDiffuseTextureSRV;

            ZP.zp_pass_window(0.176f, 0.196f, 0.667f, 0.0f, 1.0f);
            ZP.zp_pass_open();
            ZP.zp_bind_uniform_buffer(0, g_pcbPNTriangles, 0, CB_PNTRIANGLES_FLOATS * 4);
            for (int iMesh = 0; iMesh < GetNumMeshes(g_eMeshType); iMesh++)
            {
                RenderMesh(g_SceneMesh[g_eMeshType], iMesh, bTessellation, bWireframe, bTextured, switches, bOverrideDiffuse, ref lastDiffuse);
            }
            ZP.zp_pass_close();

            frame++;
            if (frames > 0 && frame >= frames)
            {
                if (shot != null && !ZP.zp_screenshot(shot))
                {
                    Console.WriteLine("PNTriangles11: " + Error());
                    status = 1;
                }
                ZP.zp_set_should_close(true);
            }
            ZP.zp_frame_end();
            ZP.zp_present();
        }

        foreach (KeyValuePair<int, int> entry in g_Pipelines)
        {
            if (entry.Value != 0)
            {
                ZP.zp_pipeline_destroy(entry.Value);
            }
        }
        g_Pipelines.Clear();
        for (int i = 0; i < MESH_TYPE_MAX; i++)
        {
            if (i != MESH_TYPE_USER || g_bUserMesh)
            {
                g_SceneMesh[i].Destroy();
            }
        }
        if (g_pDiffuseTextureSRV != 0) ZP.zp_texture_destroy(g_pDiffuseTextureSRV);
        ZP.zp_texture_destroy(g_pBlackTexture);
        ZP.zp_sampler_destroy(g_pSampleLinear);
        ZP.zp_buffer_destroy(g_pcbPNTriangles);
        ZP.zp_shader_destroy(g_pTexturedScenePS);
        ZP.zp_shader_destroy(g_pScenePS);
        ZP.zp_shader_destroy(g_pPNTrianglesDS);
        ZP.zp_shader_destroy(g_pPNTrianglesHS);
        ZP.zp_shader_destroy(g_pSceneWithTessellationVS);
        ZP.zp_shader_destroy(g_pSceneVS);
        ZP.zp_close();
        return status;
    }
}
