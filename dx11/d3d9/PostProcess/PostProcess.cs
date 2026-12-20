// Ported from DirectX SDK Samples Direct3D9 PostProcess (PostProcess.cpp, Scene.fx and the PP_*.fx effects; MIT, Microsoft):
// a scene (the dwarf, or the skull with an environment map) is drawn with a skybox into three render targets (colour, view space normal, view space position), then a list
// of post-process effects is applied to it, each one a pixel shader over a screen quad that reads the result of the one before.
// Run: prisma_cs run --lib external/prisma/bindings/zenc/ZPrisma.cs --lib dx11/common/{DxMath,Dds,Camera,Controls,Inflate,XMesh}.cs
//      dx11/d3d9/PostProcess/PostProcess.cs <gl|vulkan|d3d12> [frames N] [time T] [--shot file.png] [options]
// (dx11/tools/run.sh PostProcess <backend> does this). Options: scene <dwarf|skull>, pp <0|1>, preset <blur|bloom|dof|edge>, effects <list>, param <position> <0|1> <values>.
// The list of effects is names or numbers 0 to 16 separated by commas (see EffectKeys); param sets Parameter0 or Parameter1 of the effect at the position of the list.

class RenderTargetChain
{
    public int Next = 0;
    public bool FirstRender = true;
    public int[] Target = new int[2];

    public void Flip()
    {
        Next = 1 - Next;
    }

    public int GetPrevTarget()
    {
        return Target[1 - Next];
    }

    public int GetNextTarget()
    {
        return Target[Next];
    }

    public int GetNextSource()
    {
        return Target[1 - Next];
    }
}

class PPInstance
{
    public float[] Param = new float[8];
    public int FxIndex = -1;
}

class SubsetRange
{
    public int FirstIndex = 0;
    public int IndexCount = 0;
    public int Material = 0;
}

class SceneMesh
{
    public int Vb = 0;
    public int Ib = 0;
    public int IndexCount = 0;
    public SubsetRange[] Subsets;
    public int[] Textures;
    public float[] Center = new float[3];
    public float Radius = 1.0f;
}

static class PostProcess
{
    // PPCOUNT, NUM_PARAMS and RT_COUNT
    const int PPCOUNT = 17;
    const int NUM_PARAMS = 2;
    const int RT_COUNT = 3;
    const int MAX_ACTIVE = 32;

    // Name of the postprocess .fx files, and the shader file of each one
    static string[] g_aszFxFile = new string[]
    {
        "PP_ColorMonochrome", "PP_ColorInverse", "PP_ColorGBlurH", "PP_ColorGBlurV", "PP_ColorBloomH", "PP_ColorBloomV", "PP_ColorBrightPass", "PP_ColorToneMap",
        "PP_ColorEdgeDetect", "PP_ColorDownFilter4", "PP_ColorUpFilter4", "PP_ColorCombine", "PP_ColorCombine4", "PP_NormalEdgeDetect", "PP_DofCombine", "PP_NormalMap",
        "PP_PositionMap"
    };

    // Description of each postprocess supported
    static string[] g_aszPpDesc = new string[]
    {
        "[Color] Monochrome", "[Color] Inversion", "[Color] Gaussian Blur Horizontal", "[Color] Gaussian Blur Vertical", "[Color] Bloom Horizontal", "[Color] Bloom Vertical",
        "[Color] Bright Pass", "[Color] Tone Mapping", "[Color] Edge Detection", "[Color] Down Filter 4x", "[Color] Up Filter 4x", "[Color] Combine", "[Color] Combine 4x",
        "[Normal] Edge Detection", "DOF Combine", "Normal Map", "Position Map"
    };

    // the names that the command line and the keys accept
    static string[] EffectKeys = new string[]
    {
        "monochrome", "inverse", "blurh", "blurv", "bloomh", "bloomv", "brightpass", "tonemap", "edge", "down4", "up4", "combine", "combine4", "normaledge", "dof", "normalmap",
        "positionmap"
    };

    // the textures that each effect reads: 1 g_samSceneColor, 2 g_samSrcColor, 4 g_samSrcNormal, 8 g_samSrcPosition (the shaders bind them at slots 0 to 3)
    static int[] g_aTextures = new int[] { 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 4, 11, 4, 8 };

    // The kernel of each effect (ConvertPixelsToTexels): 0 none, 1 horizontal blur, 2 vertical blur, 3 the four neighbours, 4 the sixteen taps of the down filter
    static int[] g_aKernel = new int[] { 0, 0, 1, 2, 1, 2, 0, 0, 3, 4, 0, 0, 0, 3, 0, 0, 0 };

    // fScaleX and fScaleY of the pass annotation
    static float[] g_aScale = new float[] { 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f, 0.25f, 4.0f, 1.0f, 4.0f, 1.0f, 1.0f, 1.0f, 1.0f };

    // Parameter0Def and Parameter1Def of each technique (the number of changeable parameters is in g_aParamSize)
    static float[] g_aParamDef0 = new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
    static int[] g_aParamSize0 = new int[] { 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 4, 0, 0 };
    static string[] g_aParamName0 = new string[] { "", "", "", "", "BloomScale", "BloomScale", "Luminance", "Luminance", "", "", "", "", "", "", "FocalPlane", "", "" };

    static int g_nScene = 0;
    static bool g_bEnablePostProc = true;
    static List<PPInstance> g_Active = new List<PPInstance>();
    static int g_nAvailable = 0;

