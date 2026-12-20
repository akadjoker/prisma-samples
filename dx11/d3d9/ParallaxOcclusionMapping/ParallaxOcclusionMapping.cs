// Ported from DirectX SDK Samples Direct3D9 ParallaxOcclusionMapping (ParallaxOcclusionMapping.cpp and .fx; MIT, Microsoft; ATI Research, Natalya Tatarchuk):
// parallax occlusion mapping, bump mapping and parallax mapping with offset limiting on a disc, with the direction arrow of the DXUT light widget.
// Run: prisma_cs run --lib external/prisma/bindings/zenc/ZPrisma.cs --lib dx11/common/{DxMath,Camera,Controls,Jpeg,Inflate,XMesh,Tga,Bmp}.cs
//      dx11/d3d9/ParallaxOcclusionMapping/ParallaxOcclusionMapping.cs <gl|vulkan|d3d12> [frames N] [time T] [--shot file.png] [options]
// (dx11/tools/run.sh ParallaxOcclusionMapping <backend> does this). Options: tech <pom|bump|pm>, texture <0-6>, shadows <0|1>, specular <0|1>,
// height <0-10>, exponent <8-130>, minsamples <8-130>, maxsamples <8-130>, visualize <lod|mip>.

static class ParallaxOcclusionMapping
{
    static ModelViewerCamera g_Camera = new ModelViewerCamera();
    static DirectionWidget g_LightControl = new DirectionWidget();

    const int s_iNUM_TEXTURES = 7;
    const int s_iDECL_SIZE = 56;

    // POM_TEXTURE_IDS
    const int POM_STONES = 0;
    const int POM_ROCKS = 1;
    const int POM_WALL = 2;
    const int POM_FOUR_BUMPS = 3;
    const int POM_BUMPS = 4;
    const int POM_DENTS = 5;
    const int POM_SAINT = 6;

    // TECHNIQUE_IDS
    const int POM = 0;
    const int BUMPMAP = 1;
    const int PM = 2;

    static int g_nCurrentTextureID = POM_STONES;
    static int g_nCurrentTechniqueID = POM;

    static string[] g_strBaseTextureNames = new string[] { "stones.bmp", "rocks.jpg", "wall.jpg", "wood.jpg", "concrete.bmp", "concrete.bmp", "wood.jpg" };
    static string[] g_strNMHTextureNames = new string[] { "stones_NM_height.tga", "rocks_NM_height.tga", "wall_NM_height.tga", "four_NM_height.tga",
        "bump_NM_height.tga", "dent_NM_height.tga", "saint_NM_height.tga" };

    static int[] g_pBaseTextures = new int[s_iNUM_TEXTURES];
    static int[] g_pNMHTextures = new int[s_iNUM_TEXTURES];

    static float[] g_mWorldFix;
    static float g_fLightScale = 1.0f;

    // UI scalar parameters
    const int s_iSliderMin = 8;
    const int s_iSliderMax = 130;
    static int g_iHeightScaleSliderMin = 0;
    static int g_iHeightScaleSliderMax = 100;
    static float g_fHeightScaleUIScale = 100.0f;

    // Material properties parameters
    static float[] g_colorMtrlDiffuse = new float[] { 1.0f, 1.0f, 1.0f, 1.0f };
    static float[] g_colorMtrlAmbient = new float[] { 0.35f, 0.35f, 0.35f, 0.0f };
    static float[] g_colorMtrlSpecular = new float[] { 1.0f, 1.0f, 1.0f, 1.0f };

    static float g_fSpecularExponent = 60.0f;
    static float g_fBaseTextureRepeat = 1.0f;

    static bool g_bVisualizeLOD = false;
    static bool g_bVisualizeMipLevel = false;
    static bool g_bDisplayShadows = true;
    static bool g_bAddSpecular = true;

    static int g_nLODThreshold = 3;
    static int g_nMinSamples = 8;
    static int g_nMaxSamples = 50;
    static float g_fShadowSoftening = 0.58f;
    static float g_fHeightScale = 0.0f;

