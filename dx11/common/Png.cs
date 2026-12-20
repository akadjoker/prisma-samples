// Ported from stb_image.h v2.23 (public domain, Sean Barrett): the PNG decoder
// (stbi__parse_png_file and the functions it calls, l.4338-4998 of stb_image.h v2.23), as RGBA8
// (stbi_load with req_comp 4). The IDAT stream is inflated by Inflate (stbi__parse_zlib), with its
// output array growing as stbi__zexpand does (Inflate.Expandable). Where the original uses a pointer, this uses an array and an offset.
// 16-bit samples are kept as little-endian byte pairs in the byte array of the original
// (stbi__uint16 view of the same memory) and reduced to 8 bits at the end (stbi__convert_16_to_8).
// CgBI (Apple) files are refused, and only the load scan is ported (no header-only or type-only
// scans).

class PngDecoder
{
    const int STBI__F_none = 0;
    const int STBI__F_sub = 1;
    const int STBI__F_up = 2;
    const int STBI__F_avg = 3;
    const int STBI__F_paeth = 4;
    const int STBI__F_avg_first = 5;
    const int STBI__F_paeth_first = 6;

    static int[] first_row_filter = new int[] { STBI__F_none, STBI__F_sub, STBI__F_none,
        STBI__F_avg_first, STBI__F_paeth_first };
    static int[] depth_scale_table = new int[] { 0, 0xff, 0x55, 0, 0x11, 0, 0, 0, 0x01 };
    static int[] xorig = new int[] { 0, 4, 0, 2, 0, 1, 0 };
    static int[] yorig = new int[] { 0, 0, 4, 0, 2, 0, 1 };
    static int[] xspc = new int[] { 8, 8, 4, 4, 2, 2, 1 };
    static int[] yspc = new int[] { 8, 8, 8, 4, 4, 2, 2 };

    byte[] file;
    int fileAt;
    int img_x;
    int img_y;
    int img_n;
    int img_out_n;

    byte[] idata;
    byte[] expanded;
    byte[] pngOut;
    int depth;
    uint chunkType;
    int zlibLength;

    string error = "";

    public string Error
    {
        get {
            return error;
        }
    }

    bool Fail(string reason)
    {
        error = reason;
        return false;
    }

    // stbi__get8
    int Get8()
    {
        if (fileAt < file.Length)
        {
            return file[fileAt++];
        }
        return 0;
    }

    // stbi__skip
    void Skip(long n)
    {
        if (n < 0 || n > file.Length - fileAt)
        {
            fileAt = file.Length;
            return;
        }
        fileAt += (int) n;
    }

    // stbi__getn
    bool Getn(byte[] buffer, int at, int n)
    {
        if (fileAt + n <= file.Length)
        {
            Array.Copy(file, fileAt, buffer, at, n);
            fileAt += n;
            return true;
        }
        return false;
    }

    // stbi__get16be, l.1533-1537
    int Get16be()
    {
        int z = Get8();
        return (z << 8) + Get8();
    }

    // stbi__get32be, l.1539-1543
    uint Get32be()
    {
        uint z = (uint) Get16be();
        return (z << 16) + (uint) Get16be();
    }

    // stbi__addsizes_valid, l.907-917
    static bool AddSizesValid(int a, int b)
    {
        if (b < 0)
        {
            return false;
        }
        return a <= 0x7FFFFFFF - b;
    }

    // stbi__mul2sizes_valid, l.919-925
    static bool Mul2SizesValid(int a, int b)
    {
        if (a < 0 || b < 0)
        {
            return false;
        }
        if (b == 0)
        {
            return true;
        }
        return a <= 0x7FFFFFFF / b;
    }

    // stbi__mad2sizes_valid, l.927-931
    static bool Mad2SizesValid(int a, int b, int add)
    {
        return Mul2SizesValid(a, b) && AddSizesValid(a * b, add);
    }

    // stbi__mad3sizes_valid, l.933-938
    static bool Mad3SizesValid(int a, int b, int c, int add)
    {
        return Mul2SizesValid(a, b) && Mul2SizesValid(a * b, c) && AddSizesValid(a * b * c, add);
    }