    static bool failed = false;
    static int g_nWidth = 640;
    static int g_nHeight = 480;

    static ModelViewerCamera g_Camera = new ModelViewerCamera();
    static float[] g_mMeshWorld;

    static SceneMesh[] g_SceneMesh = new SceneMesh[2];
    static int vbSky = 0;
    static int ibSky = 0;
    static int skyIndexCount = 0;
    static int g_pEnvTex = 0;
    static int texBlack = 0;

    static int plScene = 0;
    static int plEnvMap = 0;
    static int plSkyBox = 0;
    static int[] plPostProcess = new int[PPCOUNT];
    static int plNoLight = 0;
    static int cbMesh = 0;
    static int cbSky = 0;
    static int[] cbPostProcess = new int[MAX_ACTIVE + 2];
    static int samMesh = 0;
    static int samCube = 0;
    static int samPP = 0;
    static int samScene = 0;

    static int[] g_pSceneSave = new int[RT_COUNT];
    // g_TexFormat: A16B16G16R16F, or A8R8G8B8 when the device cannot render to a float format (OnCreateDevice, PostProcess.cpp l.856-861)
    static int g_TexFormat = ZP.ZP_FORMAT_RGBA16F;
    static RenderTargetChain[] g_RTChain = new RenderTargetChain[RT_COUNT];
    static int sceneDepth = 0;

    // GPU time of the scene, of the chain of effects and of the last quad (acrescento nosso, as in the other samples)
    static int qScene = 0;
    static int qChain = 0;
    static int qFinal = 0;
    static double[] times = new double[3];
    static int[] timeSamples = new int[3];
    static int[] timeQueries = new int[3];
    static float[] g_PPKernel = new float[PPCOUNT * 32];
    static float[] sceneData = new float[52];
    static float[] postProcessData = new float[96];
    static int[] ppSource = new int[RT_COUNT];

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
        timeQueries[0] = qScene;
        timeQueries[1] = qChain;
        timeQueries[2] = qFinal;
        for (int i = 0; i < 3; i++)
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

    static int Param0Size(int fx)
    {
        return g_aParamSize0[fx];
    }

    // CPProcInstance made by InsertEffect: the parameters take the defaults of the technique annotations
    static PPInstance NewInstance(int fx)
    {
        PPInstance inst = new PPInstance();
        inst.FxIndex = fx;
        if (fx == 4 || fx == 5)
        {
            inst.Param[0] = 1.5f;
        }
        else if (fx == 6 || fx == 7)
        {
            inst.Param[0] = 0.08f;
        }
        else if (fx == 14)
        {
            inst.Param[0] = 0.0f;
            inst.Param[1] = 0.0f;
            inst.Param[2] = 0.2f;
            inst.Param[3] = -0.6f;
        }
        return inst;
    }

    static void InsertEffect(int fx)
    {
        if (g_Active.Count < MAX_ACTIVE)
        {
            g_Active.Add(NewInstance(fx));
        }
    }

    static void ClearActiveList()
    {
        g_Active.Clear();
    }

    static void ApplyPreset(string name)
    {
        ClearActiveList();
        if (name == "blur")
        {
            InsertEffect(9);
            InsertEffect(2);
            InsertEffect(3);
            InsertEffect(2);
            InsertEffect(3);
            InsertEffect(10);
        }
        else if (name == "bloom")
        {
            InsertEffect(9);
            InsertEffect(9);
            InsertEffect(6);
            InsertEffect(4);
            InsertEffect(5);
            InsertEffect(4);
            InsertEffect(5);
            InsertEffect(10);
            InsertEffect(12);
        }
        else if (name == "dof")
        {
            InsertEffect(9);
            InsertEffect(2);
            InsertEffect(3);
            InsertEffect(2);
            InsertEffect(3);
            InsertEffect(10);
            InsertEffect(14);
        }
        else if (name == "edge")
        {
            InsertEffect(13);
            InsertEffect(9);
            InsertEffect(4);
            InsertEffect(5);
            InsertEffect(12);
        }
    }

    static int FindEffect(string key)
    {
        for (int i = 0; i < PPCOUNT; i++)
        {
            if (EffectKeys[i] == key)
            {
                return i;
            }
        }
        int n;
        if (int.TryParse(key, out n) && n >= 0 && n < PPCOUNT)
        {
            return n;
        }
        return -1;
    }

    static void PrintChain()
    {
        string s = "Post-processing: " + (g_bEnablePostProc ? "ON" : "OFF") + ", scene: " + (g_nScene == 0 ? "Dwarf" : "Skull") + ", active effects:";
        if (g_Active.Count == 0)
        {
            s += " none";
        }
        for (int i = 0; i < g_Active.Count; i++)
        {
            PPInstance inst = g_Active[i];
            s += (i == 0 ? " " : ", ") + g_aszPpDesc[inst.FxIndex];
            if (g_aParamSize0[inst.FxIndex] > 0)
            {
                s += " (" + g_aParamName0[inst.FxIndex] + " =";
                for (int c = 0; c < g_aParamSize0[inst.FxIndex]; c++)
                {
                    s += " " + inst.Param[c].ToString("F5");
                }
                s += ")";
            }
        }
        Console.WriteLine(s);
    }