    // the controls of the dialog, reached by keys here
    static Slider g_HeightScaleSlider = new Slider(0, 10, 0);
    static Slider g_SpecularExponentSlider = new Slider(s_iSliderMin, s_iSliderMax, 60);
    static Slider g_MinSamplesSlider = new Slider(s_iSliderMin, s_iSliderMax, 8);
    static Slider g_MaxSamplesSlider = new Slider(s_iSliderMin, s_iSliderMax, 50);

    static bool failed = false;
    static int g_nWidth = 800;
    static int g_nHeight = 600;

    static int plPOM = 0;
    static int plBumpMap = 0;
    static int plPM = 0;
    static int plArrow = 0;
    static int vbMesh = 0;
    static int ibMesh = 0;
    static int meshIndexCount = 0;
    static int vbArrow = 0;
    static int ibArrow = 0;
    static int arrowIndexCount = 0;
    static int cbScene = 0;
    static int cbArrow = 0;
    static int sampler = 0;

    // GPU time of the two draws of the frame (acrescento nosso, as in the other samples)
    static int qArrow = 0;
    static int qScene = 0;
    static double[] times = new double[2];
    static int[] timeSamples = new int[2];
    static int[] timeQueries = new int[2];

    static void BeginQuery(int query)
    {
        if (query != 0) ZP.zp_query_begin(query);
    }

    static void EndQuery(int query)
    {
        if (query != 0) ZP.zp_query_end(query);
    }

    static void CollectTimes()
    {
        timeQueries[0] = qArrow;
        timeQueries[1] = qScene;
        for (int i = 0; i < 2; i++)
        {
            if (timeQueries[i] != 0)
            {
                double ns = ZP.zp_query_result(timeQueries[i], true);
                if (ns >= 0.0)
                {
                    times[i] += ns;
                    timeSamples[i]++;
                }
            }
        }
    }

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

    static int Shader(string dir, string name)
    {
        int shader = ZP.zp_shader_load(dir + "/shaders/" + name + ".zps");
        if (shader == 0)
        {
            failed = true;
        }
        return shader;
    }

