// Ported from stb_image.h v2.23 (public domain, Sean Barrett): the DEFLATE decoder of the PNG reader (stbi__zbuild_huffman, stbi__zreceive, stbi__zhuffman_decode,
// stbi__parse_huffman_block, stbi__compute_huffman_codes, stbi__parse_uncompressed_block, stbi__parse_zlib), without the fast lookup table (the slow path of
// stbi__zhuffman_decode_slowpath decodes every code). The output buffer is one array that every call appends to, so a block can point back into the blocks
// before it: that is what the MSZIP blocks of a compressed DirectX .x file (the "bzip" format, a 32 KB window shared between blocks) need.

class InflateHuffman
{
    public int[] firstcode = new int[16];
    public int[] maxcode = new int[17];
    public int[] firstsymbol = new int[16];
    public int[] size = new int[288];
    public int[] value = new int[288];
}

class Inflate
{
    static int[] lengthBase = new int[] { 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258, 0, 0 };
    static int[] lengthExtra = new int[] { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0, 0, 0 };
    static int[] distBase = new int[] { 1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577, 0, 0 };
    static int[] distExtra = new int[] { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13, 0, 0 };
    static int[] lengthDezigzag = new int[] { 16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15 };

    byte[] src;
    int srcAt;
    int srcEnd;
    int numBits;
    uint codeBuffer;

    byte[] dst;
    int dstAt;

    InflateHuffman zLength = new InflateHuffman();
    InflateHuffman zDistance = new InflateHuffman();
    public string Error = "";

    // z_expandable of stbi__zbuf: when true the output array grows as stbi__zexpand does (l.4012-4030
    // of stb_image.h v2.23); when false a stream that does not fit is an error
    public bool Expandable = false;

    public Inflate(byte[] output)
    {
        dst = output;
        dstAt = 0;
    }

    // The inflated bytes; with Expandable the array may be longer than OutputLength
    public byte[] Output
    {
        get { return dst; }
    }

    // stbi__zexpand: makes room for n more bytes after dstAt, doubling the array
    bool Expand(int n)
    {
        if (!Expandable)
        {
            Error = "output buffer limit";
            return false;
        }
        long limit = dst.Length > 0 ? dst.Length : 1;
        while (dstAt + (long) n > limit)
        {
            limit *= 2;
        }
        if (limit > 0x7FFFFFFF)
        {
            Error = "outofmem";
            return false;
        }
        byte[] grown = new byte[(int) limit];
        for (int i = 0; i < dstAt; i++)
        {
            grown[i] = dst[i];
        }
        dst = grown;
        return true;
    }

    public int OutputLength
    {
        get { return dstAt; }
    }

    int BitReverse16(int n)
    {
        n = ((n & 0xAAAA) >> 1) | ((n & 0x5555) << 1);
        n = ((n & 0xCCCC) >> 2) | ((n & 0x3333) << 2);
        n = ((n & 0xF0F0) >> 4) | ((n & 0x0F0F) << 4);
        n = ((n & 0xFF00) >> 8) | ((n & 0x00FF) << 8);
        return n;
    }

    int Get8()
    {
        if (srcAt >= srcEnd)
        {
            return 0;
        }
        return src[srcAt++];
    }

    void FillBits()
    {
        do
        {
            codeBuffer |= (uint)Get8() << numBits;
            numBits += 8;
        }
        while (numBits <= 24);
    }

    int Receive(int n)
    {
        if (numBits < n)
        {
            FillBits();
        }
        int k = (int)(codeBuffer & (uint)((1 << n) - 1));
        codeBuffer >>= n;
        numBits -= n;
        return k;
    }

    bool BuildHuffman(InflateHuffman z, int[] sizelist, int at, int num)
    {
        int[] nextCode = new int[16];
        int[] sizes = new int[17];
        int k = 0;
        for (int i = 0; i < num; i++)
        {
            sizes[sizelist[at + i]]++;
        }
        sizes[0] = 0;
        for (int i = 1; i < 16; i++)
        {
            if (sizes[i] > (1 << i))
            {
                Error = "bad sizes";
                return false;
            }
        }
        int code = 0;
        for (int i = 1; i < 16; i++)
        {
            nextCode[i] = code;
            z.firstcode[i] = code;
            z.firstsymbol[i] = k;
            code = code + sizes[i];
            if (sizes[i] != 0 && code - 1 >= (1 << i))
            {
                Error = "bad codelengths";
                return false;
            }
            z.maxcode[i] = code << (16 - i);
            code <<= 1;
            k += sizes[i];
        }
        z.maxcode[16] = 0x10000;
        for (int i = 0; i < num; i++)
        {
            int s = sizelist[at + i];
            if (s != 0)
            {
                int c = nextCode[s] - z.firstcode[s] + z.firstsymbol[s];
                z.size[c] = s;
                z.value[c] = i;
                nextCode[s]++;
            }
        }
        return true;
    }

    int HuffmanDecode(InflateHuffman z)
    {
        if (numBits < 16)
        {
            FillBits();
        }
        int k = BitReverse16((int)(codeBuffer & 0xFFFF));
        int s = 1;
        while (k >= z.maxcode[s])
        {
            s++;
        }
        if (s == 16)
        {
            return -1;
        }
        int b = (k >> (16 - s)) - z.firstcode[s] + z.firstsymbol[s];
        codeBuffer >>= s;
        numBits -= s;
        return z.value[b];
    }

