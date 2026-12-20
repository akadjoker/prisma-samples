// Ported from DirectX SDK Samples OIT11 (main.cpp, OIT.cpp, Scene.cpp; MIT, Microsoft): order independent transparency with a per-pixel fragment
// count, a prefix sum in compute, a fragment store written by the pixel shader, and a sort and resolve in compute.
// Run: prisma_cs run --lib external/prisma/bindings/zenc/ZPrisma.cs --lib dx11/common/DxMath.cs --lib dx11/common/Camera.cs
//      --lib dx11/common/Controls.cs dx11/oit/OIT11/OIT11.cs <gl|vulkan|d3d12> [frames N] [time T] [--shot file.png]

static class OIT11
{
    static ModelViewerCamera g_Camera = new ModelViewerCamera();

    // g_nFrameWidth and g_nFrameHeight of main.cpp: DXUTCreateDevice asks for a 320 x 240 window
    static int g_nFrameWidth = 320;
    static int g_nFrameHeight = 240;

    // Scene.cpp: SCENE_VERTEX is a float4 position and a float4 color, 12 vertices, three triangle strips
    const int VERTEX_STRIDE = 32;
    const int FRAGMENTS_PER_PIXEL = 8;

    static bool failed = false;

    static int vsScene = 0;
    static int fsFragmentCount = 0;
    static int fsFillDeepBuffer = 0;
    static int csPrefixSumPass0 = 0;
    static int csPrefixSumPass1 = 0;
    static int csSortAndRender = 0;
    static int vsPresent = 0;
    static int fsPresent = 0;

    static int plFragmentCount = 0;
    static int plFillDeepBuffer = 0;
    static int plPresent = 0;
    static int cpPrefixSumPass0 = 0;
    static int cpPrefixSumPass1 = 0;
    static int cpSortAndRender = 0;

    static int vbScene = 0;
    static int cbScene = 0;
    static int cbPS = 0;
    static int cbCS = 0;
    static int constantsStride = 16;
    static int constantsCount = 0;
    static int[] passSizes = new int[64];
    static int[] sceneConstants = new int[16];
    static int[] timeQueries = new int[4];

    static int bufFragmentCount = 0;
    static int bufPrefixSum = 0;
    static int bufDeepBuffer = 0;
    static int bufDeepBufferColor = 0;
    static int texFrameBuffer = 0;
    static int samplerPoint = 0;

    static int qCount = 0;
    static int qPrefix = 0;
    static int qFill = 0;
    static int qSort = 0;
    static double[] times = new double[4];
    static int[] timeSamples = new int[4];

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