    // stbi__get_chunk_header, l.4338-4344 (the chunk length is returned as a long and the type is
    // kept in chunkType)
    long GetChunkHeader()
    {
        long length = Get32be();
        chunkType = Get32be();
        return length;
    }

    static uint PngType(char a, char b, char c, char d)
    {
        return ((uint) a << 24) + ((uint) b << 16) + ((uint) c << 8) + (uint) d;
    }

    // stbi__check_png_header, l.4346-4353
    bool CheckPngHeader()
    {
        byte[] png_sig = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        for (int i = 0; i < 8; ++i)
        {
            if (Get8() != png_sig[i])
            {
                return Fail("Not a PNG");
            }
        }
        return true;
    }

    // stbi__paeth, l.4383-4392
    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = p - a;
        int pb = p - b;
        int pc = p - c;
        if (pa < 0)
        {
            pa = -pa;
        }
        if (pb < 0)
        {
            pb = -pb;
        }
        if (pc < 0)
        {
            pc = -pc;
        }
        if (pa <= pb && pa <= pc)
        {
            return a;
        }
        if (pb <= pc)
        {
            return b;
        }
        return c;
    }

    // stbi__create_png_image_raw, l.4397-4607 (raw is the inflated data starting at rawAt; the
    // result is in pngOut)
    bool CreatePngImageRaw(byte[] raw, int rawAt, int raw_len, int out_n, int x, int y, int depth,
            int color)
    {
        int bytes = (depth == 16 ? 2 : 1);
        int i, j, stride = x * out_n * bytes;
        long img_len;
        int img_width_bytes;
        int k;

        int output_bytes = out_n * bytes;
        int filter_bytes = img_n * bytes;
        int width = x;

        if (!Mad3SizesValid(x, y, output_bytes, 0))
        {
            return Fail("Out of memory");
        }
        pngOut = new byte[x * y * output_bytes];

        if (!Mad3SizesValid(img_n, x, depth, 7))
        {
            return Fail("Corrupt PNG");
        }
        img_width_bytes = (((img_n * x * depth) + 7) >> 3);
        img_len = ((long) img_width_bytes + 1) * y;

        if (raw_len < img_len)
        {
            return Fail("Corrupt PNG");
        }

        for (j = 0; j < y; ++j)
        {
            int cur = stride * j;
            int prior;
            int filter = raw[rawAt++];

            if (filter > 4)
            {
                return Fail("Corrupt PNG");
            }

            if (depth < 8)
            {
                cur += x * out_n - img_width_bytes;
                filter_bytes = 1;
                width = img_width_bytes;
            }
            prior = cur - stride;

            if (j == 0)
            {
                filter = first_row_filter[filter];
            }

            for (k = 0; k < filter_bytes; ++k)
            {
                if (filter == STBI__F_none)
                {
                    pngOut[cur + k] = raw[rawAt + k];
                }
                else if (filter == STBI__F_sub)
                {
                    pngOut[cur + k] = raw[rawAt + k];
                }
                else if (filter == STBI__F_up)
                {
                    pngOut[cur + k] = (byte) ((raw[rawAt + k] + pngOut[prior + k]) & 255);
                }
                else if (filter == STBI__F_avg)
                {
                    pngOut[cur + k] = (byte) ((raw[rawAt + k] + (pngOut[prior + k] >> 1)) & 255);
                }
                else if (filter == STBI__F_paeth)
                {
                    pngOut[cur + k] =
                            (byte) ((raw[rawAt + k] + Paeth(0, pngOut[prior + k], 0)) & 255);
                }
                else if (filter == STBI__F_avg_first)
                {
                    pngOut[cur + k] = raw[rawAt + k];
                }
                else if (filter == STBI__F_paeth_first)
                {
                    pngOut[cur + k] = raw[rawAt + k];
                }
            }

            if (depth == 8)
            {
                if (img_n != out_n)
                {
                    pngOut[cur + img_n] = 255;
                }
                rawAt += img_n;
                cur += out_n;
                prior += out_n;
            }
            else if (depth == 16)
            {
                if (img_n != out_n)
                {
                    pngOut[cur + filter_bytes] = 255;
                    pngOut[cur + filter_bytes + 1] = 255;
                }
                rawAt += filter_bytes;
                cur += output_bytes;
                prior += output_bytes;
            }
            else
            {
                rawAt += 1;
                cur += 1;
                prior += 1;
            }

            if (depth < 8 || img_n == out_n)
            {
                int nk = (width - 1) * filter_bytes;
                if (filter == STBI__F_none)
                {
                    Array.Copy(raw, rawAt, pngOut, cur, nk);
                }
                else if (filter == STBI__F_sub)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] =
                                (byte) ((raw[rawAt + k] + pngOut[cur + k - filter_bytes]) & 255);
                    }
                }
                else if (filter == STBI__F_up)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] = (byte) ((raw[rawAt + k] + pngOut[prior + k]) & 255);
                    }
                }
                else if (filter == STBI__F_avg)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] =
                                (byte) ((raw[rawAt + k] +
                                                ((pngOut[prior + k] +
                                                         pngOut[cur + k - filter_bytes]) >>
                                                        1)) &
                                        255);
                    }
                }
                else if (filter == STBI__F_paeth)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] =
                                (byte) ((raw[rawAt + k] +
                                                Paeth(pngOut[cur + k - filter_bytes],
                                                        pngOut[prior + k],
                                                        pngOut[prior + k - filter_bytes])) &
                                        255);
                    }
                }
                else if (filter == STBI__F_avg_first)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] =
                                (byte) ((raw[rawAt + k] + (pngOut[cur + k - filter_bytes] >> 1)) &
                                        255);
                    }
                }
                else if (filter == STBI__F_paeth_first)
                {
                    for (k = 0; k < nk; ++k)
                    {
                        pngOut[cur + k] =
                                (byte) ((raw[rawAt + k] +
                                                Paeth(pngOut[cur + k - filter_bytes], 0, 0)) &
                                        255);
                    }
                }
                rawAt += nk;
            }
            else
            {
                if (filter == STBI__F_none)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] = raw[rawAt + k];
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_sub)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] =
                                    (byte) ((raw[rawAt + k] + pngOut[cur + k - output_bytes]) &
                                            255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_up)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] = (byte) ((raw[rawAt + k] + pngOut[prior + k]) & 255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_avg)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] =
                                    (byte) ((raw[rawAt + k] +
                                                    ((pngOut[prior + k] +
                                                             pngOut[cur + k - output_bytes]) >>
                                                            1)) &
                                            255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_paeth)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] =
                                    (byte) ((raw[rawAt + k] +
                                                    Paeth(pngOut[cur + k - output_bytes],
                                                            pngOut[prior + k],
                                                            pngOut[prior + k - output_bytes])) &
                                            255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_avg_first)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] =
                                    (byte) ((raw[rawAt + k] +
                                                    (pngOut[cur + k - output_bytes] >> 1)) &
                                            255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }
                else if (filter == STBI__F_paeth_first)
                {
                    for (i = x - 1; i >= 1; --i)
                    {
                        for (k = 0; k < filter_bytes; ++k)
                        {
                            pngOut[cur + k] =
                                    (byte) ((raw[rawAt + k] +
                                                    Paeth(pngOut[cur + k - output_bytes], 0, 0)) &
                                            255);
                        }
                        pngOut[cur + filter_bytes] = 255;
                        rawAt += filter_bytes;
                        cur += output_bytes;
                        prior += output_bytes;
                    }
                }

                if (depth == 16)
                {
                    cur = stride * j;
                    for (i = 0; i < x; ++i)
                    {
                        pngOut[cur + filter_bytes + 1] = 255;
                        cur += output_bytes;
                    }
                }
            }
        }

        if (depth < 8)
        {
            for (j = 0; j < y; ++j)
            {
                int cur = stride * j;
                int inAt = stride * j + x * out_n - img_width_bytes;
                int scale = (color == 0) ? depth_scale_table[depth] : 1;

                if (depth == 4)
                {
                    for (k = x * img_n; k >= 2; k -= 2, ++inAt)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4)));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt]) & 0x0f));
                    }
                    if (k > 0)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4)));
                    }
                }
                else if (depth == 2)
                {
                    for (k = x * img_n; k >= 4; k -= 4, ++inAt)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 6)));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4) & 0x03));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 2) & 0x03));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt]) & 0x03));
                    }
                    if (k > 0)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 6)));
                    }
                    if (k > 1)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4) & 0x03));
                    }
                    if (k > 2)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 2) & 0x03));
                    }
                }
                else if (depth == 1)
                {
                    for (k = x * img_n; k >= 8; k -= 8, ++inAt)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 7)));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 6) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 5) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 3) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 2) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 1) & 0x01));
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt]) & 0x01));
                    }
                    if (k > 0)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 7)));
                    }
                    if (k > 1)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 6) & 0x01));
                    }
                    if (k > 2)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 5) & 0x01));
                    }
                    if (k > 3)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 4) & 0x01));
                    }
                    if (k > 4)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 3) & 0x01));
                    }
                    if (k > 5)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 2) & 0x01));
                    }
                    if (k > 6)
                    {
                        pngOut[cur++] = (byte) (scale * ((pngOut[inAt] >> 1) & 0x01));
                    }
                }
                if (img_n != out_n)
                {
                    int q;
                    cur = stride * j;
                    if (img_n == 1)
                    {
                        for (q = x - 1; q >= 0; --q)
                        {
                            pngOut[cur + q * 2 + 1] = 255;
                            pngOut[cur + q * 2 + 0] = pngOut[cur + q];
                        }
                    }
                    else
                    {
                        for (q = x - 1; q >= 0; --q)
                        {
                            pngOut[cur + q * 4 + 3] = 255;
                            pngOut[cur + q * 4 + 2] = pngOut[cur + q * 3 + 2];
                            pngOut[cur + q * 4 + 1] = pngOut[cur + q * 3 + 1];
                            pngOut[cur + q * 4 + 0] = pngOut[cur + q * 3 + 0];
                        }
                    }
                }
            }
        }
        else if (depth == 16)
        {
            int cur = 0;
            int count = x * y * out_n;
            for (i = 0; i < count; ++i)
            {
                byte hi = pngOut[cur];
                pngOut[cur] = pngOut[cur + 1];
                pngOut[cur + 1] = hi;
                cur += 2;
            }
        }

        return true;
    }

    // stbi__create_png_image, l.4609-4651 (image_data starts at image_dataAt)
    bool CreatePngImage(byte[] image_data, int image_dataAt, int image_data_len, int out_n,
            int depth, int color, int interlaced)
    {
        int bytes = (depth == 16 ? 2 : 1);
        int out_bytes = out_n * bytes;
        byte[] final;
        int p;
        if (interlaced == 0)
        {
            return CreatePngImageRaw(image_data, image_dataAt, image_data_len, out_n, img_x, img_y,
                    depth, color);
        }

        if (!Mad3SizesValid(img_x, img_y, out_bytes, 0))
        {
            return Fail("Out of memory");
        }
        final = new byte[img_x * img_y * out_bytes];
        for (p = 0; p < 7; ++p)
        {
            int i, j, x, y;
            x = (img_x - xorig[p] + xspc[p] - 1) / xspc[p];
            y = (img_y - yorig[p] + yspc[p] - 1) / yspc[p];
            if (x != 0 && y != 0)
            {
                long img_len = ((((long) img_n * x * depth + 7) >> 3) + 1) * y;
                if (!CreatePngImageRaw(image_data, image_dataAt, image_data_len, out_n, x, y, depth,
                            color))
                {
                    return false;
                }
                for (j = 0; j < y; ++j)
                {
                    for (i = 0; i < x; ++i)
                    {
                        int out_y = j * yspc[p] + yorig[p];
                        int out_x = i * xspc[p] + xorig[p];
                        Array.Copy(pngOut, (j * x + i) * out_bytes, final,
                                out_y * img_x * out_bytes + out_x * out_bytes, out_bytes);
                    }
                }
                image_dataAt += (int) img_len;
                image_data_len -= (int) img_len;
            }
        }
        pngOut = final;

        return true;
    }

    // stbi__compute_transparency, l.4653-4676
    bool ComputeTransparency(int[] tc, int out_n)
    {
        int pixel_count = img_x * img_y;
        int p = 0;

        if (out_n == 2)
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                pngOut[p + 1] = (byte) (pngOut[p] == tc[0] ? 0 : 255);
                p += 2;
            }
        }
        else
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                if (pngOut[p] == tc[0] && pngOut[p + 1] == tc[1] && pngOut[p + 2] == tc[2])
                {
                    pngOut[p + 3] = 0;
                }
                p += 4;
            }
        }
        return true;
    }

    int Sample16(int at)
    {
        int lo = pngOut[at];
        return lo | (pngOut[at + 1] << 8);
    }

    // stbi__compute_transparency16, l.4678-4701 (tc holds the 16-bit values)
    bool ComputeTransparency16(int[] tc, int out_n)
    {
        int pixel_count = img_x * img_y;
        int p = 0;

        if (out_n == 2)
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                int v = Sample16(p) == tc[0] ? 0 : 65535;
                pngOut[p + 2] = (byte) (v & 255);
                pngOut[p + 3] = (byte) (v >> 8);
                p += 4;
            }
        }
        else
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                if (Sample16(p) == tc[0] && Sample16(p + 2) == tc[1] && Sample16(p + 4) == tc[2])
                {
                    pngOut[p + 6] = 0;
                    pngOut[p + 7] = 0;
                }
                p += 8;
            }
        }
        return true;
    }

    // stbi__expand_png_palette, l.4703-4738
    bool ExpandPngPalette(byte[] palette, int len, int pal_img_n)
    {
        int pixel_count = img_x * img_y;
        byte[] p;
        byte[] orig = pngOut;
        int at = 0;

        if (!Mad2SizesValid(pixel_count, pal_img_n, 0))
        {
            return Fail("Out of memory");
        }
        p = new byte[pixel_count * pal_img_n];

        if (pal_img_n == 3)
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                int n = orig[i] * 4;
                p[at] = palette[n];
                p[at + 1] = palette[n + 1];
                p[at + 2] = palette[n + 2];
                at += 3;
            }
        }
        else
        {
            for (int i = 0; i < pixel_count; ++i)
            {
                int n = orig[i] * 4;
                p[at] = palette[n];
                p[at + 1] = palette[n + 1];
                p[at + 2] = palette[n + 2];
                p[at + 3] = palette[n + 3];
                at += 4;
            }
        }
        pngOut = p;

        return true;
    }

    // stbi__parse_zlib_header, l.4165-4175 (d starts at 0 and ends before len)
    bool ParseZlibHeader(byte[] d, int len)
    {
        int cmf = len > 0 ? d[0] : 0;
        int cm = cmf & 15;
        int flg = len > 1 ? d[1] : 0;
        if ((cmf * 256 + flg) % 31 != 0)
        {
            return Fail("Corrupt PNG");
        }
        if ((flg & 32) != 0)
        {
            return Fail("Corrupt PNG");
        }
        if (cm != 8)
        {
            return Fail("Corrupt PNG");
        }
        return true;
    }

    // stbi_zlib_decode_malloc_guesssize_headerflag: inflates data[0..len) into expanded and leaves
    // the inflated length in zlibLength
    bool ZlibDecode(byte[] data, int len, int initial_size)
    {
        if (!ParseZlibHeader(data, len))
        {
            return false;
        }
        int size = initial_size;
        if (size < 1)
        {
            size = 1;
        }
        Inflate z = new Inflate(new byte[size]);
        z.Expandable = true;
        if (!z.Run(data, 2, len))
        {
            return Fail(z.Error);
        }
        expanded = z.Output;
        zlibLength = z.OutputLength;
        return true;
    }

    // stbi__parse_png_file with scan STBI__SCAN_load and req_comp 4, l.4798-4968
    bool ParsePngFile()
    {
        byte[] palette = new byte[1024];
        int pal_img_n = 0;
        bool has_trans = false;
        int[] tc = new int[3];
        int[] tc16 = new int[3];
        int ioff = 0, idata_limit = 0, i, pal_len = 0;
        bool first = true;
        int k, interlace = 0, color = 0;
        long clength;

        idata = null;
        expanded = null;
        pngOut = null;

        if (!CheckPngHeader())
        {
            return false;
        }

        while (true)
        {
            clength = GetChunkHeader();
            uint ctype = chunkType;
            if (ctype == PngType('C', 'g', 'B', 'I'))
            {
                return Fail("CgBI PNG not supported");
            }
            else if (ctype == PngType('I', 'H', 'D', 'R'))
            {
                int comp, filter;
                if (!first)
                {
                    return Fail("Corrupt PNG");
                }
                first = false;
                if (clength != 13)
                {
                    return Fail("Corrupt PNG");
                }
                uint w = Get32be();
                if (w > (1 << 24))
                {
                    return Fail("Very large image (corrupt?)");
                }
                img_x = (int) w;
                uint h = Get32be();
                if (h > (1 << 24))
                {
                    return Fail("Very large image (corrupt?)");
                }
                img_y = (int) h;
                depth = Get8();
                if (depth != 1 && depth != 2 && depth != 4 && depth != 8 && depth != 16)
                {
                    return Fail("PNG not supported: 1/2/4/8/16-bit only");
                }
                color = Get8();
                if (color > 6)
                {
                    return Fail("Corrupt PNG");
                }
                if (color == 3 && depth == 16)
                {
                    return Fail("Corrupt PNG");
                }
                if (color == 3)
                {
                    pal_img_n = 3;
                }
                else if ((color & 1) != 0)
                {
                    return Fail("Corrupt PNG");
                }
                comp = Get8();
                if (comp != 0)
                {
                    return Fail("Corrupt PNG");
                }
                filter = Get8();
                if (filter != 0)
                {
                    return Fail("Corrupt PNG");
                }
                interlace = Get8();
                if (interlace > 1)
                {
                    return Fail("Corrupt PNG");
                }
                if (img_x == 0 || img_y == 0)
                {
                    return Fail("Corrupt PNG");
                }
                if (pal_img_n == 0)
                {
                    img_n = ((color & 2) != 0 ? 3 : 1) + ((color & 4) != 0 ? 1 : 0);
                    if ((1 << 30) / img_x / img_n < img_y)
                    {
                        return Fail("Image too large to decode");
                    }
                }
                else
                {
                    img_n = 1;
                    if ((1 << 30) / img_x / 4 < img_y)
                    {
                        return Fail("Corrupt PNG");
                    }
                }
            }
            else if (ctype == PngType('P', 'L', 'T', 'E'))
            {
                if (first)
                {
                    return Fail("Corrupt PNG");
                }
                if (clength > 256 * 3)
                {
                    return Fail("Corrupt PNG");
                }
                pal_len = (int) (clength / 3);
                if (pal_len * 3 != clength)
                {
                    return Fail("Corrupt PNG");
                }
                for (i = 0; i < pal_len; ++i)
                {
                    palette[i * 4 + 0] = (byte) Get8();
                    palette[i * 4 + 1] = (byte) Get8();
                    palette[i * 4 + 2] = (byte) Get8();
                    palette[i * 4 + 3] = 255;
                }
            }
            else if (ctype == PngType('t', 'R', 'N', 'S'))
            {
                if (first)
                {
                    return Fail("Corrupt PNG");
                }
                if (idata != null)
                {
                    return Fail("Corrupt PNG");
                }
                if (pal_img_n != 0)
                {
                    if (pal_len == 0)
                    {
                        return Fail("Corrupt PNG");
                    }
                    if (clength > pal_len)
                    {
                        return Fail("Corrupt PNG");
                    }
                    pal_img_n = 4;
                    for (i = 0; i < clength; ++i)
                    {
                        palette[i * 4 + 3] = (byte) Get8();
                    }
                }
                else
                {
                    if ((img_n & 1) == 0)
                    {
                        return Fail("Corrupt PNG");
                    }
                    if (clength != img_n * 2)
                    {
                        return Fail("Corrupt PNG");
                    }
                    has_trans = true;
                    if (depth == 16)
                    {
                        for (k = 0; k < img_n; ++k)
                        {
                            tc16[k] = Get16be();
                        }
                    }
                    else
                    {
                        for (k = 0; k < img_n; ++k)
                        {
                            tc[k] = ((Get16be() & 255) * depth_scale_table[depth]) & 255;
                        }
                    }
                }
            }
            else if (ctype == PngType('I', 'D', 'A', 'T'))
            {
                if (first)
                {
                    return Fail("Corrupt PNG");
                }
                if (pal_img_n != 0 && pal_len == 0)
                {
                    return Fail("Corrupt PNG");
                }
                if ((long) ioff + clength > 0x7FFFFFFF)
                {
                    return Fail("Corrupt PNG");
                }
                int length = (int) clength;
                if (ioff + length > idata_limit)
                {
                    if (idata_limit == 0)
                    {
                        idata_limit = length > 4096 ? length : 4096;
                    }
                    while (ioff + length > idata_limit)
                    {
                        idata_limit *= 2;
                    }
                    byte[] p = new byte[idata_limit];
                    if (idata != null)
                    {
                        Array.Copy(idata, 0, p, 0, ioff);
                    }
                    idata = p;
                }
                if (!Getn(idata, ioff, length))
                {
                    return Fail("Corrupt PNG");
                }
                ioff += length;
            }
            else if (ctype == PngType('I', 'E', 'N', 'D'))
            {
                int raw_len, bpl;
                if (first)
                {
                    return Fail("Corrupt PNG");
                }
                if (idata == null)
                {
                    return Fail("Corrupt PNG");
                }
                bpl = (img_x * depth + 7) / 8;
                long guess = (long) bpl * img_y * img_n + img_y;
                if (guess > 0x7FFFFFFF)
                {
                    return Fail("Out of memory");
                }
                raw_len = (int) guess;
                if (!ZlibDecode(idata, ioff, raw_len))
                {
                    return false;
                }
                raw_len = zlibLength;
                idata = null;
                if ((4 == img_n + 1 && 4 != 3 && pal_img_n == 0) || has_trans)
                {
                    img_out_n = img_n + 1;
                }
                else
                {
                    img_out_n = img_n;
                }
                if (!CreatePngImage(expanded, 0, raw_len, img_out_n, depth, color, interlace))
                {
                    return false;
                }
                if (has_trans)
                {
                    if (depth == 16)
                    {
                        if (!ComputeTransparency16(tc16, img_out_n))
                        {
                            return false;
                        }
                    }
                    else
                    {
                        if (!ComputeTransparency(tc, img_out_n))
                        {
                            return false;
                        }
                    }
                }
                if (pal_img_n != 0)
                {
                    img_n = pal_img_n;
                    img_out_n = pal_img_n;
                    if (4 >= 3)
                    {
                        img_out_n = 4;
                    }
                    if (!ExpandPngPalette(palette, pal_len, img_out_n))
                    {
                        return false;
                    }
                }
                else if (has_trans)
                {
                    ++img_n;
                }
                expanded = null;
                return true;
            }
            else
            {
                if (first)
                {
                    return Fail("Corrupt PNG");
                }
                if ((ctype & (1 << 29)) == 0)
                {
                    string name = "";
                    name += (char) ((ctype >> 24) & 255);
                    name += (char) ((ctype >> 16) & 255);
                    name += (char) ((ctype >> 8) & 255);
                    name += (char) (ctype & 255);
                    return Fail(name + " PNG chunk not known");
                }
                Skip(clength);
            }
            Get32be();
        }
    }

    // stbi__convert_format, l.1582-1624, for req_comp 4 (the only target of this reader)
    byte[] ConvertFormat(byte[] data, int img_n, int req_comp, int x, int y)
    {
        int i, j;
        byte[] good;

        if (req_comp == img_n)
        {
            return data;
        }

        good = new byte[req_comp * x * y];

        for (j = 0; j < y; ++j)
        {
            int src = j * x * img_n;
            int dest = j * x * req_comp;

            if (img_n == 1)
            {
                for (i = x - 1; i >= 0; --i, src += 1, dest += 4)
                {
                    good[dest] = good[dest + 1] = good[dest + 2] = data[src];
                    good[dest + 3] = 255;
                }
            }
            else if (img_n == 2)
            {
                for (i = x - 1; i >= 0; --i, src += 2, dest += 4)
                {
                    good[dest] = good[dest + 1] = good[dest + 2] = data[src];
                    good[dest + 3] = data[src + 1];
                }
            }
            else
            {
                for (i = x - 1; i >= 0; --i, src += 3, dest += 4)
                {
                    good[dest] = data[src];
                    good[dest + 1] = data[src + 1];
                    good[dest + 2] = data[src + 2];
                    good[dest + 3] = 255;
                }
            }
        }

        return good;
    }

    // stbi__convert_format16, l.1631-1673, for req_comp 4 (the 16-bit values are little-endian byte
    // pairs)
    byte[] ConvertFormat16(byte[] data, int img_n, int req_comp, int x, int y)
    {
        int i, j;
        byte[] good;

        if (req_comp == img_n)
        {
            return data;
        }

        good = new byte[req_comp * x * y * 2];

        for (j = 0; j < y; ++j)
        {
            int src = (j * x * img_n) * 2;
            int dest = (j * x * req_comp) * 2;

            if (img_n == 1)
            {
                for (i = x - 1; i >= 0; --i, src += 2, dest += 8)
                {
                    good[dest] = good[dest + 2] = good[dest + 4] = data[src];
                    good[dest + 1] = good[dest + 3] = good[dest + 5] = data[src + 1];
                    good[dest + 6] = 0xff;
                    good[dest + 7] = 0xff;
                }
            }
            else if (img_n == 2)
            {
                for (i = x - 1; i >= 0; --i, src += 4, dest += 8)
                {
                    good[dest] = good[dest + 2] = good[dest + 4] = data[src];
                    good[dest + 1] = good[dest + 3] = good[dest + 5] = data[src + 1];
                    good[dest + 6] = data[src + 2];
                    good[dest + 7] = data[src + 3];
                }
            }
            else
            {
                for (i = x - 1; i >= 0; --i, src += 6, dest += 8)
                {
                    good[dest] = data[src];
                    good[dest + 1] = data[src + 1];
                    good[dest + 2] = data[src + 2];
                    good[dest + 3] = data[src + 3];
                    good[dest + 4] = data[src + 4];
                    good[dest + 5] = data[src + 5];
                    good[dest + 6] = 0xff;
                    good[dest + 7] = 0xff;
                }
            }
        }

        return good;
    }

    // stbi__convert_16_to_8, l.1050-1063 (orig holds little-endian 16-bit values)
    byte[] Convert16To8(byte[] orig, int w, int h, int channels)
    {
        int img_len = w * h * channels;
        byte[] reduced = new byte[img_len];

        for (int i = 0; i < img_len; ++i)
        {
            reduced[i] = (byte) (((orig[i * 2] | (orig[i * 2 + 1] << 8)) >> 8) & 0xFF);
        }

        return reduced;
    }

    // stbi__do_png, l.4970-4998, followed by the 16-to-8 reduction of
    // stbi__load_and_postprocess_8bit
    public RgbaImage Decode(byte[] data)
    {
        file = data;
        fileAt = 0;
        if (!ParsePngFile())
        {
            return null;
        }
        int bits_per_channel = depth < 8 ? 8 : depth;
        byte[] result = pngOut;
        pngOut = null;
        if (4 != img_out_n)
        {
            if (bits_per_channel == 8)
            {
                result = ConvertFormat(result, img_out_n, 4, img_x, img_y);
            }
            else
            {
                result = ConvertFormat16(result, img_out_n, 4, img_x, img_y);
            }
            img_out_n = 4;
        }
        if (bits_per_channel != 8)
        {
            result = Convert16To8(result, img_x, img_y, 4);
        }
        RgbaImage image = new RgbaImage();
        image.Width = img_x;
        image.Height = img_y;
        image.Rgba = result;
        return image;
    }
}

static class Png
{
    public static RgbaImage Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data == null || data.Length < 8)
        {
            Console.WriteLine("Png: cannot read " + path);
            return null;
        }
        PngDecoder decoder = new PngDecoder();
        RgbaImage image = decoder.Decode(data);
        if (image == null)
        {
            Console.WriteLine("Png: " + path + ": " + decoder.Error);
        }
        return image;
    }

    public static int LoadTexture(string path, bool forceSrgb)
    {
        return RgbaTexture.Create(Load(path), forceSrgb);
    }
}