    bool ParseHuffmanBlock()
    {
        while (true)
        {
            int z = HuffmanDecode(zLength);
            if (z < 256)
            {
                if (z < 0)
                {
                    Error = "bad huffman code";
                    return false;
                }
                if (dstAt >= dst.Length && !Expand(1))
                {
                    return false;
                }
                dst[dstAt++] = (byte)z;
            }
            else
            {
                if (z == 256)
                {
                    return true;
                }
                z -= 257;
                if (z >= 29)
                {
                    // Length symbols 286 and 287 are reserved (RFC 1951 3.2.5).
                    Error = "bad huffman code";
                    return false;
                }
                int len = lengthBase[z];
                if (lengthExtra[z] != 0)
                {
                    len += Receive(lengthExtra[z]);
                }
                z = HuffmanDecode(zDistance);
                if (z < 0)
                {
                    Error = "bad huffman code";
                    return false;
                }
                if (z >= 30)
                {
                    // Distance symbols 30 and 31 are reserved (RFC 1951 3.2.5).
                    Error = "bad huffman code";
                    return false;
                }
                int dist = distBase[z];
                if (distExtra[z] != 0)
                {
                    dist += Receive(distExtra[z]);
                }
                if (dstAt < dist)
                {
                    Error = "bad dist";
                    return false;
                }
                if (dstAt + len > dst.Length && !Expand(len))
                {
                    return false;
                }
                int p = dstAt - dist;
                for (int i = 0; i < len; i++)
                {
                    dst[dstAt++] = dst[p++];
                }
            }
        }
    }

    bool ComputeHuffmanCodes()
    {
        InflateHuffman zCodelength = new InflateHuffman();
        int[] lencodes = new int[286 + 32 + 137];
        int[] codelengthSizes = new int[19];

        int hlit = Receive(5) + 257;
        int hdist = Receive(5) + 1;
        int hclen = Receive(4) + 4;
        int ntot = hlit + hdist;

        for (int i = 0; i < hclen; i++)
        {
            int s = Receive(3);
            codelengthSizes[lengthDezigzag[i]] = s;
        }
        if (!BuildHuffman(zCodelength, codelengthSizes, 0, 19))
        {
            return false;
        }

        int n = 0;
        while (n < ntot)
        {
            int c = HuffmanDecode(zCodelength);
            if (c < 0 || c >= 19)
            {
                Error = "bad codelengths";
                return false;
            }
            if (c < 16)
            {
                lencodes[n++] = c;
            }
            else
            {
                int fill = 0;
                if (c == 16)
                {
                    c = Receive(2) + 3;
                    if (n == 0)
                    {
                        Error = "bad codelengths";
                        return false;
                    }
                    fill = lencodes[n - 1];
                }
                else if (c == 17)
                {
                    c = Receive(3) + 3;
                }
                else
                {
                    c = Receive(7) + 11;
                }
                if (ntot - n < c)
                {
                    Error = "bad codelengths";
                    return false;
                }
                for (int i = 0; i < c; i++)
                {
                    lencodes[n++] = fill;
                }
            }
        }
        if (n != ntot)
        {
            Error = "bad codelengths";
            return false;
        }
        if (!BuildHuffman(zLength, lencodes, 0, hlit))
        {
            return false;
        }
        if (!BuildHuffman(zDistance, lencodes, hlit, hdist))
        {
            return false;
        }
        return true;
    }

    bool ParseUncompressedBlock()
    {
        int[] header = new int[4];
        if ((numBits & 7) != 0)
        {
            Receive(numBits & 7);
        }
        int k = 0;
        while (numBits > 0)
        {
            header[k++] = (int)(codeBuffer & 255);
            codeBuffer >>= 8;
            numBits -= 8;
        }
        while (k < 4)
        {
            header[k++] = Get8();
        }
        int len = header[1] * 256 + header[0];
        int nlen = header[3] * 256 + header[2];
        if (nlen != (len ^ 0xffff))
        {
            Error = "zlib corrupt";
            return false;
        }
        if (srcAt + len > srcEnd)
        {
            Error = "read past buffer";
            return false;
        }
        if (dstAt + len > dst.Length && !Expand(len))
        {
            return false;
        }
        for (int i = 0; i < len; i++)
        {
            dst[dstAt++] = src[srcAt++];
        }
        return true;
    }

    // Decodes one raw DEFLATE stream (no zlib header) that starts at offset at of data and ends before offset end; the output is appended
    public bool Run(byte[] data, int at, int end)
    {
        src = data;
        srcAt = at;
        srcEnd = end;
        numBits = 0;
        codeBuffer = 0;
        int final;
        do
        {
            final = Receive(1);
            int type = Receive(2);
            if (type == 0)
            {
                if (!ParseUncompressedBlock())
                {
                    return false;
                }
            }
            else if (type == 3)
            {
                Error = "bad block type";
                return false;
            }
            else
            {
                if (type == 1)
                {
                    int[] defaultLength = new int[288];
                    for (int i = 0; i <= 143; i++) defaultLength[i] = 8;
                    for (int i = 144; i <= 255; i++) defaultLength[i] = 9;
                    for (int i = 256; i <= 279; i++) defaultLength[i] = 7;
                    for (int i = 280; i <= 287; i++) defaultLength[i] = 8;
                    int[] defaultDistance = new int[32];
                    for (int i = 0; i < 32; i++) defaultDistance[i] = 5;
                    if (!BuildHuffman(zLength, defaultLength, 0, 288) || !BuildHuffman(zDistance, defaultDistance, 0, 32))
                    {
                        return false;
                    }
                }
                else
                {
                    if (!ComputeHuffmanCodes())
                    {
                        return false;
                    }
                }
                if (!ParseHuffmanBlock())
                {
                    return false;
                }
            }
        }
        while (final == 0);
        return true;
    }
}
