// Ported from DirectX SDK Samples SimpleBezier11.cpp and SimpleBezier11.hlsl (MIT, Microsoft): a Mobius strip of four bicubic
// Bezier patches with 16 control points each, tessellated by the hardware tessellator.
// Run: dx11/tools/run.sh SimpleBezier11 <gl|vulkan|d3d12> [frames N] [subdivs 4-16] [partition integer|even|odd]
//      [wires 0|1] [--shot file.png]
// Keys (the sample UI): arrows, Page Up/Down, Home and End move the Patch Divisions slider; 1, 2 and 3 pick the Integer,
// Fractional Even and Fractional Odd partitioning; W toggles the wires; Backspace resets the camera. Mouse as the
// original: the left button turns the camera, the middle one the model, the wheel zooms.

static class SimpleBezier11
{
    const int MIN_DIVS = 4;
    const int MAX_DIVS = 16;
    const int PARTITION_INTEGER = 0;
    const int PARTITION_FRACTIONAL_EVEN = 1;
    const int PARTITION_FRACTIONAL_ODD = 2;

    // MobiusStrip.h: g_MobiusStrip, 4 patches with 16 control points each.
    static readonly float[] g_MobiusStrip = {
        1.0f, -0.5f, 0.0f, 1.0f, -0.5f, 0.5f, 0.5f, -0.3536f, 1.354f, 0.0f, -0.3536f, 1.354f,
        1.0f, -0.1667f, 0.0f, 1.0f, -0.1667f, 0.5f, 0.5f, -0.1179f, 1.118f, 0.0f, -0.1179f, 1.118f,
        1.0f, 0.1667f, 0.0f, 1.0f, 0.1667f, 0.5f, 0.5f, 0.1179f, 0.8821f, 0.0f, 0.1179f, 0.8821f,
        1.0f, 0.5f, 0.0f, 1.0f, 0.5f, 0.5f, 0.5f, 0.3536f, 0.6464f, 0.0f, 0.3536f, 0.6464f,
        0.0f, -0.3536f, 1.354f, -0.5f, -0.3536f, 1.354f, -1.5f, 0.0f, 0.5f, -1.5f, 0.0f, 0.0f,
        0.0f, -0.1179f, 1.118f, -0.5f, -0.1179f, 1.118f, -1.167f, 0.0f, 0.5f, -1.167f, 0.0f, 0.0f,
        0.0f, 0.1179f, 0.8821f, -0.5f, 0.1179f, 0.8821f, -0.8333f, 0.0f, 0.5f, -0.8333f, 0.0f, 0.0f,
        0.0f, 0.3536f, 0.6464f, -0.5f, 0.3536f, 0.6464f, -0.5f, 0.0f, 0.5f, -0.5f, 0.0f, 0.0f,
        -1.5f, 0.0f, 0.0f, -1.5f, 0.0f, -0.5f, -0.5f, 0.3536f, -1.354f, 0.0f, 0.3536f, -1.354f,
        -1.167f, 0.0f, 0.0f, -1.167f, 0.0f, -0.5f, -0.5f, 0.1179f, -1.118f, 0.0f, 0.1179f, -1.118f,
        -0.8333f, 0.0f, 0.0f, -0.8333f, 0.0f, -0.5f, -0.5f, -0.1179f, -0.8821f, 0.0f, -0.1179f, -0.8821f,
        -0.5f, 0.0f, 0.0f, -0.5f, 0.0f, -0.5f, -0.5f, -0.3536f, -0.6464f, 0.0f, -0.3536f, -0.6464f,
        0.0f, 0.3536f, -1.354f, 0.5f, 0.3536f, -1.354f, 1.0f, 0.5f, -0.5f, 1.0f, 0.5f, 0.0f,
        0.0f, 0.1179f, -1.118f, 0.5f, 0.1179f, -1.118f, 1.0f, 0.1667f, -0.5f, 1.0f, 0.1667f, 0.0f,
        0.0f, -0.1179f, -0.8821f, 0.5f, -0.1179f, -0.8821f, 1.0f, -0.1667f, -0.5f, 1.0f, -0.1667f, 0.0f,
        0.0f, -0.3536f, -0.6464f, 0.5f, -0.3536f, -0.6464f, 1.0f, -0.5f, -0.5f, 1.0f, -0.5f, 0.0f,
    };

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