    // The path of a texture of a mesh: the folder of the mesh first, then the media folder (CDXUTXFileMesh::CreateMaterials)
    static string FindTexture(string meshDir, string mediaDir, string name)
    {
        string fixedName = name.Replace('\\', '/');
        string path = meshDir + fixedName;
        if (File.Exists(path))
        {
            return path;
        }
        path = mediaDir + fixedName;
        if (File.Exists(path))
        {
            return path;
        }
        return null;
    }

    // D3DXLoadMeshFromX, OptimizeInplace( ATTRSORT ), CloneMesh to MESHVERT and D3DXComputeNormals when the file has none, CreateMaterials
    static SceneMesh LoadMesh(string meshPath, string mediaDir, Dictionary<string, int> loaded)
    {
        XMeshData data = XFile.Load(meshPath);
        if (data == null)
        {
            Console.WriteLine("PostProcess: " + XFile.Error);
            return null;
        }
        if (data.Positions.Length / 3 > 65535)
        {
            Console.WriteLine("PostProcess: " + meshPath + " has more vertices than 16 bit indices reach");
            return null;
        }
        float[] normals = data.Normals;
        if (normals == null)
        {
            normals = XMeshTools.ComputeNormals(data.Positions, data.Indices);
        }
        float[] vertices = new float[data.VertexCount * 8];
        for (int i = 0; i < data.VertexCount; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                vertices[i * 8 + c] = data.Positions[i * 3 + c];
                vertices[i * 8 + 3 + c] = normals[i * 3 + c];
            }
            if (data.TexCoords != null)
            {
                vertices[i * 8 + 6] = data.TexCoords[i * data.TexCoordSize];
                vertices[i * 8 + 7] = data.TexCoords[i * data.TexCoordSize + 1];
            }
        }
        SceneMesh mesh = new SceneMesh();
        mesh.Vb = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, vertices.Length * 4);
        ZP.zp_buffer_update_f32(mesh.Vb, 0, vertices, vertices.Length);

        // the faces sorted by their attribute, one subset per material
        int materialCount = data.Materials.Length;
        ushort[] indices = new ushort[data.Indices.Length];
        mesh.Subsets = new SubsetRange[materialCount];
        int at = 0;
        for (int m = 0; m < materialCount; m++)
        {
            SubsetRange range = new SubsetRange();
            range.FirstIndex = at;
            range.Material = m;
            for (int f = 0; f < data.FaceCount; f++)
            {
                if (data.FaceMaterial[f] == m)
                {
                    indices[at++] = (ushort)data.Indices[f * 3];
                    indices[at++] = (ushort)data.Indices[f * 3 + 1];
                    indices[at++] = (ushort)data.Indices[f * 3 + 2];
                }
            }
            range.IndexCount = at - range.FirstIndex;
            mesh.Subsets[m] = range;
        }
        mesh.IndexCount = at;
        mesh.Ib = ZP.zp_buffer_create(ZP.ZP_BUFFER_INDEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, indices.Length * 2);
        ZP.zp_buffer_update_u16(mesh.Ib, 0, indices, indices.Length);

        // CreateMaterials: a texture that cannot be found stays NULL (a Direct3D 9 sampler with no texture returns black)
        string meshDir = meshPath.Substring(0, meshPath.LastIndexOf('/') + 1);
        mesh.Textures = new int[materialCount];
        for (int m = 0; m < materialCount; m++)
        {
            mesh.Textures[m] = texBlack;
            string name = data.Materials[m].Texture;
            if (name != null && name.Length > 0)
            {
                string path = FindTexture(meshDir, mediaDir, name);
                if (path != null)
                {
                    int texture;
                    if (!loaded.TryGetValue(path, out texture))
                    {
                        texture = Dds.LoadWithMips(path);
                        loaded[path] = texture;
                    }
                    if (texture != 0)
                    {
                        mesh.Textures[m] = texture;
                    }
                }
            }
        }
        mesh.Radius = XMeshTools.ComputeBoundingSphere(data.Positions, mesh.Center);
        return mesh;
    }

    // Compute the translate and scale transform for the current mesh: ComputeMeshWorldMatrix
    static void ComputeMeshWorldMatrix(SceneMesh mesh)
    {
        g_mMeshWorld = DxMath.XMMatrixTranslation(-mesh.Center[0], -mesh.Center[1], -mesh.Center[2]);
        float[] m = DxMath.XMMatrixScaling(1.0f / mesh.Radius, 1.0f / mesh.Radius, 1.0f / mesh.Radius);
        g_mMeshWorld = DxMath.XMMatrixMultiply(g_mMeshWorld, m);
    }

    static int MakeScenePipeline(int vs, int fs, int stride, bool texture2D, string name)
    {
        ZP.zp_pipeline_begin(vs, fs);
        // MESHVERT (position, normal, texture coordinate) or SKYBOXVERT (position, texture coordinate of three components)
        ZP.zp_pipeline_vertex_buffer(0, stride, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        if (texture2D)
        {
            ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT3, 12, 0);
            ZP.zp_pipeline_attribute(2, ZP.ZP_VERTEX_FLOAT2, 24, 0);
        }
        else
        {
            ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT3, 12, 0);
        }
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLES);
        // the render states of a Direct3D 9 device: D3DCULL_CCW culls the counter clockwise faces, D3DCMP_LESSEQUAL, ZEnable true, no blending
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS_EQUAL);
        // one pass with three render targets of g_TexFormat
        for (int i = 0; i < RT_COUNT; i++)
        {
            ZP.zp_pipeline_target_color(i, g_TexFormat);
        }
        ZP.zp_pipeline_target_depth(ZP.ZP_FORMAT_DEPTH24_STENCIL8);
        return ZP.zp_pipeline_make(name);
    }

    static int MakeQuadPipeline(int vs, int fs, bool window, string name)
    {
        ZP.zp_pipeline_begin(vs, fs);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLE_STRIP);
        // D3DCULL_CCW: the strip of the quad is clockwise on the screen
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        // ZEnable = false
        ZP.zp_pipeline_depth(false, false, ZP.ZP_COMPARE_ALWAYS);
        if (window)
        {
            ZP.zp_pipeline_targets_window();
        }
        else
        {
            // the render target chains are D3DFMT_A8R8G8B8
            ZP.zp_pipeline_target_color(0, ZP.ZP_FORMAT_RGBA8);
        }
        return ZP.zp_pipeline_make(name);
    }

    // The kernels of the effects in pixels, divided by the size of the back buffer (CPostProcess::OnResetDevice, ConvertPixelsToTexels)
    static void ConvertPixelsToTexels(int width, int height)
    {
        for (int fx = 0; fx < PPCOUNT; fx++)
        {
            int kind = g_aKernel[fx];
            int count = kind == 1 || kind == 2 ? 13 : (kind == 3 ? 4 : (kind == 4 ? 16 : 0));
            for (int i = 0; i < count; i++)
            {
                float px = 0.0f;
                float py = 0.0f;
                if (kind == 1)
                {
                    px = (float)(i - 6);
                }
                else if (kind == 2)
                {
                    py = (float)(i - 6);
                }
                else if (kind == 3)
                {
                    // { 0, 1 }, { 1, 0 }, { 0, -1 }, { -1, 0 }
                    px = i == 1 ? 1.0f : (i == 3 ? -1.0f : 0.0f);
                    py = i == 0 ? 1.0f : (i == 2 ? -1.0f : 0.0f);
                }
                else
                {
                    // PixelCoordsDownFilter: x from 1.5 to -1.5, y from -1.5 to 1.5
                    px = 1.5f - (float)(i / 4);
                    py = -1.5f + (float)(i % 4);
                }
                g_PPKernel[fx * 32 + i * 2] = px / (float)width;
                g_PPKernel[fx * 32 + i * 2 + 1] = py / (float)height;
            }
        }
    }

    // OnCreateDevice
    static bool OnCreateDevice(string dir)
    {
        string media = dir + "/../../media/";
        string mediaPP = media + "PostProcess/";

        // Determine which of A16B16G16R16F or A8R8G8B8 to use for the scene-rendering render targets
        g_TexFormat = ZP.zp_caps_float_color_targets() ? ZP.ZP_FORMAT_RGBA16F : ZP.ZP_FORMAT_RGBA8;

        // a Direct3D 9 sampler with no texture set returns black
        byte[] black = new byte[] { 0, 0, 0, 255 };
        texBlack = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_RGBA8, 1, 1, 1, 1, 1, ZP.ZP_TEXTURE_SAMPLED);
        ZP.zp_texture_update(texBlack, 0, 0, black, 4);

        // the environment mapping texture: D3DXCreateCubeTextureFromFile, a full chain of mip levels
        g_pEnvTex = Dds.LoadWithMips(media + "Light Probes/uffizi_cross.dds");
        if (g_pEnvTex == 0)
        {
            Console.WriteLine("PostProcess: cannot load Light Probes/uffizi_cross.dds");
            return false;
        }

        Dictionary<string, int> loaded = new Dictionary<string, int>();
        g_SceneMesh[0] = LoadMesh(mediaPP + "Dwarf/Dwarf.x", media, loaded);
        g_SceneMesh[1] = LoadMesh(mediaPP + "misc/skullocc.x", media, loaded);
        if (g_SceneMesh[0] == null || g_SceneMesh[1] == null)
        {
            return false;
        }

        // the skybox: SKYBOXVERT (position, texture coordinate of three components); its material names the file of the environment texture
        XMeshData sky = XFile.Load(mediaPP + "alley_skybox.x");
        if (sky == null || sky.TexCoords == null || sky.TexCoordSize != 3)
        {
            Console.WriteLine("PostProcess: alley_skybox.x needs texture coordinates of three components " + XFile.Error);
            return false;
        }
        float[] skyVertices = new float[sky.VertexCount * 6];
        for (int i = 0; i < sky.VertexCount; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                skyVertices[i * 6 + c] = sky.Positions[i * 3 + c];
                skyVertices[i * 6 + 3 + c] = sky.TexCoords[i * 3 + c];
            }
        }
        vbSky = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, skyVertices.Length * 4);
        ZP.zp_buffer_update_f32(vbSky, 0, skyVertices, skyVertices.Length);
        skyIndexCount = sky.Indices.Length;
        ushort[] skyIndices = new ushort[skyIndexCount];
        for (int i = 0; i < skyIndexCount; i++)
        {
            skyIndices[i] = (ushort)sky.Indices[i];
        }
        ibSky = ZP.zp_buffer_create(ZP.ZP_BUFFER_INDEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, skyIndexCount * 2);
        ZP.zp_buffer_update_u16(ibSky, 0, skyIndices, skyIndexCount);

        int vsScene = Shader(dir, "RenderSceneVS.vert");
        int fsScene = Shader(dir, "RenderScenePS.frag");
        int vsEnv = Shader(dir, "RenderEnvMapSceneVS.vert");
        int fsEnv = Shader(dir, "RenderEnvMapScenePS.frag");
        int vsSky = Shader(dir, "RenderSkyBoxVS.vert");
        int fsSky = Shader(dir, "RenderSkyBoxPS.frag");
        int vsQuad = Shader(dir, "PostProcessVS.vert");
        int fsNoLight = Shader(dir, "PixNoLight.frag");
        int[] fsPP = new int[PPCOUNT];
        for (int i = 0; i < PPCOUNT; i++)
        {
            fsPP[i] = Shader(dir, g_aszFxFile[i] + ".frag");
        }
        if (failed)
        {
            return false;
        }
        plScene = MakeScenePipeline(vsScene, fsScene, 32, true, "RenderScene");
        plEnvMap = MakeScenePipeline(vsEnv, fsEnv, 32, true, "RenderEnvMapScene");
        plSkyBox = MakeScenePipeline(vsSky, fsSky, 24, false, "RenderSkyBox");
        for (int i = 0; i < PPCOUNT; i++)
        {
            plPostProcess[i] = MakeQuadPipeline(vsQuad, fsPP[i], false, g_aszFxFile[i]);
            if (plPostProcess[i] == 0)
            {
                return false;
            }
        }
        plNoLight = MakeQuadPipeline(vsQuad, fsNoLight, true, "RenderNoLight");

        cbMesh = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 208);
        cbSky = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 208);
        for (int i = 0; i < cbPostProcess.Length; i++)
        {
            cbPostProcess[i] = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 384);
        }

        // g_samScene, g_samEnvMap and g_samSkyBox: Wrap, MinFilter Point, MagFilter Linear, MipFilter Linear (the addressing of a cube is by direction)
        samMesh = ZP.zp_sampler_create(ZP.ZP_FILTER_NEAREST, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, ZP.ZP_ADDRESS_REPEAT, 1.0f, -1);
        samCube = ZP.zp_sampler_create(ZP.ZP_FILTER_NEAREST, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, 1.0f, -1);
        // the samplers of the effects: Clamp, MinFilter Point, MagFilter Linear, MipFilter Linear
        samPP = ZP.zp_sampler_create(ZP.ZP_FILTER_NEAREST, ZP.ZP_FILTER_LINEAR, ZP.ZP_MIP_LINEAR, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, 1.0f, -1);
        samScene = samMesh;

        // Initialize the mesh's world matrix
        ComputeMeshWorldMatrix(g_SceneMesh[g_nScene]);

        return !failed && plScene != 0 && plEnvMap != 0 && plSkyBox != 0 && plNoLight != 0 && cbMesh != 0 && cbSky != 0 && samMesh != 0 && samCube != 0 && samPP != 0;
    }

    // OnResetDevice
    static bool OnResetDevice()
    {
        g_nWidth = ZP.zp_width();
        g_nHeight = ZP.zp_height();
        ConvertPixelsToTexels(g_nWidth, g_nHeight);

        // Setup the camera's projection parameters
        float fAspectRatio = g_nWidth / (float)g_nHeight;
        g_Camera.SetProjParams(DxMath.XM_PI / 4.0f, fAspectRatio, 0.1f, 1000.0f);
        g_Camera.SetWindow(g_nWidth, g_nHeight);

        // Create scene save texture and the render target chains
        for (int i = 0; i < RT_COUNT; i++)
        {
            g_pSceneSave[i] = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, g_TexFormat, g_nWidth, g_nHeight, 1, 1, 1, ZP.ZP_TEXTURE_RENDER_TARGET | ZP.ZP_TEXTURE_SAMPLED);
            g_RTChain[i] = new RenderTargetChain();
            for (int t = 0; t < 2; t++)
            {
                g_RTChain[i].Target[t] = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_RGBA8, g_nWidth, g_nHeight, 1, 1, 1, ZP.ZP_TEXTURE_RENDER_TARGET | ZP.ZP_TEXTURE_SAMPLED);
                if (g_RTChain[i].Target[t] == 0)
                {
                    return false;
                }
            }
            if (g_pSceneSave[i] == 0)
            {
                return false;
            }
        }
        sceneDepth = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_DEPTH24_STENCIL8, g_nWidth, g_nHeight, 1, 1, 1, ZP.ZP_TEXTURE_RENDER_TARGET);
        return sceneDepth != 0;
    }

    // g_pEffect->SetMatrix of the scene passes: the view-space matrices and the half pixel
    static void WriteSceneBuffer(int buffer, float[] worldView, float[] proj, float[] revView)
    {
        float[] data = sceneData;
        for (int i = 0; i < 16; i++)
        {
            data[i] = worldView[i];
            data[16 + i] = proj[i];
            data[32 + i] = revView[i];
        }
        // The half pixel of Direct3D 9: the whole picture moves half a pixel right and down
        data[48] = 1.0f / g_nWidth;
        data[49] = -1.0f / g_nHeight;
        ZP.zp_buffer_update_f32(buffer, 0, data, 52);
    }

    // The constants of one quad pass: the quad of PerformPostProcess, the parameters and the kernel of the effect
    static void WritePostProcessBuffer(int buffer, float[] quad, float z, PPInstance inst)
    {
        float[] data = postProcessData;
        for (int i = 0; i < 96; i++)
        {
            data[i] = 0.0f;
        }
        data[0] = quad[0];                      // aQuad[0].x
        data[1] = quad[1];                      // aQuad[0].y
        data[2] = quad[8];                      // aQuad[1].x
        data[3] = quad[17];                     // aQuad[2].y
        data[4] = quad[12];                     // aQuad[1].tu
        data[5] = quad[21];                     // aQuad[2].tv
        data[6] = z;
        data[8] = (float)g_nWidth;
        data[9] = (float)g_nHeight;
        data[10] = 1.0f / g_nWidth;
        data[11] = -1.0f / g_nHeight;
        if (inst != null)
        {
            for (int i = 0; i < 8; i++)
            {
                data[12 + i] = inst.Param[i];
            }
            for (int i = 0; i < 16; i++)
            {
                data[20 + i * 4] = g_PPKernel[inst.FxIndex * 32 + i * 2];
                data[20 + i * 4 + 1] = g_PPKernel[inst.FxIndex * 32 + i * 2 + 1];
            }
        }
        ZP.zp_buffer_update_f32(buffer, 0, data, 96);
    }

    static void BeginTargetPass(int texture, bool clearColor)
    {
        ZP.zp_pass_begin();
        ZP.zp_pass_color(0, texture, 0, 0, ZP.ZP_LOAD_CLEAR, ZP.ZP_STORE_STORE, 0.0f, 0.0f, 0.0f, 0.0f);
        ZP.zp_pass_open();
        ZP.zp_viewport(0.0f, 0.0f, (float)g_nWidth, (float)g_nHeight, 0.0f, 1.0f);
    }

    // PPVERT of the quad: x, y, z, rhw, tu, tv, tu2, tv2 per vertex, in the order of the triangle strip
    static float[] MakeQuad(float z)
    {
        float w = (float)g_nWidth;
        float h = (float)g_nHeight;
        return new float[]
        {
            -0.5f, -0.5f, z, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f,
            w - 0.5f, -0.5f, z, 1.0f, 1.0f, 0.0f, 1.0f, 0.0f,
            -0.5f, h - 0.5f, z, 1.0f, 0.0f, 1.0f, 0.0f, 1.0f,
            w - 0.5f, h - 0.5f, z, 1.0f, 1.0f, 1.0f, 1.0f, 1.0f
        };
    }

    // PerformSinglePostProcess: the previous render target is the source, a quad with the effect writes the next one
    static void PerformSinglePostProcess(PPInstance inst, float[] aQuad, ref float fExtentX, ref float fExtentY, ref int bufferAt)
    {
        int fx = inst.FxIndex;

        // If the extents has been modified, the texture coordinates in the quad need to be updated.
        if (aQuad[8 + 4] != fExtentX)
        {
            aQuad[8 + 4] = fExtentX;
            aQuad[24 + 4] = fExtentX;
        }
        if (aQuad[16 + 5] != fExtentY)
        {
            aQuad[16 + 5] = fExtentY;
            aQuad[24 + 5] = fExtentY;
        }

        // The fScaleX and fScaleY annotations of the pass: the quad covers a part of the render target
        float fScaleX = g_aScale[fx];
        float fScaleY = g_aScale[fx];
        if (fScaleX != 1.0f)
        {
            aQuad[8] = (aQuad[8] + 0.5f) * fScaleX - 0.5f;
            aQuad[24] = (aQuad[24] + 0.5f) * fScaleX - 0.5f;
        }
        if (fScaleY != 1.0f)
        {
            aQuad[16 + 1] = (aQuad[16 + 1] + 0.5f) * fScaleY - 0.5f;
            aQuad[24 + 1] = (aQuad[24 + 1] + 0.5f) * fScaleY - 0.5f;
        }
        fExtentX *= fScaleX;
        fExtentY *= fScaleY;

        // Set up the textures: the very first post-process rendering reads the scene, the others the previous render target of the chain
        int[] source = ppSource;
        for (int i = 0; i < RT_COUNT; i++)
        {
            if (g_RTChain[i].FirstRender)
            {
                source[i] = g_pSceneSave[i];
            }
            else
            {
                source[i] = g_RTChain[i].GetNextSource();
            }
        }

        // Set up the new render target (nRenderTarget is 0 for all the effects)
        int pTarget = g_RTChain[0].GetNextTarget();
        g_RTChain[0].FirstRender = false;

        int buffer = cbPostProcess[bufferAt++];
        WritePostProcessBuffer(buffer, aQuad, 1.0f, inst);

        // Clear the render target to 0x00000000 and render
        BeginTargetPass(pTarget, true);
        ZP.zp_bind_pipeline(plPostProcess[fx]);
        ZP.zp_bind_uniform_buffer(0, buffer, 0, 384);
        int mask = g_aTextures[fx];
        if ((mask & 1) != 0)
        {
            ZP.zp_bind_texture(0, g_pSceneSave[0], samPP);
        }
        if ((mask & 2) != 0)
        {
            ZP.zp_bind_texture(1, source[0], samPP);
        }
        if ((mask & 4) != 0)
        {
            ZP.zp_bind_texture(2, source[1], samPP);
        }
        if ((mask & 8) != 0)
        {
            ZP.zp_bind_texture(3, source[2], samPP);
        }
        ZP.zp_draw(4, 0, 1, 0);
        ZP.zp_pass_close();

        // Update next rendertarget index
        g_RTChain[0].Flip();
    }

    // PerformPostProcess: all the active post-processes in order
    static void PerformPostProcess()
    {
        // Extents are used to control how much of the rendertarget is rendered during postprocess
        float fExtentX = 1.0f;
        float fExtentY = 1.0f;
        float[] quad = MakeQuad(1.0f);

        // Clear first-time render flags
        for (int i = 0; i < RT_COUNT; i++)
        {
            g_RTChain[i].FirstRender = true;
        }

        int bufferAt = 0;
        for (int nEffIndex = 0; nEffIndex < g_Active.Count; nEffIndex++)
        {
            PerformSinglePostProcess(g_Active[nEffIndex], quad, ref fExtentX, ref fExtentY, ref bufferAt);
        }
    }

    // OnFrameRender, without the text and the dialogs
    static void OnFrameRender()
    {
        // Render the mesh: g_mWorldView = g_mMeshWorld * world * view
        float[] mView = g_Camera.GetViewMatrix();
        float[] mProj = g_Camera.GetProjMatrix();
        float[] mWorldView = DxMath.XMMatrixMultiply(g_mMeshWorld, g_Camera.GetWorldMatrix());
        mWorldView = DxMath.XMMatrixMultiply(mWorldView, mView);

        float[] mRevView = new float[16];
        for (int i = 0; i < 16; i++)
        {
            mRevView[i] = mView[i];
        }
        mRevView[12] = 0.0f;
        mRevView[13] = 0.0f;
        mRevView[14] = 0.0f;
        mRevView = DxMath.XMMatrixInverse(mRevView);
        WriteSceneBuffer(cbMesh, mWorldView, mProj, mRevView);

        // Render the skybox as if the camera is at center
        float[] mViewNoTranslation = new float[16];
        for (int i = 0; i < 16; i++)
        {
            mViewNoTranslation[i] = mView[i];
        }
        mViewNoTranslation[12] = 0.0f;
        mViewNoTranslation[13] = 0.0f;
        mViewNoTranslation[14] = 0.0f;
        float[] mSkyWorldView = DxMath.XMMatrixMultiply(DxMath.XMMatrixScaling(100.0f, 100.0f, 100.0f), mViewNoTranslation);
        WriteSceneBuffer(cbSky, mSkyWorldView, mProj, mRevView);

        // The constants of every pass are written before the passes open
        float[] finalQuad = MakeQuad(0.5f);
        WritePostProcessBuffer(cbPostProcess[MAX_ACTIVE], finalQuad, 0.5f, null);

        BeginQuery(qScene);
        // The scene: three render targets and the depth buffer. The original does not clear the render targets: the skybox covers every pixel.
        ZP.zp_pass_begin();
        for (int i = 0; i < RT_COUNT; i++)
        {
            ZP.zp_pass_color(i, g_pSceneSave[i], 0, 0, ZP.ZP_LOAD_CLEAR, ZP.ZP_STORE_STORE, 0.0f, 0.0f, 0.0f, 0.0f);
        }
        ZP.zp_pass_depth(sceneDepth, 0, 0, ZP.ZP_LOAD_CLEAR, ZP.ZP_STORE_DISCARD, 1.0f, 0);
        ZP.zp_pass_open();
        ZP.zp_viewport(0.0f, 0.0f, (float)g_nWidth, (float)g_nHeight, 0.0f, 1.0f);

        SceneMesh mesh = g_SceneMesh[g_nScene];
        ZP.zp_bind_pipeline(g_nScene == 0 ? plScene : plEnvMap);
        ZP.zp_bind_uniform_buffer(0, cbMesh, 0, 208);
        ZP.zp_bind_vertex_buffer(0, mesh.Vb, 0);
        ZP.zp_bind_index_buffer(mesh.Ib);
        if (g_nScene == 1)
        {
            ZP.zp_bind_texture(0, g_pEnvTex, samCube);
        }
        // Iterate through each subset and render with its texture
        for (int m = 0; m < mesh.Subsets.Length; m++)
        {
            SubsetRange range = mesh.Subsets[m];
            if (range.IndexCount == 0)
            {
                continue;
            }
            if (g_nScene == 0)
            {
                ZP.zp_bind_texture(0, mesh.Textures[range.Material], samMesh);
            }
            ZP.zp_draw_indexed(range.IndexCount, range.FirstIndex, 1, 0, 0);
        }

        ZP.zp_bind_pipeline(plSkyBox);
        ZP.zp_bind_uniform_buffer(0, cbSky, 0, 208);
        ZP.zp_bind_vertex_buffer(0, vbSky, 0);
        ZP.zp_bind_index_buffer(ibSky);
        // the skybox material names the file of the environment texture, a cube map
        ZP.zp_bind_texture(0, g_pEnvTex, samCube);
        ZP.zp_draw_indexed(skyIndexCount, 0, 1, 0, 0);
        ZP.zp_pass_close();
        EndQuery(qScene);

        // Swap the chains
        for (int i = 0; i < RT_COUNT; i++)
        {
            g_RTChain[i].Flip();
        }

        // Perform post-processes
        bool bPerformPostProcess = g_bEnablePostProc && g_Active.Count > 0;
        if (bPerformPostProcess)
        {
            BeginQuery(qChain);
            PerformPostProcess();
            EndQuery(qChain);
        }

        // Get the final result image onto the backbuffer: the screen sized quad with the technique RenderNoLight
        int pPrevTarget = bPerformPostProcess ? g_RTChain[0].GetPrevTarget() : g_pSceneSave[0];
        // D3DCOLOR_ARGB( 0, 45, 50, 170 )
        BeginQuery(qFinal);
        ZP.zp_pass_window(45.0f / 255.0f, 50.0f / 255.0f, 170.0f / 255.0f, 0.0f, 1.0f);
        ZP.zp_pass_open();
        ZP.zp_bind_pipeline(plNoLight);
        ZP.zp_bind_uniform_buffer(0, cbPostProcess[MAX_ACTIVE], 0, 384);
        ZP.zp_bind_texture(0, pPrevTarget, samScene);
        ZP.zp_draw(4, 0, 1, 0);
        ZP.zp_pass_close();
        EndQuery(qFinal);
    }

    // OnGUIEvent for the controls of the dialog; the keys are listed in the README
    static void HandleControls()
    {
        bool changed = false;
        if (ZP.zp_key_pressed(Keys.KEY_C))
        {
            // the combo box of the scene, hotkey C
            g_nScene = 1 - g_nScene;
            ComputeMeshWorldMatrix(g_SceneMesh[g_nScene]);
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_E))
        {
            g_bEnablePostProc = !g_bEnablePostProc;
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_1))
        {
            ApplyPreset("blur");
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_2))
        {
            ApplyPreset("bloom");
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_3))
        {
            ApplyPreset("dof");
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_4))
        {
            ApplyPreset("edge");
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_0))
        {
            ClearActiveList();
            changed = true;
        }
        // the list of the available effects: [ and ] select, Enter inserts the selected one at the end of the active list, Backspace removes the last one
        if (ZP.zp_key_pressed(91))
        {
            g_nAvailable = (g_nAvailable + PPCOUNT - 1) % PPCOUNT;
            Console.WriteLine("Available effect: " + g_nAvailable + " " + EffectKeys[g_nAvailable] + ", " + g_aszPpDesc[g_nAvailable]);
        }
        if (ZP.zp_key_pressed(93))
        {
            g_nAvailable = (g_nAvailable + 1) % PPCOUNT;
            Console.WriteLine("Available effect: " + g_nAvailable + " " + EffectKeys[g_nAvailable] + ", " + g_aszPpDesc[g_nAvailable]);
        }
        if (ZP.zp_key_pressed(257))
        {
            InsertEffect(g_nAvailable);
            changed = true;
        }
        if (ZP.zp_key_pressed(Keys.KEY_BACKSPACE) && g_Active.Count > 0)
        {
            g_Active.RemoveAt(g_Active.Count - 1);
            changed = true;
        }
        if (changed)
        {
            PrintChain();
        }
    }

    static void ParseFloatList(string text, float[] buffer, int at)
    {
        string[] parts = text.Split(',');
        for (int i = 0; i < parts.Length && i < 4; i++)
        {
            buffer[at + i] = float.Parse(parts[i]);
        }
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        string shot = null;
        List<string> paramArgs = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "time" && i + 1 < args.Length) i++;
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
            else if (args[i] == "scene" && i + 1 < args.Length) g_nScene = args[++i] == "skull" ? 1 : 0;
            else if (args[i] == "pp" && i + 1 < args.Length) g_bEnablePostProc = int.Parse(args[++i]) != 0;
            else if (args[i] == "preset" && i + 1 < args.Length) ApplyPreset(args[++i]);
            else if (args[i] == "effects" && i + 1 < args.Length)
            {
                string[] names = args[++i].Split(',');
                ClearActiveList();
                for (int k = 0; k < names.Length; k++)
                {
                    int fx = FindEffect(names[k]);
                    if (fx < 0)
                    {
                        Console.WriteLine("PostProcess: unknown effect " + names[k]);
                        return 1;
                    }
                    InsertEffect(fx);
                }
            }
            else if (args[i] == "param" && i + 3 < args.Length)
            {
                paramArgs.Add(args[i + 1]);
                paramArgs.Add(args[i + 2]);
                paramArgs.Add(args[i + 3]);
                i += 3;
            }
        }
        for (int i = 0; i + 2 < paramArgs.Count; i += 3)
        {
            int position = int.Parse(paramArgs[i]);
            int slot = int.Parse(paramArgs[i + 1]);
            if (position >= 0 && position < g_Active.Count && slot >= 0 && slot < NUM_PARAMS)
            {
                ParseFloatList(paramArgs[i + 2], g_Active[position].Param, slot * 4);
            }
        }

        // InitApp: initialize camera parameters
        g_Camera.SetRadius(2.8f);

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "Post Process", g_nWidth, g_nHeight, false))
        {
            Console.WriteLine("PostProcess: " + Error());
            return 1;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        if (!OnCreateDevice(dir))
        {
            Console.WriteLine("PostProcess: " + Error());
            ZP.zp_close();
            return 1;
        }
        if (!OnResetDevice())
        {
            Console.WriteLine("PostProcess: " + Error());
            ZP.zp_close();
            return 1;
        }
        if (ZP.zp_caps_timer_queries())
        {
            qScene = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qChain = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qFinal = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
        }
        PrintChain();

        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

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
                    Console.WriteLine("PostProcess: " + Error());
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
            string[] names = new string[] { "scene", "post-process chain", "final quad" };
            for (int i = 0; i < 3; i++)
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
