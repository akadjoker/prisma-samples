// Truevision TGA 2.0 reader (the format specification: image types 1/2/3 uncompressed colour-mapped, true colour and grey, 9/10/11 the same run-length
// encoded; 8, 15, 16, 24 and 32 bits per pixel; bit 5 of the descriptor is the top-left origin flag, bit 4 the right-to-left flag). It stands in for the TGA
// reading of D3DXCreateTextureFromFile of the DirectX SDK samples. The result is RGBA8 with the first row at the top, like the other loaders.

class RgbaImage
{
    public int Width = 0;
    public int Height = 0;
    public byte[] Rgba;
}

static class Tga
{
    public static RgbaImage Load(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        if (d == null || d.Length < 18)
        {
            Console.WriteLine("Tga: cannot read " + path);
            return null;
        }
        int idLength = d[0];
        int mapType = d[1];
        int type = d[2];
        int mapFirst = d[3] | (d[4] << 8);
        int mapLength = d[5] | (d[6] << 8);
        int mapBits = d[7];
        int width = d[12] | (d[13] << 8);
        int height = d[14] | (d[15] << 8);
        int bpp = d[16];
        int descriptor = d[17];
        bool rle = type >= 9;
        int baseType = rle ? type - 8 : type;
        if (baseType != 1 && baseType != 2 && baseType != 3)
        {
            Console.WriteLine("Tga: " + path + ": image type " + type + " is not supported");
            return null;
        }
        if (width <= 0 || height <= 0)
        {
            Console.WriteLine("Tga: " + path + ": empty image");
            return null;
        }
        if (baseType == 1 && (mapType != 1 || (bpp != 8 && bpp != 16)))
        {
            Console.WriteLine("Tga: " + path + ": unsupported colour-mapped layout");
            return null;
        }
        if (baseType != 1 && bpp != 8 && bpp != 15 && bpp != 16 && bpp != 24 && bpp != 32)
        {
            Console.WriteLine("Tga: " + path + ": " + bpp + " bits per pixel are not supported");
            return null;
        }
        int at = 18 + idLength;
        int mapBytes = (mapBits + 7) / 8;
        byte[] palette = null;
        if (mapType == 1)
        {
            palette = new byte[(mapFirst + mapLength) * 4];
            for (int i = 0; i < mapLength; i++)
            {
                DecodePixel(d, at + i * mapBytes, mapBits, palette, (mapFirst + i) * 4);
            }
            at += mapLength * mapBytes;
        }
        int pixelBytes = (bpp + 7) / 8;
        byte[] raw = new byte[width * height * pixelBytes];
        if (!rle)
        {
            if (at + raw.Length > d.Length)
            {
                Console.WriteLine("Tga: " + path + ": truncated file");
                return null;
            }
            for (int i = 0; i < raw.Length; i++)
            {
                raw[i] = d[at + i];
            }
        }
        else
        {
            int outAt = 0;
            while (outAt < raw.Length)
            {
                if (at >= d.Length)
                {
                    Console.WriteLine("Tga: " + path + ": truncated run-length data");
                    return null;
                }
                int packet = d[at++];
                int count = (packet & 0x7F) + 1;
                if ((packet & 0x80) != 0)
                {
                    for (int i = 0; i < count && outAt < raw.Length; i++)
                    {
                        for (int b = 0; b < pixelBytes; b++)
                        {
                            raw[outAt++] = d[at + b];
                        }
                    }
                    at += pixelBytes;
                }
                else
                {
                    for (int i = 0; i < count * pixelBytes && outAt < raw.Length; i++)
                    {
                        raw[outAt++] = d[at++];
                    }
                }
            }
        }

        RgbaImage image = new RgbaImage();
        image.Width = width;
        image.Height = height;
        image.Rgba = new byte[width * height * 4];
        bool topOrigin = (descriptor & 0x20) != 0;
        bool rightOrigin = (descriptor & 0x10) != 0;
        byte[] px = new byte[4];
        for (int y = 0; y < height; y++)
        {
            int dstY = topOrigin ? y : height - 1 - y;
            for (int x = 0; x < width; x++)
            {
                int dstX = rightOrigin ? width - 1 - x : x;
                int src = (y * width + x) * pixelBytes;
                int dst = (dstY * width + dstX) * 4;
                if (baseType == 1)
                {
                    int index = raw[src];
                    if (pixelBytes == 2)
                    {
                        index = raw[src] | (raw[src + 1] << 8);
                    }
                    if (index >= mapFirst + mapLength)
                    {
                        index = 0;
                    }
                    image.Rgba[dst] = palette[index * 4];
                    image.Rgba[dst + 1] = palette[index * 4 + 1];
                    image.Rgba[dst + 2] = palette[index * 4 + 2];
                    image.Rgba[dst + 3] = palette[index * 4 + 3];
                }
                else if (baseType == 3)
                {
                    image.Rgba[dst] = raw[src];
                    image.Rgba[dst + 1] = raw[src];
                    image.Rgba[dst + 2] = raw[src];
                    image.Rgba[dst + 3] = pixelBytes == 2 ? raw[src + 1] : (byte)255;
                }
                else
                {
                    DecodePixel(raw, src, bpp, image.Rgba, dst);
                }
            }
        }
        return image;
    }

    // one pixel of 15, 16, 24 or 32 bits (B, G, R[, A] in the file) to R, G, B, A
    static void DecodePixel(byte[] s, int at, int bits, byte[] output, int outAt)
    {
        if (bits == 24)
        {
            output[outAt] = s[at + 2];
            output[outAt + 1] = s[at + 1];
            output[outAt + 2] = s[at];
            output[outAt + 3] = 255;
        }
        else if (bits == 32)
        {
            output[outAt] = s[at + 2];
            output[outAt + 1] = s[at + 1];
            output[outAt + 2] = s[at];
            output[outAt + 3] = s[at + 3];
        }
        else if (bits == 8)
        {
            output[outAt] = s[at];
            output[outAt + 1] = s[at];
            output[outAt + 2] = s[at];
            output[outAt + 3] = 255;
        }
        else
        {
            // 15 / 16 bits: A1 R5 G5 B5 little endian; the attribute bit is ignored, alpha is opaque
            int v = s[at] | (s[at + 1] << 8);
            int r = (v >> 10) & 31;
            int g = (v >> 5) & 31;
            int b = v & 31;
            output[outAt] = (byte)((r << 3) | (r >> 2));
            output[outAt + 1] = (byte)((g << 3) | (g >> 2));
            output[outAt + 2] = (byte)((b << 3) | (b >> 2));
            output[outAt + 3] = 255;
        }
    }
}

static class RgbaTexture
{
    // a sampled RGBA8 texture with the whole mip chain (zp_texture_generate_mipmaps is a GPU box filter, the filter D3DX uses by default for the chain)
    public static int Create(RgbaImage image, bool forceSrgb)
    {
        if (image == null)
        {
            return 0;
        }
        int format = forceSrgb ? ZP.ZP_FORMAT_RGBA8_SRGB : ZP.ZP_FORMAT_RGBA8;
        int texture = ZP.zp_texture_create(ZP.ZP_TEXTURE_2D, format, image.Width, image.Height, 1, 0, 1, ZP.ZP_TEXTURE_SAMPLED);
        if (texture == 0)
        {
            return 0;
        }
        ZP.zp_texture_update(texture, 0, 0, image.Rgba, image.Rgba.Length);
        ZP.zp_texture_generate_mipmaps(texture);
        return texture;
    }
}