    static int MakePipeline(int vertexShader, int hullShader, int domainShader, int pixelShader, bool wireframe)
    {
        ZP.zp_pipeline_begin(vertexShader, pixelShader);
        ZP.zp_pipeline_tessellation(hullShader, domainShader, 16);
        ZP.zp_pipeline_vertex_buffer(0, 12, ZP.ZP_STEP_VERTEX);
        ZP.zp_pipeline_attribute(0, ZP.ZP_VERTEX_FLOAT3, 0, 0);
        ZP.zp_pipeline_topology(ZP.ZP_TOPOLOGY_PATCHES);
        ZP.zp_pipeline_raster(ZP.ZP_CULL_NONE, ZP.ZP_FRONT_CW, wireframe);
        ZP.zp_pipeline_depth(true, true, ZP.ZP_COMPARE_LESS);
        SrgbTarget.PipelineTargets();
        return ZP.zp_pipeline_make("SimpleBezier11");
    }

    static string PartitionName(int mode)
    {
        if (mode == PARTITION_FRACTIONAL_EVEN) return "Fractional Even";
        if (mode == PARTITION_FRACTIONAL_ODD) return "Fractional Odd";
        return "Integer";
    }

    public static int Main(string[] args)
    {
        int driverType = ZP.ZP_DRIVER_OPENGL;
        int frames = 0;
        string shot = null;
        float g_fSubdivs = 8;
        bool g_bDrawWires = false;
        int g_iPartitionMode = PARTITION_INTEGER;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "gl") driverType = ZP.ZP_DRIVER_OPENGL;
            else if (args[i] == "vulkan") driverType = ZP.ZP_DRIVER_VULKAN;
            else if (args[i] == "d3d12") driverType = ZP.ZP_DRIVER_D3D12;
            else if (args[i] == "frames" && i + 1 < args.Length) frames = int.Parse(args[++i]);
            else if (args[i] == "subdivs" && i + 1 < args.Length) g_fSubdivs = float.Parse(args[++i]);
            else if (args[i] == "wires" && i + 1 < args.Length) g_bDrawWires = int.Parse(args[++i]) != 0;
            else if (args[i] == "partition" && i + 1 < args.Length)
            {
                string mode = args[++i];
                if (mode == "even") g_iPartitionMode = PARTITION_FRACTIONAL_EVEN;
                else if (mode == "odd") g_iPartitionMode = PARTITION_FRACTIONAL_ODD;
                else g_iPartitionMode = PARTITION_INTEGER;
            }
            else if (args[i] == "--shot" && i + 1 < args.Length) shot = args[++i];
        }

        ZP.zp_set_headless(frames > 0);
        if (!ZP.zp_open(driverType, "SimpleBezier11", 640, 480, false))
        {
            Console.WriteLine("SimpleBezier11: " + Error());
            return 1;
        }

        if (!ZP.zp_caps_tessellation() || ZP.zp_caps_max_patch_control_points() < 16)
        {
            Console.WriteLine("SKIP: SimpleBezier11: this device has no tessellation stages with 16 control points a patch.");
            ZP.zp_close();
            return 0;
        }

        string dir = Environment.GetEnvironmentVariable("PRISMA_CS_DIR");
        SrgbTarget srgbTarget = new SrgbTarget();
        if (!srgbTarget.Create(dir + "/.."))
        {
            Console.WriteLine("SimpleBezier11: " + Error());
            ZP.zp_close();
            return 1;
        }
        int g_pVertexShader = ZP.zp_shader_load(dir + "/shaders/BezierVS.vert.zps");
        int g_pHullShader = ZP.zp_shader_load(dir + "/shaders/BezierHS.tesc.zps");
        int[] g_pDomainShaders = new int[3];
        g_pDomainShaders[PARTITION_INTEGER] = ZP.zp_shader_load(dir + "/shaders/BezierDS_Integer.tese.zps");
        g_pDomainShaders[PARTITION_FRACTIONAL_EVEN] = ZP.zp_shader_load(dir + "/shaders/BezierDS_FracEven.tese.zps");
        g_pDomainShaders[PARTITION_FRACTIONAL_ODD] = ZP.zp_shader_load(dir + "/shaders/BezierDS_FracOdd.tese.zps");
        int g_pPixelShader = ZP.zp_shader_load(dir + "/shaders/BezierPS.frag.zps");
        int g_pSolidColorPS = ZP.zp_shader_load(dir + "/shaders/SolidColorPS.frag.zps");
        if (g_pVertexShader == 0 || g_pHullShader == 0 || g_pDomainShaders[0] == 0 || g_pDomainShaders[1] == 0 ||
            g_pDomainShaders[2] == 0 || g_pPixelShader == 0 || g_pSolidColorPS == 0)
        {
            Console.WriteLine("SimpleBezier11: " + Error());
            ZP.zp_close();
            return 1;
        }

        // One pipeline per partitioning mode, solid and (where the device has it) wireframe.
        bool wireframeCaps = ZP.zp_caps_wireframe();
        int[] solidPipelines = new int[3];
        int[] wirePipelines = new int[3];
        bool pipelinesOk = true;
        for (int mode = 0; mode < 3; mode++)
        {
            solidPipelines[mode] = MakePipeline(g_pVertexShader, g_pHullShader, g_pDomainShaders[mode], g_pPixelShader, false);
            wirePipelines[mode] = wireframeCaps ? MakePipeline(g_pVertexShader, g_pHullShader, g_pDomainShaders[mode], g_pSolidColorPS, true) : 0;
            if (solidPipelines[mode] == 0 || (wireframeCaps && wirePipelines[mode] == 0))
            {
                pipelinesOk = false;
            }
        }
        if (!wireframeCaps)
        {
            Console.WriteLine("SimpleBezier11: this device has no wireframe fill, so Toggle Wires stays off.");
            g_bDrawWires = false;
        }

        int g_pControlPointVB = ZP.zp_buffer_create(ZP.ZP_BUFFER_VERTEX, ZP.ZP_UPDATE_STATIC, ZP.ZP_INDEX_U16, g_MobiusStrip.Length * 4);
        int g_pcbPerFrame = ZP.zp_buffer_create(ZP.ZP_BUFFER_UNIFORM, ZP.ZP_UPDATE_DYNAMIC, ZP.ZP_INDEX_U16, 80);
        if (!pipelinesOk || g_pControlPointVB == 0 || g_pcbPerFrame == 0)
        {
            Console.WriteLine("SimpleBezier11: " + Error());
            ZP.zp_close();
            return 1;
        }
        ZP.zp_buffer_update_f32(g_pControlPointVB, 0, g_MobiusStrip, g_MobiusStrip.Length);

        ModelViewerCamera g_Camera = new ModelViewerCamera();
        float[] vecEye = DxMath.XMVectorSet(1.0f, 1.5f, -3.5f, 0.0f);
        float[] vecAt = DxMath.XMVectorSet(0.0f, 0.0f, 0.0f, 0.0f);
        g_Camera.SetViewParams(vecEye, vecAt);
        g_Camera.ResetKey = Keys.KEY_BACKSPACE;

        int width = ZP.zp_width();
        int height = ZP.zp_height();
        float fAspectRatio = width / (float)height;
        g_Camera.SetProjParams(DxMath.XM_PI / 4, fAspectRatio, 0.1f, 20.0f);
        g_Camera.SetWindow(width, height);
        g_Camera.SetButtonMasks(ModelViewerCamera.MOUSE_MIDDLE_BUTTON, ModelViewerCamera.MOUSE_WHEEL, ModelViewerCamera.MOUSE_LEFT_BUTTON);

        g_fSubdivs = Math.Max((float)MIN_DIVS, Math.Min((float)MAX_DIVS, g_fSubdivs));
        Slider subdivsSlider = new Slider(10 * MIN_DIVS, 10 * MAX_DIVS, (int)(g_fSubdivs * 10));
        g_fSubdivs = subdivsSlider.Value / 10.0f;
        CheckBox toggleLines = new CheckBox(g_bDrawWires);
        Console.WriteLine($"Patch Divisions: {g_fSubdivs:F1}");
        Console.WriteLine("Partitioning: " + PartitionName(g_iPartitionMode));
        Console.WriteLine("Toggle Wires: " + (g_bDrawWires ? "on" : "off"));

        float[] cb = new float[20];
        int frame = 0;
        int status = 0;
        while (!ZP.zp_should_close())
        {
            ZP.zp_frame_begin();

            if (subdivsSlider.HandleKeyboard())
            {
                g_fSubdivs = subdivsSlider.Value / 10.0f;
                Console.WriteLine($"Patch Divisions: {g_fSubdivs:F1}");
            }
            if (wireframeCaps && toggleLines.HandleKeyboardKey(Keys.KEY_W))
            {
                g_bDrawWires = toggleLines.Checked;
                Console.WriteLine("Toggle Wires: " + (g_bDrawWires ? "on" : "off"));
            }
            int picked = -1;
            if (ZP.zp_key_pressed(Keys.KEY_1)) picked = PARTITION_INTEGER;
            if (ZP.zp_key_pressed(Keys.KEY_2)) picked = PARTITION_FRACTIONAL_EVEN;
            if (ZP.zp_key_pressed(Keys.KEY_3)) picked = PARTITION_FRACTIONAL_ODD;
            if (picked >= 0 && picked != g_iPartitionMode)
            {
                g_iPartitionMode = picked;
                Console.WriteLine("Partitioning: " + PartitionName(g_iPartitionMode));
            }

            g_Camera.Poll();
            g_Camera.FrameMove();

            float[] mViewProjection = DxMath.XMMatrixMultiply(g_Camera.GetViewMatrix(), g_Camera.GetProjMatrix());
            float[] tViewProjection = DxMath.XMMatrixTranspose(mViewProjection);
            float[] eyePt = g_Camera.GetEyePt();
            for (int i = 0; i < 16; i++)
            {
                cb[i] = tViewProjection[i];
            }
            cb[16] = eyePt[0];
            cb[17] = eyePt[1];
            cb[18] = eyePt[2];
            cb[19] = g_fSubdivs;
            ZP.zp_buffer_update_f32(g_pcbPerFrame, 0, cb, cb.Length);

            srgbTarget.BeginPass(0.05f, 0.05f, 0.05f, 0.0f);
            ZP.zp_bind_uniform_buffer(0, g_pcbPerFrame, 0, 80);
            ZP.zp_bind_pipeline(g_bDrawWires ? wirePipelines[g_iPartitionMode] : solidPipelines[g_iPartitionMode]);
            ZP.zp_bind_vertex_buffer(0, g_pControlPointVB, 0);
            ZP.zp_draw(g_MobiusStrip.Length / 3, 0, 1, 0);
            ZP.zp_pass_close();
            srgbTarget.CopyToWindow();

            frame++;
            if (frames > 0 && frame >= frames)
            {
                if (shot != null && !ZP.zp_screenshot(shot))
                {
                    Console.WriteLine("SimpleBezier11: " + Error());
                    status = 1;
                }
                ZP.zp_set_should_close(true);
            }
            ZP.zp_frame_end();
            ZP.zp_present();
        }

        for (int mode = 0; mode < 3; mode++)
        {
            ZP.zp_pipeline_destroy(solidPipelines[mode]);
            if (wirePipelines[mode] != 0) ZP.zp_pipeline_destroy(wirePipelines[mode]);
            ZP.zp_shader_destroy(g_pDomainShaders[mode]);
        }
        ZP.zp_buffer_destroy(g_pcbPerFrame);
        ZP.zp_buffer_destroy(g_pControlPointVB);
        ZP.zp_shader_destroy(g_pSolidColorPS);
        ZP.zp_shader_destroy(g_pPixelShader);
        ZP.zp_shader_destroy(g_pHullShader);
        ZP.zp_shader_destroy(g_pVertexShader);
        srgbTarget.Destroy();
        ZP.zp_close();
        return status;
    }
}