    static int MakeScenePipeline(int vs, int fs, string name)
    {
        ZP.zp_pipeline_begin(vs, fs);
        // the declaration of LoadMesh: position, texture coordinate, normal, tangent, binormal
        ZP.zp_pipeline_vertex_buffer(0, s_iDECL_SIZE, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT2, 12, 0);
        ZP.zp_pipeline_attribute(2, ZP.ZP_VERTEX_FLOAT3, 20, 0);
        ZP.zp_pipeline_attribute(3, ZP.ZP_VERTEX_FLOAT3, 32, 0);
        ZP.zp_pipeline_attribute(4, ZP.ZP_VERTEX_FLOAT3, 44, 0);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLES);
        // the render states of a Direct3D 9 device: D3DCULL_CCW culls the counter clockwise faces, D3DCMP_LESSEQUAL, no blending
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS_EQUAL);
        ZP.zp_pipeline_targets_window();
        return ZP.zp_pipeline_make(name);
    }

    static int LoadTexture(string path)
    {
        if (path.EndsWith(".jpg"))
        {
            return Jpeg.LoadTexture(path, false);
        }
        if (path.EndsWith(".bmp"))
        {
            return RgbaTexture.Create(Bmp.Load(path), false);
        }
        return RgbaTexture.Create(Tga.Load(path), false);
    }

    // Select a pair of base and normal map / height map textures to use and setup related height map range parameters, given a texture index
    static void SetPOMTextures(int iTextureIndex)
    {
        g_nCurrentTextureID = iTextureIndex;

        // Setup height map range slider parameters (need to be setup per-texture, as very height-map specific):
        switch (iTextureIndex)
        {
            case POM_STONES:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 100.0f;
                g_fHeightScale = 0.02f;
                g_fSpecularExponent = 60.0f;
                g_fBaseTextureRepeat = 1.0f;
                g_nMinSamples = 8;
                g_nMaxSamples = 50;
                break;
            case POM_ROCKS:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 100.0f;
                g_fHeightScale = 0.1f;
                g_fSpecularExponent = 100.0f;
                g_fBaseTextureRepeat = 1.0f;
                g_nMinSamples = 8;
                g_nMaxSamples = 100;
                break;
            case POM_WALL:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 100.0f;
                g_fHeightScale = 0.06f;
                g_fSpecularExponent = 60.0f;
                g_fBaseTextureRepeat = 1.0f;
                g_nMinSamples = 8;
                g_nMaxSamples = 50;
                break;
            case POM_FOUR_BUMPS:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 10.0f;
                g_fHeightScale = 0.2f;
                g_fSpecularExponent = 100.0f;
                g_fBaseTextureRepeat = 1.0f;
                g_nMinSamples = 12;
                g_nMaxSamples = 100;
                break;
            case POM_BUMPS:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 10.0f;
                g_fHeightScale = 0.2f;
                g_fSpecularExponent = 100.0f;
                g_fBaseTextureRepeat = 4.0f;
                g_nMinSamples = 12;
                g_nMaxSamples = 100;
                break;
            case POM_DENTS:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 10.0f;
                g_fHeightScale = 0.2f;
                g_fSpecularExponent = 100.0f;
                g_fBaseTextureRepeat = 4.0f;
                g_nMinSamples = 12;
                g_nMaxSamples = 100;
                break;
            case POM_SAINT:
                g_iHeightScaleSliderMin = 0;
                g_iHeightScaleSliderMax = 10;
                g_fHeightScaleUIScale = 100.0f;
                g_fHeightScale = 0.08f;
                g_fSpecularExponent = 100.0f;
                g_fBaseTextureRepeat = 1.0f;
                g_nMinSamples = 12;
                g_nMaxSamples = 100;
                break;
        }
    }

    // InitApp: the light control and the slider values that the dialog is created with
    static void InitApp()
    {
        g_LightControl.SetLightDirection(DxMath.XMVectorSet(MathF.Sin(DxMath.XM_PI * 2.0f - DxMath.XM_PI / 6.0f), 0.0f, -MathF.Cos(DxMath.XM_PI * 2.0f - DxMath.XM_PI / 6.0f), 0.0f));
        g_fLightScale = 1.0f;

        // Initialize POM textures and height map parameters:
        SetPOMTextures(POM_STONES);
        SyncSliders();
    }

    // SwitchPOMTextures: the sliders take the bounds and the values of the new texture pair (SetValue does not raise the slider event, so the parameters stay)
    static void SyncSliders()
    {
        g_HeightScaleSlider.Min = g_iHeightScaleSliderMin;
        g_HeightScaleSlider.Max = g_iHeightScaleSliderMax;
        g_HeightScaleSlider.Value = (int)(g_fHeightScale * g_fHeightScaleUIScale);
        g_SpecularExponentSlider.Value = (int)g_fSpecularExponent;
        g_MinSamplesSlider.Value = g_nMinSamples;
        g_MaxSamplesSlider.Value = g_nMaxSamples;
    }

    // OnD3D9CreateDevice, LoadMesh
    static bool OnCreateDevice(string dir)
    {
        string media = dir + "/../../media/";

        // Load the mesh: D3DXLoadMeshFromX, then the clone to the declaration of LoadMesh (the normals are in the file, the tangents are not)
        XMeshData disc = XFile.Load(media + "ParallaxOcclusionMapping/Disc.x");
        if (disc == null)
        {
            Console.WriteLine("ParallaxOcclusionMapping: " + XFile.Error);
            return false;
        }
        if (disc.Normals == null || disc.TexCoords == null)
        {
            Console.WriteLine("ParallaxOcclusionMapping: Disc.x needs normals and texture coordinates");
            return false;
        }
        float[] tangents;
        float[] binormals;
        XMeshTools.ComputeTangentFrame(disc.Positions, disc.Normals, disc.TexCoords, disc.TexCoordSize, disc.Indices, out tangents, out binormals);
        float[] vertices = new float[disc.VertexCount * (s_iDECL_SIZE / 4)];
        for (int i = 0; i < disc.VertexCount; i++)
        {
            int o = i * (s_iDECL_SIZE / 4);
            for (int c = 0; c < 3; c++)
            {
                vertices[o + c] = disc.Positions[i * 3 + c];
                vertices[o + 5 + c] = disc.Normals[i * 3 + c];
                vertices[o + 8 + c] = tangents[i * 3 + c];
                vertices[o + 11 + c] = binormals[i * 3 + c];
            }
            vertices[o + 3] = disc.TexCoords[i * 2];
            vertices[o + 4] = disc.TexCoords[i * 2 + 1];
        }
        vbMesh = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, vertices.Length * 4);
        ZP.zp_buffer_update_f32(vbMesh, 0, vertices, vertices.Length);
        meshIndexCount = disc.Indices.Length;
        ushort[] indices = new ushort[meshIndexCount];
        for (int i = 0; i < meshIndexCount; i++)
        {
            indices[i] = (ushort)disc.Indices[i];
        }
        ibMesh = ZP.zp_buffer_create(ZP.ZP_BUFFER_INDEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, meshIndexCount * 2);
        ZP.zp_buffer_update_u16(ibMesh, 0, indices, meshIndexCount);

        float[] vCenter = new float[3];
        float fObjectRadius = XMeshTools.ComputeBoundingSphere(disc.Positions, vCenter);

        // Align the starting frame of the mesh to be slightly toward the viewer yet to see the grazing angles:
        g_mWorldFix = DxMath.XMMatrixTranslation(-vCenter[0], -vCenter[1], -vCenter[2]);
        g_mWorldFix = DxMath.XMMatrixMultiply(g_mWorldFix, DxMath.XMMatrixRotationY(-DxMath.XM_PI / 3.0f));
        g_mWorldFix = DxMath.XMMatrixMultiply(g_mWorldFix, DxMath.XMMatrixRotationX(DxMath.XM_PI / 3.0f));

        // CDXUTDirectionWidget::StaticOnD3D9CreateDevice: the arrow mesh (DXUTCreateArrowMeshFromInternalArray), drawn by subset
        XMeshData arrow = XFile.Load(media + "DXUT/arrow.x");
        if (arrow == null)
        {
            Console.WriteLine("ParallaxOcclusionMapping: " + XFile.Error);
            return false;
        }
        float[] arrowVertices = new float[arrow.VertexCount * 6];
        for (int i = 0; i < arrow.VertexCount; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                arrowVertices[i * 6 + c] = arrow.Positions[i * 3 + c];
                arrowVertices[i * 6 + 3 + c] = arrow.Normals[i * 3 + c];
            }
        }
        vbArrow = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, arrowVertices.Length * 4);
        ZP.zp_buffer_update_f32(vbArrow, 0, arrowVertices, arrowVertices.Length);
        // DrawSubset( 0 ) then DrawSubset( 1 ): the faces in the order of their material
        arrowIndexCount = arrow.Indices.Length;
        ushort[] arrowIndices = new ushort[arrowIndexCount];
        int at = 0;
        for (int m = 0; m < arrow.Materials.Length; m++)
        {
            for (int f = 0; f < arrow.FaceCount; f++)
            {
                if (arrow.FaceMaterial[f] == m)
                {
                    arrowIndices[at++] = (ushort)arrow.Indices[f * 3];
                    arrowIndices[at++] = (ushort)arrow.Indices[f * 3 + 1];
                    arrowIndices[at++] = (ushort)arrow.Indices[f * 3 + 2];
                }
            }
        }
        ibArrow = ZP.zp_buffer_create(ZP.ZP_BUFFER_INDEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, arrowIndexCount * 2);
        ZP.zp_buffer_update_u16(ibArrow, 0, arrowIndices, arrowIndexCount);
        g_LightControl.SetRadius(fObjectRadius);

        int vsScene = Shader(dir, "RenderSceneVS.vert");
        int fsPOM = Shader(dir, "ParallaxOcclusionMapping.frag");
        int fsBump = Shader(dir, "BumpMap.frag");
        int fsPM = Shader(dir, "ParallaxMapping.frag");
        int vsArrow = Shader(dir, "Arrow.vert");
        int fsArrow = Shader(dir, "Arrow.frag");
        if (failed)
        {
            return false;
        }
        plPOM = MakeScenePipeline(vsScene, fsPOM, "RenderSceneWithPOM");
        plBumpMap = MakeScenePipeline(vsScene, fsBump, "RenderSceneWithBumpMap");
        plPM = MakeScenePipeline(vsScene, fsPM, "RenderSceneWithPM");

        ZP.zp_pipeline_begin(vsArrow, fsArrow);
        ZP.zp_pipeline_vertex_buffer(0, 24, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT3, 12, 0);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLES);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS_EQUAL);
        ZP.zp_pipeline_targets_window();
        plArrow = ZP.zp_pipeline_make("RenderWith1LightNoTexture");

        cbScene = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 288);
        cbArrow = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 176);

        // tBase and tNormalHeightMap: MipFilter, MinFilter and MagFilter LINEAR, the default WRAP addressing, no anisotropy
        sampler = ZP.zp_sampler_create(ZP.ZP_FILTER_LINEAR, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, 1.0f, -1);

        // Load all textures used by the program from disk (D3DXCreateTextureFromFileEx with the whole mip chain); the file shared by two pairs is loaded once
        Dictionary<string, int> loaded = new Dictionary<string, int>();
        for (int iTextureIndex = POM_STONES; iTextureIndex < s_iNUM_TEXTURES; iTextureIndex++)
        {
            string[] names = new string[] { g_strBaseTextureNames[iTextureIndex], g_strNMHTextureNames[iTextureIndex] };
            for (int k = 0; k < 2; k++)
            {
                int texture;
                if (!loaded.TryGetValue(names[k], out texture))
                {
                    texture = LoadTexture(media + "ParallaxOcclusionMapping/" + names[k]);
                    if (texture == 0)
                    {
                        Console.WriteLine("ParallaxOcclusionMapping: cannot load " + names[k]);
                        return false;
                    }
                    loaded[names[k]] = texture;
                }
                if (k == 0)
                {
                    g_pBaseTextures[iTextureIndex] = texture;
                }
                else
                {
                    g_pNMHTextures[iTextureIndex] = texture;
                }
            }
        }

        // Setup the camera's view parameters
        float[] vecEye = DxMath.XMVectorSet(0.0f, 0.0f, -15.0f, 0.0f);
        float[] vecAt = DxMath.XMVectorSet(0.0f, 0.0f, 0.0f, 0.0f);
        g_Camera.SetViewParams(vecEye, vecAt);
        g_Camera.SetRadius(fObjectRadius * 3.0f, fObjectRadius * 0.5f, fObjectRadius * 10.0f);

        return !failed && plPOM != 0 && plBumpMap != 0 && plPM != 0 && plArrow != 0 && vbMesh != 0 && ibMesh != 0 && vbArrow != 0 && ibArrow != 0 && cbScene != 0 &&
               cbArrow != 0 && sampler != 0;
    }

    // OnD3D9ResetDevice
    static void OnResetDevice()
    {
        g_nWidth = ZP.zp_width();
        g_nHeight = ZP.zp_height();
        g_LightControl.SetWindow(g_nWidth, g_nHeight);

        // Setup the camera's projection parameters
        float fAspectRatio = g_nWidth / (float)g_nHeight;
        g_Camera.SetProjParams(DxMath.XM_PI / 4.0f, fAspectRatio, 0.1f, 5000.0f);
        g_Camera.SetWindow(g_nWidth, g_nHeight);
        g_Camera.SetButtonMasks(ModelViewerCamera.MOUSE_LEFT_BUTTON, ModelViewerCamera.MOUSE_WHEEL, ModelViewerCamera.MOUSE_MIDDLE_BUTTON);
    }

    static float[] Normalize3(float[] v)
    {
        return DxMath.XMVector3Normalize(DxMath.XMVectorSet(v[0], v[1], v[2], 0.0f));
    }

    // OnFrameRender, without the HUD and the text
    static void OnFrameRender()
    {
        // Get the projection & view matrix from the camera class
        float[] mWorld = DxMath.XMMatrixMultiply(g_mWorldFix, g_Camera.GetWorldMatrix());
        float[] mProjection = g_Camera.GetProjMatrix();
        float[] mView = g_Camera.GetViewMatrix();
        float[] mWorldViewProjection = DxMath.XMMatrixMultiply(DxMath.XMMatrixMultiply(mWorld, mView), mProjection);

        // Get camera position:
        float[] vTemp = g_Camera.GetEyePt();

        // The half pixel of Direct3D 9: the whole picture moves half a pixel right and down
        float offsetX = 1.0f / g_nWidth;
        float offsetY = -1.0f / g_nHeight;

        // Render the light arrow so the user can visually see the light dir: OnRender9( color, view, projection, eye ), the arrow is lit from the eye
        float[] arrowWorld = g_LightControl.GetArrowWorld(mView);
        float[] arrowWvp = DxMath.XMMatrixMultiply(DxMath.XMMatrixMultiply(arrowWorld, mView), mProjection);
        float[] vEyePt = Normalize3(vTemp);
        float[] arrow = new float[44];
        for (int i = 0; i < 16; i++)
        {
            arrow[i] = arrowWvp[i];
            arrow[16 + i] = arrowWorld[i];
        }
        // arrowColor = D3DXCOLOR( 1, 1, 0, 1 )
        arrow[32] = 1.0f;
        arrow[33] = 1.0f;
        arrow[34] = 0.0f;
        arrow[35] = 1.0f;
        arrow[36] = vEyePt[0];
        arrow[37] = vEyePt[1];
        arrow[38] = vEyePt[2];
        arrow[40] = offsetX;
        arrow[41] = offsetY;
        ZP.zp_buffer_update_f32(cbArrow, 0, arrow, 44);

        float[] vLightDir = g_LightControl.GetLightDirection();

        // The effect's variables
        float[] scene = new float[72];
        for (int i = 0; i < 16; i++)
        {
            scene[i] = mWorldViewProjection[i];
            scene[16 + i] = mWorld[i];
        }
        scene[32] = vTemp[0];
        scene[33] = vTemp[1];
        scene[34] = vTemp[2];
        scene[35] = 1.0f;
        scene[36] = vLightDir[0];
        scene[37] = vLightDir[1];
        scene[38] = vLightDir[2];
        for (int i = 0; i < 4; i++)
        {
            scene[40 + i] = g_colorMtrlAmbient[i];
            scene[44 + i] = g_colorMtrlDiffuse[i];
            scene[48 + i] = g_colorMtrlSpecular[i];
        }
        // g_vTextureDims is never set by the sample: it stays zero, so the mip level that the shader computes is always 0
        scene[52] = 0.0f;
        scene[53] = 0.0f;
        scene[56] = g_fSpecularExponent;
        scene[57] = g_fBaseTextureRepeat;
        scene[58] = g_fHeightScale;
        scene[59] = g_fShadowSoftening;
        int[] ints = new int[8];
        ints[0] = g_nLODThreshold;
        ints[1] = g_nMinSamples;
        ints[2] = g_nMaxSamples;
        ints[3] = g_bAddSpecular ? 1 : 0;
        ints[4] = g_bVisualizeLOD ? 1 : 0;
        ints[5] = g_bVisualizeMipLevel ? 1 : 0;
        ints[6] = g_bDisplayShadows ? 1 : 0;
        for (int i = 0; i < 8; i++)
        {
            scene[60 + i] = BitConverter.Int32BitsToSingle(ints[i]);
        }
        scene[68] = offsetX;
        scene[69] = offsetY;
        ZP.zp_buffer_update_f32(cbScene, 0, scene, 72);

        // Clear the render target and the zbuffer: D3DXCOLOR( 0.0f, 0.25f, 0.25f, 0.55f ), 1.0f
        ZP.zp_pass_window(0.0f, 0.25f, 0.25f, 0.55f, 1.0f);
        ZP.zp_pass_open();

        BeginQuery(qArrow);
        ZP.zp_bind_pipeline(plArrow);
        ZP.zp_bind_uniform_buffer(0, cbArrow, 0, 176);
        ZP.zp_bind_vertex_buffer(0, vbArrow, 0);
        ZP.zp_bind_index_buffer(ibArrow);
        ZP.zp_draw_indexed(arrowIndexCount, 0, 1, 0, 0);
        EndQuery(qArrow);

        // Render the scene: the technique of g_nCurrentTechniqueID
        int pipeline = plPOM;
        if (g_nCurrentTechniqueID == BUMPMAP)
        {
            pipeline = plBumpMap;
        }
        else if (g_nCurrentTechniqueID == PM)
        {
            pipeline = plPM;
        }
        BeginQuery(qScene);
        ZP.zp_bind_pipeline(pipeline);
        ZP.zp_bind_uniform_buffer(0, cbScene, 0, 288);
        ZP.zp_bind_texture(0, g_pBaseTextures[g_nCurrentTextureID], sampler);
        ZP.zp_bind_texture(1, g_pNMHTextures[g_nCurrentTextureID], sampler);
        ZP.zp_bind_vertex_buffer(0, vbMesh, 0);
        ZP.zp_bind_index_buffer(ibMesh);
        ZP.zp_draw_indexed(meshIndexCount, 0, 1, 0, 0);
        EndQuery(qScene);

        ZP.zp_pass_close();
    }

    static string[] techniqueNames = new string[] { "Parallax Occlusion Mapping", "Bump Mapping", "Parallax Mapping with Offset Limiting" };
    static string[] textureNames = new string[] { "Stones", "Rocks", "Wall", "Sphere, Triangle, Torus, Pyramid", "Bumps", "Dents", "Relief" };

    static void PrintState()
    {
        Console.WriteLine("Technique: " + techniqueNames[g_nCurrentTechniqueID] + ", textures: " + textureNames[g_nCurrentTextureID] + ", height scale: " +
                          g_fHeightScale.ToString("F2") + ", shadows: " + (g_bDisplayShadows ? "ON" : "OFF") + ", specular: " + (g_bAddSpecular ? "ON" : "OFF") +
                          ", specular exponent: " + g_fSpecularExponent.ToString("F0") + ", samples: " + g_nMinSamples + " to " + g_nMaxSamples);
    }

    // OnGUIEvent for the controls that the dialog has; the keys are listed in the README
    static void HandleControls()
    {
        bool changed = false;
        if (Keys.Down(Keys.KEY_O))
        {
            g_nCurrentTechniqueID = (g_nCurrentTechniqueID + 1) % 3;
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_N))
        {
            // the texture combo box: SwitchPOMTextures
            SetPOMTextures((g_nCurrentTextureID + 1) % s_iNUM_TEXTURES);
            SyncSliders();
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_C))
        {
            g_bDisplayShadows = !g_bDisplayShadows;
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_P))
        {
            g_bAddSpecular = !g_bAddSpecular;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_1) && g_HeightScaleSlider.Value > g_HeightScaleSlider.Min)
        {
            g_HeightScaleSlider.Value--;
            g_fHeightScale = g_HeightScaleSlider.Value / g_fHeightScaleUIScale;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_2) && g_HeightScaleSlider.Value < g_HeightScaleSlider.Max)
        {
            g_HeightScaleSlider.Value++;
            g_fHeightScale = g_HeightScaleSlider.Value / g_fHeightScaleUIScale;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_3) && g_SpecularExponentSlider.Value > g_SpecularExponentSlider.Min)
        {
            g_SpecularExponentSlider.Value--;
            g_fSpecularExponent = (float)g_SpecularExponentSlider.Value;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_4) && g_SpecularExponentSlider.Value < g_SpecularExponentSlider.Max)
        {
            g_SpecularExponentSlider.Value++;
            g_fSpecularExponent = (float)g_SpecularExponentSlider.Value;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_5) && g_MinSamplesSlider.Value > g_MinSamplesSlider.Min)
        {
            g_MinSamplesSlider.Value--;
            g_nMinSamples = g_MinSamplesSlider.Value;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_6) && g_MinSamplesSlider.Value < g_MinSamplesSlider.Max)
        {
            g_MinSamplesSlider.Value++;
            g_nMinSamples = g_MinSamplesSlider.Value;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_7) && g_MaxSamplesSlider.Value > g_MaxSamplesSlider.Min)
        {
            g_MaxSamplesSlider.Value--;
            g_nMaxSamples = g_MaxSamplesSlider.Value;
            changed = true;
        }
        if (Keys.Down(Keys.KEY_8) && g_MaxSamplesSlider.Value < g_MaxSamplesSlider.Max)
        {
            g_MaxSamplesSlider.Value++;
            g_nMaxSamples = g_MaxSamplesSlider.Value;
            changed = true;
        }
        if (changed)
        {
            PrintState();
        }
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        string shot = null;
        InitApp();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "time" && i + 1 < args.Length) i++;
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
            else if (args[i] == "tech" && i + 1 < args.Length)
            {
                string t = args[++i];
                g_nCurrentTechniqueID = t == "bump" ? BUMPMAP : (t == "pm" ? PM : POM);
            }
            else if (args[i] == "texture" && i + 1 < args.Length)
            {
                int id = int.Parse(args[++i]);
                if (id >= 0 && id < s_iNUM_TEXTURES)
                {
                    SetPOMTextures(id);
                    SyncSliders();
                }
            }
            else if (args[i] == "shadows" && i + 1 < args.Length) g_bDisplayShadows = int.Parse(args[++i]) != 0;
            else if (args[i] == "specular" && i + 1 < args.Length) g_bAddSpecular = int.Parse(args[++i]) != 0;
            else if (args[i] == "height" && i + 1 < args.Length)
            {
                g_HeightScaleSlider.Value = Math.Max(g_HeightScaleSlider.Min, Math.Min(g_HeightScaleSlider.Max, int.Parse(args[++i])));
                g_fHeightScale = g_HeightScaleSlider.Value / g_fHeightScaleUIScale;
            }
            else if (args[i] == "exponent" && i + 1 < args.Length)
            {
                g_SpecularExponentSlider.Value = Math.Max(s_iSliderMin, Math.Min(s_iSliderMax, int.Parse(args[++i])));
                g_fSpecularExponent = (float)g_SpecularExponentSlider.Value;
            }
            else if (args[i] == "minsamples" && i + 1 < args.Length)
            {
                g_MinSamplesSlider.Value = Math.Max(s_iSliderMin, Math.Min(s_iSliderMax, int.Parse(args[++i])));
                g_nMinSamples = g_MinSamplesSlider.Value;
            }
            else if (args[i] == "maxsamples" && i + 1 < args.Length)
            {
                g_MaxSamplesSlider.Value = Math.Max(s_iSliderMin, Math.Min(s_iSliderMax, int.Parse(args[++i])));
                g_nMaxSamples = g_MaxSamplesSlider.Value;
            }
            else if (args[i] == "visualize" && i + 1 < args.Length)
            {
                string v = args[++i];
                g_bVisualizeLOD = v == "lod";
                g_bVisualizeMipLevel = v == "mip";
            }
        }

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "Parallax Occlusion Mapping", g_nWidth, g_nHeight, false))
        {
            Console.WriteLine("ParallaxOcclusionMapping: " + Error());
            return 1;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        if (!OnCreateDevice(dir))
        {
            Console.WriteLine("ParallaxOcclusionMapping: " + Error());
            ZP.zp_close();
            return 1;
        }
        OnResetDevice();
        if (ZP.zp_caps_timer_queries())
        {
            qArrow = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qScene = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
        }
        PrintState();

        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

            // MsgProc: the light control and the camera see the mouse
            g_LightControl.Poll();
            g_Camera.Poll();
            HandleControls();
            // OnFrameMove
            g_Camera.FrameMove();

            OnFrameRender();

            frame++;
            if (frames > 0 && frame >= frames)
            {
                if (shot != null && !ZP.zp_screenshot(shot))
                {
                    Console.WriteLine("ParallaxOcclusionMapping: " + Error());
                    status = 1;
                }
                ZP.zp_set_should_close(true);
            }
            ZP.zp_frame_end();
            ZP.zp_present();

            if (frames > 0 && frame > 1)
            {
                CollectTimes();
            }
        }

        if (frames > 0 && status == 0)
        {
            string[] names = new string[] { "arrow", "scene" };
            for (int i = 0; i < 2; i++)
            {
                if (timeSamples[i] > 0)
                {
                    Console.WriteLine($"GPU time of the {names[i]} pass: {times[i] / timeSamples[i] / 1000000.0:F3} ms per frame ({timeSamples[i]} frames)");
                }
            }
        }

        ZP.zp_close();
        return status;
    }
}
