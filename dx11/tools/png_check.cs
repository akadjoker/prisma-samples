// Decodes the PNG files given as arguments with Png.Load and writes the RGBA8 bytes next to each file as <file>.rgba.
// Run: prisma_cs run --lib external/prisma/bindings/zenc/ZPrisma.cs --lib dx11/common/Tga.cs --lib dx11/common/Inflate.cs --lib dx11/common/Png.cs dx11/tools/png_check.cs <files>

static class PngCheck
{
    public static int Main(string[] args)
    {
        int failed = 0;
        for (int i = 0; i < args.Length; i++)
        {
            RgbaImage image = Png.Load(args[i]);
            if (image == null)
            {
                Console.WriteLine("FAIL " + args[i]);
                failed++;
                continue;
            }
            File.WriteAllBytes(args[i] + ".rgba", image.Rgba);
            Console.WriteLine("ok " + args[i] + " " + image.Width + " " + image.Height);
        }
        return failed;
    }
}
