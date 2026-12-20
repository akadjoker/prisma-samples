// Windows bitmap reader (BITMAPFILEHEADER + BITMAPINFOHEADER or newer; BI_RGB and BI_BITFIELDS; 1, 4, 8, 16, 24 and 32 bits per pixel; rows are padded to
// 4 bytes and stored bottom-up unless the height is negative). It stands in for the BMP reading of D3DXCreateTextureFromFile of the DirectX SDK samples.
// The result is RGBA8 with the first row at the top; bitmaps without an alpha channel are opaque.

static class Bmp
{
    static int U16(byte[] d, int at)
    {
        return d[at] | (d[at + 1] << 8);
    }

    static int S32(byte[] d, int at)
    {
        return (int)((uint)d[at] | ((uint)d[at + 1] << 8) | ((uint)d[at + 2] << 16) | ((uint)d[at + 3] << 24));
    }

    public static RgbaImage Load(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        if (d == null || d.Length < 54 || d[0] != 'B' || d[1] != 'M')
        {
            Console.WriteLine("Bmp: cannot read " + path);
            return null;
        }
        int pixelOffset = S32(d, 10);
        int headerSize = S32(d, 14);
        if (headerSize < 40)
        {
            Console.WriteLine("Bmp: " + path + ": the old BITMAPCOREHEADER is not supported");
            return null;
        }
        int width = S32(d, 18);
        int height = S32(d, 22);
        int bpp = U16(d, 28);
        int compression = S32(d, 30);
        int colors = S32(d, 46);
        bool bottomUp = height > 0;
        if (height < 0)
        {
            height = -height;
        }
        if (width <= 0 || height <= 0 || (compression != 0 && compression != 3))
        {
            Console.WriteLine("Bmp: " + path + ": compression " + compression + " is not supported");
            return null;
        }
        int[] masks = new int[] { 0xFF0000, 0x00FF00, 0x0000FF, 0 };
        int paletteAt = 14 + headerSize;
        if (compression == 3)
        {
            if (bpp != 16 && bpp != 32)
            {
                Console.WriteLine("Bmp: " + path + ": bit fields need 16 or 32 bits per pixel");
                return null;
            }
            masks[0] = S32(d, 54);
            masks[1] = S32(d, 58);
            masks[2] = S32(d, 62);
            if (headerSize >= 56)
            {
                masks[3] = S32(d, 66);
            }
            else if (headerSize == 40)
            {
                paletteAt += 12;
            }
        }
        else if (bpp == 16)
        {
            masks[0] = 0x7C00;
            masks[1] = 0x03E0;
            masks[2] = 0x001F;
        }
        byte[] palette = null;
        if (bpp <= 8)
        {
            int count = colors != 0 ? colors : (1 << bpp);
            palette = new byte[count * 4];
            for (int i = 0; i < count; i++)
            {
                palette[i * 4] = d[paletteAt + i * 4 + 2];
                palette[i * 4 + 1] = d[paletteAt + i * 4 + 1];
                palette[i * 4 + 2] = d[paletteAt + i * 4];
                palette[i * 4 + 3] = 255;
            }
        }
        else if (bpp != 16 && bpp != 24 && bpp != 32)
        {
            Console.WriteLine("Bmp: " + path + ": " + bpp + " bits per pixel are not supported");
            return null;
        }
        int stride = ((width * bpp + 31) / 32) * 4;
        if (pixelOffset + stride * height > d.Length)
        {
            Console.WriteLine("Bmp: " + path + ": truncated file");
            return null;
        }
        RgbaImage image = new RgbaImage();
        image.Width = width;
        image.Height = height;
        image.Rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            int row = pixelOffset + (bottomUp ? height - 1 - y : y) * stride;
            for (int x = 0; x < width; x++)
            {
                int o = (y * width + x) * 4;
                if (bpp <= 8)
                {
                    int index;
                    if (bpp == 8)
                    {
                        index = d[row + x];
                    }
                    else if (bpp == 4)
                    {
                        index = (d[row + x / 2] >> ((x & 1) == 0 ? 4 : 0)) & 15;
                    }
                    else
                    {
                        index = (d[row + x / 8] >> (7 - (x & 7))) & 1;
                    }
                    if (index * 4 >= palette.Length)
                    {
                        index = 0;
                    }
                    image.Rgba[o] = palette[index * 4];
                    image.Rgba[o + 1] = palette[index * 4 + 1];
                    image.Rgba[o + 2] = palette[index * 4 + 2];
                    image.Rgba[o + 3] = 255;
                }
                else if (bpp == 24)
                {
                    image.Rgba[o] = d[row + x * 3 + 2];
                    image.Rgba[o + 1] = d[row + x * 3 + 1];
                    image.Rgba[o + 2] = d[row + x * 3];
                    image.Rgba[o + 3] = 255;
                }
                else
                {
                    int v;
                    if (bpp == 16)
                    {
                        v = U16(d, row + x * 2);
                    }
                    else
                    {
                        v = S32(d, row + x * 4);
                    }
                    image.Rgba[o] = Channel(v, masks[0]);
                    image.Rgba[o + 1] = Channel(v, masks[1]);
                    image.Rgba[o + 2] = Channel(v, masks[2]);
                    image.Rgba[o + 3] = masks[3] != 0 ? Channel(v, masks[3]) : (byte)255;
                }
            }
        }
        return image;
    }

    // the bits selected by mask, scaled to 0..255
    static byte Channel(int value, int mask)
    {
        uint m = (uint)mask;
        if (m == 0)
        {
            return 0;
        }
        int shift = 0;
        while ((m & 1) == 0)
        {
            m >>= 1;
            shift++;
        }
        uint bits = ((uint)value >> shift) & m;
        // scale: bits * 255 / m, in 64 bits so a 32 bit mask cannot overflow
        ulong wide = (ulong)bits * 255UL + (ulong)(m / 2);
        return (byte)(wide / (ulong)m);
    }
}