    static int Bits(float v)
    {
        return BitConverter.SingleToInt32Bits(v);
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

    static int StorageBuffer(int bytes)
    {
        return ZP.zp_buffer_create(ZP.ZP_BUFFER_STORAGE, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, bytes);
    }

    static int MakeScenePipeline(int fs, string name)
    {
        ZP.zp_pipeline_begin(vsScene, fs);
        ZP.zp_pipeline_vertex_buffer(0, VERTEX_STRIDE, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT4, 0, 0);
        ZP.zp_pipeline_attribute(1, ZP.ZP_VERTEX_FLOAT4, 16, 0);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLE_STRIP);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_BACK, ZP.ZP_FRONT_CW, false);
        // m_pDepthStencilState: DepthEnable FALSE, StencilEnable FALSE
        ZP.zp_pipeline_depth(false, false, ZP.ZP_COMPARE_ALWAYS);
        // the two pixel shaders have no SV_Target output: nothing is written to the bound render target
        ZP.zp_pipeline_blend(0, false, ZP.ZP_BLEND_ONE, ZP.ZP_BLEND_ZERO, ZP.ZP_BLEND_OP_ADD, ZP.ZP_BLEND_ONE, ZP.ZP_BLEND_ZERO, ZP.ZP_BLEND_OP_ADD, 0);
        ZP.zp_pipeline_targets_window();
        return ZP.zp_pipeline_make(name);
    }

    // OnD3D11CreateDevice of main.cpp, CScene::OnD3D11CreateDevice and OIT::OnD3D11CreateDevice
    static bool OnD3D11CreateDevice(string dir)
    {
        vsScene = Shader(dir, "SceneVS.vert");
        fsFragmentCount = Shader(dir, "FragmentCountPS.frag");
        fsFillDeepBuffer = Shader(dir, "FillDeepBufferPS.frag");
        csPrefixSumPass0 = Shader(dir, "CreatePrefixSum_Pass0_CS.comp");
        csPrefixSumPass1 = Shader(dir, "CreatePrefixSum_Pass1_CS.comp");
        csSortAndRender = Shader(dir, "SortAndRenderCS.comp");
        vsPresent = Shader(dir, "Present.vert");
        fsPresent = Shader(dir, "Present.frag");
        if (failed)
        {
            return false;
        }

        plFragmentCount = MakeScenePipeline(fsFragmentCount, "FragmentCountPS");
        plFillDeepBuffer = MakeScenePipeline(fsFillDeepBuffer, "FillDeepBufferPS");

        ZP.zp_pipeline_begin(vsPresent, fsPresent);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_TRIANGLES);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_NONE, ZP.ZP_FRONT_CW, false);
        ZP.zp_pipeline_depth(false, false, ZP.ZP_COMPARE_ALWAYS);
        ZP.zp_pipeline_targets_window();
        plPresent = ZP.zp_pipeline_make("Present");

        ZP.zp_compute_pipeline_begin(csPrefixSumPass0);
        cpPrefixSumPass0 = ZP.zp_compute_pipeline_make("CreatePrefixSum_Pass0_CS");
        ZP.zp_compute_pipeline_begin(csPrefixSumPass1);
        cpPrefixSumPass1 = ZP.zp_compute_pipeline_make("CreatePrefixSum_Pass1_CS");
        ZP.zp_compute_pipeline_begin(csSortAndRender);
        cpSortAndRender = ZP.zp_compute_pipeline_make("SortAndRenderCS");

        samplerPoint = ZP.zp_sampler_create(ZP.ZP_FILTER_NEAREST, ZP.ZP_FILTER_NEAREST, ZP.ZP_MIP_NONE, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, ZP.ZP_ADDRESS_CLAMP, 1.0f, -1);

        // Constant buffers: the pass constants of OIT::CreatePrefixSum change between two dispatches (UpdateSubresource in the
        // original), which prisma cannot do inside a compute pass, so every set is written once and bound with its own offset.
        cbScene = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 64);
        cbPS = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 16);
        int alignment = ZP.zp_caps_uniform_buffer_offset_alignment();
        constantsStride = alignment > 16 ? alignment : 16;
        cbCS = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 64 * constantsStride);

        // Scene.cpp, vertex buffer of 12 vertices
        float fRight = -10.0f;
        float fTop = -10.0f;
        float fLeft = 10.0f;
        float fLowH = -5.0f;
        float[] v = new float[12 * 8];
        float[] x = new float[] { fLeft, fLeft, fRight, fRight, fLeft, fLeft, fRight, fRight, fLeft, fLeft, fRight, fRight };
        float[] y = new float[] { fLowH, fTop, fLowH, fTop, fLowH, fTop, fLowH, fTop, fLowH, fTop, fLowH, fTop };
        float[] z = new float[] { 50.0f, 50.0f, 50.0f, 50.0f, 60.0f, 60.0f, 40.0f, 40.0f, 40.0f, 40.0f, 60.0f, 60.0f };
        for (int i = 0; i < 12; i++)
        {
            v[i * 8] = x[i];
            v[i * 8 + 1] = y[i];
            v[i * 8 + 2] = z[i];
            v[i * 8 + 3] = 1.0f;
            v[i * 8 + 4] = i < 4 ? 1.0f : 0.0f;
            v[i * 8 + 5] = (i >= 4 && i < 8) ? 1.0f : 0.0f;
            v[i * 8 + 6] = i >= 8 ? 1.0f : 0.0f;
            v[i * 8 + 7] = 0.5f;
        }
        vbScene = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, 12 * VERTEX_STRIDE);
        ZP.zp_buffer_update_f32(vbScene, 0, v, 12 * 8);

        // Setup the camera
        float[] vecEye = DxMath.XMVectorSet(0.0f, 0.5f, -3.0f, 0.0f);
        float[] vecAt = DxMath.XMVectorSet(0.0f, 0.0f, 0.0f, 0.0f);
        g_Camera.SetViewParams(vecEye, vecAt);

        if (ZP.zp_caps_timer_queries())
        {
            qCount = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qPrefix = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qFill = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
            qSort = ZP.zp_query_create(ZP.ZP_QUERY_TIME);
        }

        return !failed && plFragmentCount != 0 && plFillDeepBuffer != 0 && plPresent != 0 && cpPrefixSumPass0 != 0 && cpPrefixSumPass1 != 0 &&
               cpSortAndRender != 0 && samplerPoint != 0 && cbScene != 0 && cbPS != 0 && cbCS != 0 && vbScene != 0;
    }

    // OnD3D11ResizedSwapChain of main.cpp and OIT::OnD3D11ResizedSwapChain
    static bool OnD3D11ResizedSwapChain()
    {
        g_nFrameWidth = ZP.zp_width();
        g_nFrameHeight = ZP.zp_height();

        // Setup the camera's projection parameters
        float fAspectRatio = g_nFrameWidth / (float)g_nFrameHeight;
        g_Camera.SetProjParams(DxMath.XM_PI / 4, fAspectRatio, 0.1f, 5000.0f);
        g_Camera.SetWindow(g_nFrameWidth, g_nFrameHeight);

        // This simple allocation scheme for the deep frame buffer allocates space for 8 times the size of the
        // frame buffer, which means that it can hold an average of 8 fragments per pixel.
        bufDeepBuffer = StorageBuffer(g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        bufDeepBufferColor = StorageBuffer(g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        bufPrefixSum = StorageBuffer(g_nFrameWidth * g_nFrameHeight * 4);
        // m_pFragmentCountBuffer is an R32_UINT texture in the original; here it is a buffer (see README)
        bufFragmentCount = StorageBuffer(g_nFrameWidth * g_nFrameHeight * 4);
        // the back buffer is a UAV of the compute shader in the original
        texFrameBuffer = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, ZP.ZP_FORMAT_RGBA8, g_nFrameWidth, g_nFrameHeight, 1, 1, 1, ZP.ZP_TEXTURE_SAMPLED | ZP.ZP_TEXTURE_STORAGE);

        // PS_CB: nFrameWidth, nFrameHeight
        int[] ps = new int[] { g_nFrameWidth, g_nFrameHeight, 0, 0 };
        ZP.zp_buffer_update_i32(cbPS, 0, ps, 4);

        // CS_CB of every dispatch of CreatePrefixSum, one set after the other
        int words = constantsStride / 4;
        int[] cs = new int[64 * words];
        constantsCount = 0;
        cs[0] = g_nFrameWidth;
        cs[1] = g_nFrameHeight;
        cs[2] = 0;
        cs[3] = 0;
        constantsCount = 1;
        for (int i = 4; i < g_nFrameWidth * g_nFrameHeight * 2; i *= 2)
        {
            cs[constantsCount * words] = g_nFrameWidth;
            cs[constantsCount * words + 1] = g_nFrameHeight;
            cs[constantsCount * words + 2] = i;
            cs[constantsCount * words + 3] = 0;
            passSizes[constantsCount] = i;
            constantsCount++;
        }
        ZP.zp_buffer_update_i32(cbCS, 0, cs, 64 * words);

        return bufDeepBuffer != 0 && bufDeepBufferColor != 0 && bufPrefixSum != 0 && bufFragmentCount != 0 && texFrameBuffer != 0;
    }

    static void BeginQuery(int query)
    {
        if (query != 0) ZP.zp_query_begin(query);
    }

    static void EndQuery(int query)
    {
        if (query != 0) ZP.zp_query_end(query);
    }

    // CScene::D3D11Render: three triangle strips of four vertices, the second and third from a vertex buffer offset
    static void RenderScene(int pipeline)
    {
        ZP.zp_bind_pipeline(pipeline);
        ZP.zp_bind_uniform_buffer(0, cbScene, 0, 64);
        ZP.zp_bind_vertex_buffer(0, vbScene, 0);
        ZP.zp_draw(4, 0, 1, 0);
        ZP.zp_bind_vertex_buffer(0, vbScene, 4 * VERTEX_STRIDE);
        ZP.zp_draw(4, 0, 1, 0);
        ZP.zp_bind_vertex_buffer(0, vbScene, 8 * VERTEX_STRIDE);
        ZP.zp_draw(4, 0, 1, 0);
    }

    // OIT::CreateFragmentCount
    static void CreateFragmentCount()
    {
        // ClearUnorderedAccessViewUint( m_pFragmentCountUAV, 0 )
        ZP.zp_fill_buffer(bufFragmentCount, 0, g_nFrameWidth * g_nFrameHeight * 4, 0);

        // Clear the render target & depth/stencil, draw the transparent geometry
        ZP.zp_pass_window(0.0f, 0.0f, 0.0f, 0.0f, 1.0f);
        ZP.zp_pass_open();
        ZP.zp_bind_uniform_buffer(1, cbPS, 0, 16);
        ZP.zp_bind_storage_buffer(0, bufFragmentCount, 0, g_nFrameWidth * g_nFrameHeight * 4);
        RenderScene(plFragmentCount);
        ZP.zp_pass_close();
    }

    // OIT::CreatePrefixSum
    static void CreatePrefixSum()
    {
        int words = g_nFrameWidth * g_nFrameHeight;
        ZP.zp_compute_begin();
        ZP.zp_bind_storage_buffer(0, bufFragmentCount, 0, words * 4);
        ZP.zp_bind_storage_buffer(3, bufPrefixSum, 0, words * 4);

        // First pass : convert the 2D frame buffer to a 1D array
        ZP.zp_bind_pipeline(cpPrefixSumPass0);
        ZP.zp_bind_uniform_buffer(0, cbCS, 0, 16);
        ZP.zp_dispatch(g_nFrameWidth, g_nFrameHeight, 1);

        // Second and following passes: the first pass would have been i = 2, but it was performed earlier
        ZP.zp_bind_pipeline(cpPrefixSumPass1);
        for (int set = 1; set < constantsCount; set++)
        {
            ZP.zp_bind_uniform_buffer(0, cbCS, set * constantsStride, 16);
            // the "ceil((float) m_nFrameWidth*m_nFrameHeight/i)" calculation ensures that we dispatch enough threads to cover the entire range
            ZP.zp_dispatch((int)MathF.Ceiling((float)g_nFrameWidth * g_nFrameHeight / passSizes[set]), 1, 1);
        }
        ZP.zp_compute_end();
    }

    // OIT::FillDeepBuffer
    static void FillDeepBuffer()
    {
        // ClearUnorderedAccessViewFloat( m_pDeepBufferUAV, 1.0 ), ClearUnorderedAccessViewUint on the count and on the color buffer
        ZP.zp_fill_buffer(bufDeepBuffer, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4, Bits(1.0f));
        ZP.zp_fill_buffer(bufFragmentCount, 0, g_nFrameWidth * g_nFrameHeight * 4, 0);
        ZP.zp_fill_buffer(bufDeepBufferColor, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4, 0);

        // Render the Deep Frame buffer using the Prefix Sum buffer to place the fragments in the correct bin
        ZP.zp_pass_window(0.0f, 0.0f, 0.0f, 0.0f, 1.0f);
        ZP.zp_pass_open();
        ZP.zp_bind_uniform_buffer(1, cbPS, 0, 16);
        ZP.zp_bind_storage_buffer(0, bufFragmentCount, 0, g_nFrameWidth * g_nFrameHeight * 4);
        ZP.zp_bind_storage_buffer(1, bufDeepBuffer, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        ZP.zp_bind_storage_buffer(2, bufDeepBufferColor, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        ZP.zp_bind_storage_buffer(3, bufPrefixSum, 0, g_nFrameWidth * g_nFrameHeight * 4);
        RenderScene(plFillDeepBuffer);
        ZP.zp_pass_close();
    }

    // OIT::SortAndRenderFragments
    static void SortAndRenderFragments()
    {
        ZP.zp_compute_begin();
        ZP.zp_bind_pipeline(cpSortAndRender);
        // the original leaves the constants of the last CreatePrefixSum dispatch in the slot; the shader reads only nFrameWidth and nFrameHeight, equal in every set, so set 0 is bound
        ZP.zp_bind_uniform_buffer(0, cbCS, 0, 16);
        ZP.zp_bind_storage_buffer(0, bufFragmentCount, 0, g_nFrameWidth * g_nFrameHeight * 4);
        ZP.zp_bind_storage_buffer(1, bufDeepBuffer, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        ZP.zp_bind_storage_buffer(2, bufDeepBufferColor, 0, g_nFrameWidth * g_nFrameHeight * FRAGMENTS_PER_PIXEL * 4);
        ZP.zp_bind_storage_buffer(3, bufPrefixSum, 0, g_nFrameWidth * g_nFrameHeight * 4);
        ZP.zp_bind_storage_texture(0, texFrameBuffer, 0, ZP.ZP_ACCESS_WRITE);
        ZP.zp_dispatch(g_nFrameWidth, g_nFrameHeight, 1);
        ZP.zp_compute_end();

        // the back buffer of the original: the window shows the frame buffer the compute shader wrote
        ZP.zp_pass_window(0.0f, 0.0f, 0.0f, 0.0f, 1.0f);
        ZP.zp_pass_open();
        ZP.zp_bind_pipeline(plPresent);
        ZP.zp_bind_texture(0, texFrameBuffer, samplerPoint);
        ZP.zp_draw(3, 0, 1, 0);
        ZP.zp_pass_close();
    }

    // OnD3D11FrameRender of main.cpp and OIT::Render
    static void OnD3D11FrameRender()
    {
        float[] mWorld = g_Camera.GetWorldMatrix();
        float[] mView = g_Camera.GetViewMatrix();
        float[] mProj = g_Camera.GetProjMatrix();
        float[] mWorldViewProjection = DxMath.XMMatrixMultiply(DxMath.XMMatrixMultiply(mWorld, mView), mProj);

        // VS_CB is the matrix as it is (row_major in the shader)
        for (int i = 0; i < 16; i++)
        {
            sceneConstants[i] = Bits(mWorldViewProjection[i]);
        }
        ZP.zp_buffer_update_i32(cbScene, 0, sceneConstants, 16);

        BeginQuery(qCount);
        CreateFragmentCount();
        EndQuery(qCount);

        BeginQuery(qPrefix);
        CreatePrefixSum();
        EndQuery(qPrefix);

        BeginQuery(qFill);
        FillDeepBuffer();
        EndQuery(qFill);

        BeginQuery(qSort);
        SortAndRenderFragments();
        EndQuery(qSort);
    }

    static void CollectTimes()
    {
        timeQueries[0] = qCount;
        timeQueries[1] = qPrefix;
        timeQueries[2] = qFill;
        timeQueries[3] = qSort;
        int[] queries = timeQueries;
        for (int i = 0; i < 4; i++)
        {
            if (queries[i] != 0)
            {
                double ns = ZP.zp_query_result(queries[i], true);
                if (ns >= 0.0)
                {
                    times[i] += ns;
                    timeSamples[i]++;
                }
            }
        }
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        string shot = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "time" && i + 1 < args.Length) i++;
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
        }

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "OIT11", g_nFrameWidth, g_nFrameHeight, false))
        {
            Console.WriteLine("OIT11: " + Error());
            return 1;
        }
        // the pixel shaders write to storage buffers and the sort and resolve runs in compute
        if (!ZP.zp_caps_compute() || !ZP.zp_caps_storage_writes_in_graphics())
        {
            Console.WriteLine("SKIP: OIT11: this backend needs compute shaders and storage writes in pixel shaders.");
            ZP.zp_close();
            return 0;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        if (!OnD3D11CreateDevice(dir) || !OnD3D11ResizedSwapChain())
        {
            Console.WriteLine("OIT11: " + Error());
            ZP.zp_close();
            return 1;
        }

        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

            g_Camera.Poll();
            g_Camera.FrameMove();

            OnD3D11FrameRender();

            frame++;
            if (frames > 0 && frame >= frames)
            {
                if (shot != null && !ZP.zp_screenshot(shot))
                {
                    Console.WriteLine("OIT11: " + Error());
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

        if (frames > 0)
        {
            // the last element of the prefix sum is the number of fragments of the whole frame
            int[] total = new int[1];
            if (ZP.zp_read_buffer_i32(bufPrefixSum, (g_nFrameWidth * g_nFrameHeight - 1) * 4, total, 1, 1))
            {
                Console.WriteLine($"Fragments in the frame: {total[0]}");
            }
            if (status == 0)
            {
                string[] names = new string[] { "fragment count", "prefix sum", "deep buffer", "sort and render" };
                for (int i = 0; i < 4; i++)
                {
                    if (timeSamples[i] > 0)
                    {
                        Console.WriteLine($"GPU time of the {names[i]} pass: {times[i] / timeSamples[i] / 1000000.0:F3} ms per frame ({timeSamples[i]} frames)");
                    }
                }
            }
        }

        ZP.zp_close();
        return status;
    }
}
