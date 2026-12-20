// Loader of DirectX .x mesh files, the stand-in for D3DXLoadMeshFromX of the DirectX SDK samples (D3DX9 is not in the repository). Source of the format: the
// DirectX 9 SDK documentation "Xfile Format Reference" (text format: "xof 0303txt 0032"; binary format: token codes TOKEN_NAME 1 to TOKEN_ARRAY 52; compressed
// binary format "xof 0303bzip0032": a DWORD with the uncompressed size and blocks of WORD uncompressed size, WORD compressed size, "CK" and a DEFLATE stream that
// uses the previous 32 KB as its dictionary, the MSZIP of the cabinet format). The templates read are Frame, FrameTransformMatrix, Mesh, MeshNormals,
// MeshTextureCoords, MeshMaterialList, Material, TextureFilename and FVFData (one 1D, 2D, 3D or 4D texture coordinate set); the rest (VertexDuplicationIndices, animation, skin weights, templates) is skipped.
// Like D3DXLoadMeshFromX, all the meshes of the file become one mesh with the frame matrices applied (row vectors: vertex * local * parent), polygons are
// split into triangle fans, and the material index of a face is its attribute (subset).

class XNode
{
    public string Type = "";
    public string Name = "";
    public string Reference = "";
    public List<double> Numbers = new List<double>();
    public string Text = "";
    public List<XNode> Children = new List<XNode>();
}

class XMaterial
{
    public float[] Diffuse = new float[] { 1.0f, 1.0f, 1.0f, 1.0f };
    public float Power = 0.0f;
    public float[] Specular = new float[] { 0.0f, 0.0f, 0.0f };
    public float[] Emissive = new float[] { 0.0f, 0.0f, 0.0f };
    public string Texture = null;
}

class XMeshData
{
    public int VertexCount = 0;
    public int FaceCount = 0;
    public float[] Positions;
    public float[] Normals;
    public float[] TexCoords;
    // components per vertex in TexCoords: 2 for a MeshTextureCoords set and for 2D FVFData, 3 or 4 for the wider sets of FVFData, 1 is stored as 2 with y = 0
    public int TexCoordSize = 2;
    public int[] Indices;
    public int[] FaceMaterial;
    public XMaterial[] Materials;
}

class XFileParser
{
    byte[] data;
    int at;
    bool binary;
    int floatSize;
    public string Error = "";

    public XFileParser(byte[] bytes, int start, bool isBinary, int floatBytes)
    {
        data = bytes;
        at = start;
        binary = isBinary;
        floatSize = floatBytes;
    }

    // ---- binary
    int U16()
    {
        int v = data[at] | (data[at + 1] << 8);
        at += 2;
        return v;
    }

    uint U32()
    {
        uint v = (uint)data[at] | ((uint)data[at + 1] << 8) | ((uint)data[at + 2] << 16) | ((uint)data[at + 3] << 24);
        at += 4;
        return v;
    }

    string BinaryName()
    {
        int length = (int)U32();
        string s = "";
        for (int i = 0; i < length; i++)
        {
            s += (char)data[at + i];
        }
        at += length;
        return s;
    }

    int PeekToken()
    {
        if (at + 2 > data.Length)
        {
            return -1;
        }
        return data[at] | (data[at + 1] << 8);
    }

    bool SkipBinaryTemplate()
    {
        // TOKEN_TEMPLATE (31) name { guid members }
        U16();
        while (at < data.Length && PeekToken() != 11)
        {
            if (!SkipBinaryToken())
            {
                return false;
            }
        }
        U16();
        return true;
    }

    bool SkipBinaryToken()
    {
        int t = U16();
        if (t == 1)
        {
            BinaryName();
        }
        else if (t == 2)
        {
            BinaryName();
            U16();
        }
        else if (t == 3)
        {
            at += 4;
        }
        else if (t == 5)
        {
            at += 16;
        }
        else if (t == 6)
        {
            int n = (int)U32();
            at += 4 * n;
        }
        else if (t == 7)
        {
            int n = (int)U32();
            at += floatSize * n;
        }
        else if (t >= 10 && t <= 20)
        {
        }
        else if (t >= 40 && t <= 52)
        {
        }
        else
        {
            Error = "bad token " + t;
            return false;
        }
        return true;
    }

    XNode ParseBinaryObject()
    {
        XNode node = new XNode();
        U16();
        node.Type = BinaryName();
        if (PeekToken() == 1)
        {
            U16();
            node.Name = BinaryName();
        }
        if (PeekToken() != 10)
        {
            Error = "expected { after " + node.Type;
            return null;
        }
        U16();
        while (true)
        {
            int t = PeekToken();
            if (t < 0)
            {
                Error = "unexpected end of file in " + node.Type;
                return null;
            }
            if (t == 11)
            {
                U16();
                return node;
            }
            if (t == 1)
            {
                XNode child = ParseBinaryObject();
                if (child == null)
                {
                    return null;
                }
                node.Children.Add(child);
            }
            else if (t == 10)
            {
                U16();
                XNode reference = new XNode();
                while (PeekToken() != 11)
                {
                    int k = U16();
                    if (k == 1)
                    {
                        reference.Reference = BinaryName();
                    }
                    else if (k == 5)
                    {
                        at += 16;
                    }
                    else
                    {
                        Error = "bad reference";
                        return null;
                    }
                }
                U16();
                node.Children.Add(reference);
            }
            else if (t == 3)
            {
                U16();
                node.Numbers.Add((double)U32());
            }
            else if (t == 6)
            {
                U16();
                int n = (int)U32();
                for (int i = 0; i < n; i++)
                {
                    node.Numbers.Add((double)U32());
                }
            }
            else if (t == 7)
            {
                U16();
                int n = (int)U32();
                for (int i = 0; i < n; i++)
                {
                    if (floatSize == 4)
                    {
                        node.Numbers.Add((double)BitConverter.Int32BitsToSingle((int)U32()));
                    }
                    else
                    {
                        U32();
                        U32();
                        node.Numbers.Add(0.0);
                    }
                }
            }
            else if (t == 2)
            {
                U16();
                node.Text = BinaryName();
                U16();
            }
            else if (t == 5)
            {
                U16();
                at += 16;
            }
            else
            {
                U16();
            }
        }
    }

    // ---- text
    void SkipSpace()
    {
        while (at < data.Length)
        {
            int c = data[at];
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == ',' || c == ';')
            {
                at++;
            }
            else if (c == '#' || (c == '/' && at + 1 < data.Length && data[at + 1] == '/'))
            {
                while (at < data.Length && data[at] != '\n')
                {
                    at++;
                }
            }
            else
            {
                break;
            }
        }
    }

    bool IsNameChar(int c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
    }

    string TextName()
    {
        string s = "";
        while (at < data.Length && IsNameChar(data[at]))
        {
            s += (char)data[at];
            at++;
        }
        return s;
    }

    double TextNumber()
    {
        bool negative = false;
        if (data[at] == '-')
        {
            negative = true;
            at++;
        }
        else if (data[at] == '+')
        {
            at++;
        }
        double value = 0.0;
        while (at < data.Length && data[at] >= '0' && data[at] <= '9')
        {
            value = value * 10.0 + (data[at] - '0');
            at++;
        }
        if (at < data.Length && data[at] == '.')
        {
            at++;
            double scale = 0.1;
            while (at < data.Length && data[at] >= '0' && data[at] <= '9')
            {
                value += (data[at] - '0') * scale;
                scale *= 0.1;
                at++;
            }
        }
        if (at < data.Length && (data[at] == 'e' || data[at] == 'E'))
        {
            at++;
            bool expNegative = false;
            if (data[at] == '-')
            {
                expNegative = true;
                at++;
            }
            else if (data[at] == '+')
            {
                at++;
            }
            int exponent = 0;
            while (at < data.Length && data[at] >= '0' && data[at] <= '9')
            {
                exponent = exponent * 10 + (data[at] - '0');
                at++;
            }
            double factor = 1.0;
            for (int i = 0; i < exponent; i++)
            {
                factor *= 10.0;
            }
            value = expNegative ? value / factor : value * factor;
        }
        return negative ? -value : value;
    }

    bool SkipTextBraces()
    {
        // at is on the opening brace
        int depth = 0;
        while (at < data.Length)
        {
            int c = data[at++];
            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return true;
                }
            }
        }
        Error = "unbalanced braces";
        return false;
    }

    XNode ParseTextObject(string type)
    {
        XNode node = new XNode();
        node.Type = type;
        SkipSpace();
        if (at < data.Length && data[at] != '{')
        {
            node.Name = TextName();
            SkipSpace();
        }
        if (at >= data.Length || data[at] != '{')
        {
            Error = "expected { after " + type;
            return null;
        }
        at++;
        while (true)
        {
            SkipSpace();
            if (at >= data.Length)
            {
                Error = "unexpected end of file in " + type;
                return null;
            }
            int c = data[at];
            if (c == '}')
            {
                at++;
                return node;
            }
            if (c == '{')
            {
                at++;
                XNode reference = new XNode();
                SkipSpace();
                if (data[at] == '<')
                {
                    while (data[at] != '>')
                    {
                        at++;
                    }
                    at++;
                }
                else
                {
                    reference.Reference = TextName();
                }
                SkipSpace();
                if (data[at] == '<')
                {
                    while (data[at] != '>')
                    {
                        at++;
                    }
                    at++;
                    SkipSpace();
                }
                if (data[at] != '}')
                {
                    Error = "bad reference";
                    return null;
                }
                at++;
                node.Children.Add(reference);
            }
            else if (c == '"')
            {
                at++;
                string s = "";
                while (at < data.Length && data[at] != '"')
                {
                    if (data[at] == '\\' && at + 1 < data.Length && data[at + 1] == '\\')
                    {
                        at++;
                    }
                    s += (char)data[at];
                    at++;
                }
                at++;
                node.Text = s;
            }
            else if (c == '-' || c == '+' || c == '.' || (c >= '0' && c <= '9'))
            {
                node.Numbers.Add(TextNumber());
            }
            else if (IsNameChar(c))
            {
                string childType = TextName();
                XNode child = ParseTextObject(childType);
                if (child == null)
                {
                    return null;
                }
                node.Children.Add(child);
            }
            else
            {
                Error = "unexpected character " + (char)c + " in " + type;
                return null;
            }
        }
    }

    // Parses every top level object of the file, skipping the templates
    public List<XNode> ParseAll()
    {
        List<XNode> roots = new List<XNode>();
        if (binary)
        {
            while (at < data.Length)
            {
                int t = PeekToken();
                if (t == 31)
                {
                    if (!SkipBinaryTemplate())
                    {
                        return null;
                    }
                }
                else if (t == 1)
                {
                    XNode node = ParseBinaryObject();
                    if (node == null)
                    {
                        return null;
                    }
                    roots.Add(node);
                }
                else
                {
                    Error = "bad top level token " + t;
                    return null;
                }
            }
            return roots;
        }
        while (true)
        {
            SkipSpace();
            if (at >= data.Length)
            {
                break;
            }
            string type = TextName();
            if (type.Length == 0)
            {
                Error = "unexpected character " + (char)data[at];
                return null;
            }
            if (type == "template")
            {
                SkipSpace();
                TextName();
                SkipSpace();
                if (!SkipTextBraces())
                {
                    return null;
                }
                continue;
            }
            XNode node = ParseTextObject(type);
            if (node == null)
            {
                return null;
            }
            roots.Add(node);
        }
        return roots;
    }
}

static class XFile
{
    static string error = "";

    public static string Error
    {
        get { return error; }
    }

    static float[] Identity()
    {
        return new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
    }

    // row vector times matrix, a * b
    static float[] Multiply(float[] a, float[] b)
    {
        float[] r = new float[16];
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                r[i * 4 + j] = a[i * 4] * b[j] + a[i * 4 + 1] * b[4 + j] + a[i * 4 + 2] * b[8 + j] + a[i * 4 + 3] * b[12 + j];
            }
        }
        return r;
    }

    public static XMeshData Load(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        if (file == null || file.Length < 16)
        {
            error = "cannot read " + path;
            return null;
        }
        return LoadBytes(file, path);
    }

    public static XMeshData LoadBytes(byte[] file, string what)
    {
        string magic = "";
        for (int i = 0; i < 16; i++)
        {
            magic += (char)file[i];
        }
        if (magic.Substring(0, 4) != "xof ")
        {
            error = what + ": not a DirectX file";
            return null;
        }
        string format = magic.Substring(8, 4);
        int floatSize = magic.Substring(12, 4) == "0064" ? 8 : 4;
        byte[] body = file;
        int start = 16;
        bool binary = false;
        if (format == "bin ")
        {
            binary = true;
        }
        else if (format == "bzip")
        {
            binary = true;
            if (file.Length < 20)
            {
                error = what + ": truncated MSZIP header";
                return null;
            }
            int total = (int)((uint)file[16] | ((uint)file[17] << 8) | ((uint)file[18] << 16) | ((uint)file[19] << 24));
            if (total < 16 || total > 0x10000000)
            {
                error = what + ": bad MSZIP size";
                return null;
            }
            body = new byte[total - 16];
            Inflate inflate = new Inflate(body);
            int pos = 20;
            while (pos < file.Length)
            {
                // block header: uint16 uncompressed size, uint16 compressed size, then 'CK' and the deflate data
                if (pos + 6 > file.Length)
                {
                    error = what + ": truncated MSZIP block";
                    return null;
                }
                int blockCompressed = file[pos + 2] | (file[pos + 3] << 8);
                pos += 4;
                if (file[pos] != 'C' || file[pos + 1] != 'K')
                {
                    error = what + ": bad MSZIP block";
                    return null;
                }
                if (blockCompressed < 2 || pos + blockCompressed > file.Length)
                {
                    error = what + ": truncated MSZIP block";
                    return null;
                }
                if (!inflate.Run(file, pos + 2, pos + blockCompressed))
                {
                    error = what + ": " + inflate.Error;
                    return null;
                }
                pos += blockCompressed;
            }
            start = 0;
        }
        else if (format == "tzip")
        {
            error = what + ": the compressed text format is not supported";
            return null;
        }
        else if (format != "txt ")
        {
            error = what + ": unknown format " + format;
            return null;
        }

        XFileParser parser = new XFileParser(body, start, binary, floatSize);
        List<XNode> roots = parser.ParseAll();
        if (roots == null)
        {
            error = what + ": " + parser.Error;
            return null;
        }

        XMeshData result = new XMeshData();
        List<float> positions = new List<float>();
        List<float> normals = new List<float>();
        List<float> texcoords = new List<float>();
        List<int> indices = new List<int>();
        List<int> faceMaterial = new List<int>();
        List<XMaterial> materials = new List<XMaterial>();
        bool anyNormals = false;
        bool anyTexCoords = false;
        // texture coordinate width of this file's vertices: 2, or the widest 3D/4D set of any mesh in it
        int texSize = 2;
        for (int i = 0; i < roots.Count; i++)
        {
            if (!Collect(roots[i], Identity(), roots, positions, normals, texcoords, indices, faceMaterial, materials, ref anyNormals, ref anyTexCoords, ref texSize))
            {
                return null;
            }
        }
        if (positions.Count == 0)
        {
            error = what + ": no mesh in the file";
            return null;
        }
        result.VertexCount = positions.Count / 3;
        result.FaceCount = indices.Count / 3;
        result.Positions = positions.ToArray();
        result.Normals = anyNormals ? normals.ToArray() : null;
        result.TexCoords = anyTexCoords ? texcoords.ToArray() : null;
        result.TexCoordSize = texSize;
        result.Indices = indices.ToArray();
        result.FaceMaterial = faceMaterial.ToArray();
        result.Materials = materials.ToArray();
        return result;
    }

    // the inverse transpose of the upper left 3x3 of a row major 4x4, as 9 floats (row major)
    static float[] NormalMatrix(float[] m)
    {
        float a = m[0], b = m[1], c = m[2];
        float d = m[4], e = m[5], f = m[6];
        float g = m[8], h = m[9], i = m[10];
        float c00 = e * i - f * h;
        float c01 = f * g - d * i;
        float c02 = d * h - e * g;
        float det = a * c00 + b * c01 + c * c02;
        if (MathF.Abs(det) < 1.0e-12f)
        {
            return new float[] { a, b, c, d, e, f, g, h, i };
        }
        float r = 1.0f / det;
        // inverse(A) = adjugate / det; the transpose of the inverse is the cofactor matrix / det
        return new float[]
        {
            c00 * r, c01 * r, c02 * r,
            (c * h - b * i) * r, (a * i - c * g) * r, (b * g - a * h) * r,
            (b * f - c * e) * r, (c * d - a * f) * r, (a * e - b * d) * r
        };
    }

    static XNode FindMaterial(List<XNode> roots, string name)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            XNode found = FindMaterialIn(roots[i], name);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    static XNode FindMaterialIn(XNode node, string name)
    {
        if (node.Type == "Material" && node.Name == name)
        {
            return node;
        }
        for (int i = 0; i < node.Children.Count; i++)
        {
            XNode found = FindMaterialIn(node.Children[i], name);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    static XMaterial ReadMaterial(XNode node)
    {
        XMaterial m = new XMaterial();
        if (node.Numbers.Count >= 11)
        {
            for (int i = 0; i < 4; i++) m.Diffuse[i] = (float)node.Numbers[i];
            m.Power = (float)node.Numbers[4];
            for (int i = 0; i < 3; i++) m.Specular[i] = (float)node.Numbers[5 + i];
            for (int i = 0; i < 3; i++) m.Emissive[i] = (float)node.Numbers[8 + i];
        }
        for (int i = 0; i < node.Children.Count; i++)
        {
            if (node.Children[i].Type == "TextureFilename")
            {
                m.Texture = node.Children[i].Text;
            }
        }
        return m;
    }

    static bool Collect(XNode node, float[] parent, List<XNode> roots, List<float> positions, List<float> normals, List<float> texcoords, List<int> indices,
        List<int> faceMaterial, List<XMaterial> materials, ref bool anyNormals, ref bool anyTexCoords, ref int texSize)
    {
        if (node.Type == "Frame")
        {
            float[] local = Identity();
            for (int i = 0; i < node.Children.Count; i++)
            {
                if (node.Children[i].Type == "FrameTransformMatrix" && node.Children[i].Numbers.Count >= 16)
                {
                    for (int k = 0; k < 16; k++)
                    {
                        local[k] = (float)node.Children[i].Numbers[k];
                    }
                }
            }
            float[] combined = Multiply(local, parent);
            for (int i = 0; i < node.Children.Count; i++)
            {
                if (!Collect(node.Children[i], combined, roots, positions, normals, texcoords, indices, faceMaterial, materials, ref anyNormals, ref anyTexCoords, ref texSize))
                {
                    return false;
                }
            }
            return true;
        }
        if (node.Type == "Mesh")
        {
            return AddMesh(node, parent, roots, positions, normals, texcoords, indices, faceMaterial, materials, ref anyNormals, ref anyTexCoords, ref texSize);
        }
        return true;
    }

    static bool AddMesh(XNode mesh, float[] m, List<XNode> roots, List<float> positions, List<float> normals, List<float> texcoords, List<int> indices,
        List<int> faceMaterial, List<XMaterial> materials, ref bool anyNormals, ref bool anyTexCoords, ref int texSize)
    {
        List<double> n = mesh.Numbers;
        if (n.Count < 1)
        {
            error = "empty Mesh";
            return false;
        }
        int nVertices = (int)n[0];
        int at = 1 + nVertices * 3;
        if (n.Count < at + 1)
        {
            error = "Mesh: truncated vertices";
            return false;
        }
        int nFaces = (int)n[at];
        at++;
        // faces: nFaceVertexIndices, indices
        int[] faceStart = new int[nFaces];
        for (int f = 0; f < nFaces; f++)
        {
            faceStart[f] = at;
            at += 1 + (int)n[at];
        }

        XNode normalsNode = null;
        XNode texNode = null;
        XNode materialList = null;
        XNode fvfNode = null;
        for (int i = 0; i < mesh.Children.Count; i++)
        {
            XNode c = mesh.Children[i];
            if (c.Type == "MeshNormals") normalsNode = c;
            else if (c.Type == "MeshTextureCoords") texNode = c;
            else if (c.Type == "MeshMaterialList") materialList = c;
            else if (c.Type == "FVFData") fvfNode = c;
        }

        // normals: nNormals, normals, nFaceNormals, faces (the same polygon layout as MeshFace)
        float[] meshNormals = null;
        int[] faceNormalStart = null;
        int normalFaceCount = 0;
        if (normalsNode != null)
        {
            List<double> nn = normalsNode.Numbers;
            int count = (int)nn[0];
            meshNormals = new float[count * 3];
            for (int i = 0; i < count * 3; i++)
            {
                meshNormals[i] = (float)nn[1 + i];
            }
            int p = 1 + count * 3;
            normalFaceCount = (int)nn[p];
            p++;
            faceNormalStart = new int[normalFaceCount];
            for (int f = 0; f < normalFaceCount; f++)
            {
                faceNormalStart[f] = p;
                p += 1 + (int)nn[p];
            }
        }

        float[] meshTex = null;
        int meshTexStride = 2;
        if (texNode != null)
        {
            int count = (int)texNode.Numbers[0];
            meshTex = new float[count * 2];
            for (int i = 0; i < count * 2; i++)
            {
                meshTex[i] = (float)texNode.Numbers[1 + i];
            }
        }
        else if (fvfNode != null && fvfNode.Numbers.Count >= 2)
        {
            // FVFData: the dwFVF flags and one DWORD array of per vertex data; a 1D or 2D texture coordinate set 0 is read (XYZ and NORMAL come from the Mesh)
            int fvf = (int)(long)fvfNode.Numbers[0];
            int nDWords = (int)fvfNode.Numbers[1];
            int perVertex = nDWords / (nVertices > 0 ? nVertices : 1);
            bool hasNormal = (fvf & 0x10) != 0;
            bool hasTex1 = (fvf & 0xF00) == 0x100;
            int sizeCode = (fvf >> 16) & 3;
            int texFloats = sizeCode == 0 ? 2 : (sizeCode == 1 ? 3 : (sizeCode == 2 ? 4 : 1));
            if (hasTex1 && !hasNormal && perVertex >= texFloats)
            {
                // 1D sets are kept as two components (x, 0); 3D and 4D sets keep their width
                int stride = texFloats < 2 ? 2 : texFloats;
                if (stride > texSize)
                {
                    // a wider set than the meshes before: widen their coordinates with zeros
                    int oldVerts = texcoords.Count / texSize;
                    List<float> widened = new List<float>();
                    for (int v = 0; v < oldVerts; v++)
                    {
                        for (int c = 0; c < stride; c++)
                        {
                            widened.Add(c < texSize ? texcoords[v * texSize + c] : 0.0f);
                        }
                    }
                    texcoords.Clear();
                    for (int w = 0; w < widened.Count; w++)
                    {
                        texcoords.Add(widened[w]);
                    }
                    texSize = stride;
                }
                meshTex = new float[nVertices * stride];
                for (int v = 0; v < nVertices; v++)
                {
                    for (int c = 0; c < stride; c++)
                    {
                        meshTex[v * stride + c] = c < texFloats ? BitConverter.Int32BitsToSingle((int)(long)(uint)fvfNode.Numbers[2 + v * perVertex + c]) : 0.0f;
                    }
                }
                meshTexStride = stride;
            }
        }

        // materials of the file: the new ones are appended to the list, the face attribute is offset by the number already there
        int materialBase = materials.Count;
        int[] faceAttr = new int[nFaces];
        if (materialList != null && materialList.Numbers.Count >= 2)
        {
            int nMaterials = (int)materialList.Numbers[0];
            int nIndexes = (int)materialList.Numbers[1];
            for (int f = 0; f < nFaces; f++)
            {
                int idx = nIndexes == 1 ? 0 : (f < nIndexes ? (int)materialList.Numbers[2 + f] : 0);
                faceAttr[f] = idx;
            }
            for (int i = 0; i < materialList.Children.Count; i++)
            {
                XNode c = materialList.Children[i];
                if (c.Type == "Material")
                {
                    materials.Add(ReadMaterial(c));
                }
                else if (c.Reference.Length > 0)
                {
                    XNode found = FindMaterial(roots, c.Reference);
                    if (found == null)
                    {
                        error = "Mesh: material " + c.Reference + " not found";
                        return false;
                    }
                    materials.Add(ReadMaterial(found));
                }
            }
            if (materials.Count - materialBase != nMaterials)
            {
                error = "Mesh: MeshMaterialList lists " + nMaterials + " materials, found " + (materials.Count - materialBase);
                return false;
            }
        }
        else
        {
            materials.Add(new XMaterial());
        }

        // normals follow the inverse transpose of the frame matrix's 3x3 part (row vectors: n' = n * inverse(A)^T), so a
        // non uniform scale keeps them perpendicular to the surface; the matrix is used as is when it is singular
        float[] nm = NormalMatrix(m);

        // vertex unique on (position index, normal index): the same position with two normals becomes two vertices
        Dictionary<long, int> remap = new Dictionary<long, int>();
        int baseVertex = positions.Count / 3;
        int vertexCount = 0;
        for (int f = 0; f < nFaces; f++)
        {
            int count = (int)n[faceStart[f]];
            int[] corner = new int[count];
            for (int k = 0; k < count; k++)
            {
                int pi = (int)n[faceStart[f] + 1 + k];
                int ni = -1;
                if (meshNormals != null)
                {
                    if (f >= normalFaceCount || (int)nn(normalsNode, faceNormalStart[f]) != count)
                    {
                        error = "Mesh: MeshNormals does not match the faces";
                        return false;
                    }
                    ni = (int)nn(normalsNode, faceNormalStart[f] + 1 + k);
                }
                long key = (long)pi * 1048576L + (long)(ni + 1);
                int v;
                if (!remap.TryGetValue(key, out v))
                {
                    v = vertexCount++;
                    remap[key] = v;
                    float x = (float)n[1 + pi * 3];
                    float y = (float)n[1 + pi * 3 + 1];
                    float z = (float)n[1 + pi * 3 + 2];
                    positions.Add(x * m[0] + y * m[4] + z * m[8] + m[12]);
                    positions.Add(x * m[1] + y * m[5] + z * m[9] + m[13]);
                    positions.Add(x * m[2] + y * m[6] + z * m[10] + m[14]);
                    if (meshNormals != null)
                    {
                        float nx = meshNormals[ni * 3];
                        float ny = meshNormals[ni * 3 + 1];
                        float nz = meshNormals[ni * 3 + 2];
                        float tx = nx * nm[0] + ny * nm[3] + nz * nm[6];
                        float ty = nx * nm[1] + ny * nm[4] + nz * nm[7];
                        float tz = nx * nm[2] + ny * nm[5] + nz * nm[8];
                        float len = MathF.Sqrt(tx * tx + ty * ty + tz * tz);
                        if (len > 0.0f)
                        {
                            tx /= len;
                            ty /= len;
                            tz /= len;
                        }
                        normals.Add(tx);
                        normals.Add(ty);
                        normals.Add(tz);
                    }
                    else
                    {
                        normals.Add(0.0f);
                        normals.Add(0.0f);
                        normals.Add(0.0f);
                    }
                    for (int c = 0; c < texSize; c++)
                    {
                        texcoords.Add(meshTex != null && c < meshTexStride ? meshTex[pi * meshTexStride + c] : 0.0f);
                    }
                }
                corner[k] = baseVertex + v;
            }
            // triangle fan: (0, k, k + 1)
            for (int k = 1; k + 1 < count; k++)
            {
                indices.Add(corner[0]);
                indices.Add(corner[k]);
                indices.Add(corner[k + 1]);
                faceMaterial.Add(materialBase + faceAttr[f]);
            }
        }
        if (meshNormals != null)
        {
            anyNormals = true;
        }
        if (meshTex != null)
        {
            anyTexCoords = true;
        }
        return true;
    }

    static double nn(XNode node, int i)
    {
        return node.Numbers[i];
    }
}

// D3DXComputeNormals and D3DXComputeTangentFrameEx for the two meshes that the Direct3D 9 samples build vertex data from. D3DX9 is not in the repository, so
// these are ports of Microsoft DirectXMesh (MIT licence, github.com/microsoft/DirectXMesh, commit e7265b1):
//   ComputeNormals       <- DirectXMesh/DirectXMeshNormals.cpp, ComputeNormalsWeightedByAngle (l.87-169) and the CNORM_DEFAULT dispatch (l.291-320)
//   ComputeTangentFrame  <- DirectXMesh/DirectXMeshTangentFrame.cpp, ComputeTangentFrameImpl (l.21-182)
// The options follow the documented D3DX defaults: D3DXComputeNormals calls D3DXComputeTangentFrameEx with D3DXTANGENT_CALCULATE_NORMALS only, and with
// dwOptions at their defaults the normal is weighted by the angle of the face at the vertex and the vertices are not wound clockwise. That is CNORM_DEFAULT
// of DirectXMesh (weight by angle, no CNORM_WIND_CW). Neither function splits vertices or reads adjacency here, as the samples pass thresholds below -1
// (POM) or no adjacency (PostProcess).
static class XMeshTools
{
    const float EPSILON = 0.0001f;

    // XMVector3Normalize: a vector of length zero stays zero
    static float[] Normalize3(float[] a)
    {
        float length = Length(a);
        if (length == 0.0f)
        {
            return new float[] { 0.0f, 0.0f, 0.0f };
        }
        return new float[] { a[0] / length, a[1] / length, a[2] / length };
    }

    static float Dot3(float[] a, float[] b)
    {
        return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    }

    static float[] Position(float[] positions, int i)
    {
        return new float[] { positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2] };
    }

    // The angle at a corner between the two edges leaving it: normalize, dot, clamp to -1..1, acos (DirectXMeshNormals.cpp l.124-128)
    static float CornerAngle(float[] e0, float[] e1)
    {
        float w = Dot3(Normalize3(e0), Normalize3(e1));
        w = MathF.Max(-1.0f, MathF.Min(1.0f, w));
        return MathF.Acos(w);
    }

    // ComputeNormals( indices, nFaces, positions, nVerts, CNORM_DEFAULT, normals ): the normal of a vertex is the sum of the normals of the faces that use
    // that very vertex index, each weighted by the angle of the face at the vertex, normalized. XMVectorACos is replaced by MathF.Acos.
    public static float[] ComputeNormals(float[] positions, int[] indices)
    {
        int vertexCount = positions.Length / 3;
        float[] normals = new float[vertexCount * 3];
        for (int face = 0; face * 3 + 2 < indices.Length; face++)
        {
            int i0 = indices[face * 3];
            int i1 = indices[face * 3 + 1];
            int i2 = indices[face * 3 + 2];
            if (i0 == -1 || i1 == -1 || i2 == -1)
            {
                continue;
            }
            float[] p0 = Position(positions, i0);
            float[] p1 = Position(positions, i1);
            float[] p2 = Position(positions, i2);
            float[] u = Sub(p1, p0);
            float[] v = Sub(p2, p0);
            float[] faceNormal = Normalize3(Cross(u, v));
            // corner 0: 1 - 0, 2 - 0; corner 1: 2 - 1, 0 - 1; corner 2: 0 - 2, 1 - 2
            float w0 = CornerAngle(u, v);
            float w1 = CornerAngle(Sub(p2, p1), Sub(p0, p1));
            float w2 = CornerAngle(Sub(p0, p2), Sub(p1, p2));
            for (int c = 0; c < 3; c++)
            {
                normals[i0 * 3 + c] += faceNormal[c] * w0;
                normals[i1 * 3 + c] += faceNormal[c] * w1;
                normals[i2 * 3 + c] += faceNormal[c] * w2;
            }
        }
        for (int i = 0; i < vertexCount; i++)
        {
            float[] n = Normalize3(new float[] { normals[i * 3], normals[i * 3 + 1], normals[i * 3 + 2] });
            normals[i * 3] = n[0];
            normals[i * 3 + 1] = n[1];
            normals[i * 3 + 2] = n[2];
        }
        return normals;
    }

    // ComputeTangentFrame( indices, nFaces, positions, normals, texcoords, nVerts, tangents, bitangents ): per triangle the partial derivatives of the position
    // by u (tangent) and by v (bi-tangent) are summed into the three vertices, then Gram-Schmidt orthonormalized against the vertex normal; degenerate vectors
    // are rebuilt from the normal. texcoords has texStride floats per vertex, the first two are u and v. The tangents and the bi-tangents are 3 floats per
    // vertex. A triangle with a zero (|d| <= 0.0001) texture area is not skipped: its partials are scaled by 1.
    public static void ComputeTangentFrame(float[] positions, float[] normals, float[] texcoords, int texStride, int[] indices, out float[] tangents, out float[] binormals)
    {
        int vertexCount = positions.Length / 3;
        float[] tangent1 = new float[vertexCount * 3];
        float[] tangent2 = new float[vertexCount * 3];
        for (int face = 0; face * 3 + 2 < indices.Length; face++)
        {
            int i0 = indices[face * 3];
            int i1 = indices[face * 3 + 1];
            int i2 = indices[face * 3 + 2];
            if (i0 == -1 || i1 == -1 || i2 == -1)
            {
                continue;
            }
            // s = (du1, du2, dv1, dv2) as XMVectorMergeXY( t1 - t0, t2 - t0 )
            float du1 = texcoords[i1 * texStride] - texcoords[i0 * texStride];
            float dv1 = texcoords[i1 * texStride + 1] - texcoords[i0 * texStride + 1];
            float du2 = texcoords[i2 * texStride] - texcoords[i0 * texStride];
            float dv2 = texcoords[i2 * texStride + 1] - texcoords[i0 * texStride + 1];
            float d = du1 * dv2 - dv1 * du2;
            d = MathF.Abs(d) <= EPSILON ? 1.0f : 1.0f / d;
            // the matrix product of (dv2, -dv1) and (-du2, du1) rows scaled by d with the two edges
            float a0 = dv2 * d;
            float a1 = -dv1 * d;
            float b0 = -du2 * d;
            float b1 = du1 * d;
            float[] p0 = Position(positions, i0);
            float[] e1 = Sub(Position(positions, i1), p0);
            float[] e2 = Sub(Position(positions, i2), p0);
            for (int c = 0; c < 3; c++)
            {
                float t1 = a0 * e1[c] + a1 * e2[c];
                float t2 = b0 * e1[c] + b1 * e2[c];
                tangent1[i0 * 3 + c] += t1;
                tangent1[i1 * 3 + c] += t1;
                tangent1[i2 * 3 + c] += t1;
                tangent2[i0 * 3 + c] += t2;
                tangent2[i1 * 3 + c] += t2;
                tangent2[i2 * 3 + c] += t2;
            }
        }
        tangents = new float[vertexCount * 3];
        binormals = new float[vertexCount * 3];
        for (int j = 0; j < vertexCount; j++)
        {
            // Gram-Schmidt orthonormalization
            float[] n0 = Normalize3(new float[] { normals[j * 3], normals[j * 3 + 1], normals[j * 3 + 2] });
            float[] tan1 = new float[] { tangent1[j * 3], tangent1[j * 3 + 1], tangent1[j * 3 + 2] };
            float[] tan2 = new float[] { tangent2[j * 3], tangent2[j * 3 + 1], tangent2[j * 3 + 2] };
            float d1 = Dot3(n0, tan1);
            float[] v1 = new float[] { tan1[0] - d1 * n0[0], tan1[1] - d1 * n0[1], tan1[2] - d1 * n0[2] };
            float[] t1 = Normalize3(v1);
            float dn = Dot3(n0, tan2);
            float dt = Dot3(t1, tan2);
            float[] v2 = new float[]
            {
                tan2[0] - dn * n0[0] - dt * t1[0],
                tan2[1] - dn * n0[1] - dt * t1[1],
                tan2[2] - dn * n0[2] - dt * t1[2]
            };
            float[] t2 = Normalize3(v2);
            // handle degenerate vectors
            float len1 = Length(t1);
            float len2 = Length(t2);
            if (len1 <= EPSILON || len2 <= EPSILON)
            {
                if (len1 > 0.5f)
                {
                    // reset the bi-tangent from the tangent and the normal
                    t2 = Cross(n0, t1);
                }
                else if (len2 > 0.5f)
                {
                    // reset the tangent from the bi-tangent and the normal
                    t1 = Cross(t2, n0);
                }
                else
                {
                    // reset both from the normal, using the axis the normal is least aligned with
                    float[] axis;
                    float x0 = MathF.Abs(n0[0]);
                    float x1 = MathF.Abs(n0[1]);
                    float x2 = MathF.Abs(n0[2]);
                    if (x0 < x1)
                    {
                        axis = x0 < x2 ? new float[] { 1.0f, 0.0f, 0.0f } : new float[] { 0.0f, 0.0f, 1.0f };
                    }
                    else if (x1 < x2)
                    {
                        axis = new float[] { 0.0f, 1.0f, 0.0f };
                    }
                    else
                    {
                        axis = new float[] { 0.0f, 0.0f, 1.0f };
                    }
                    t1 = Cross(n0, axis);
                    t2 = Cross(n0, t1);
                }
            }
            for (int c = 0; c < 3; c++)
            {
                tangents[j * 3 + c] = t1[c];
                binormals[j * 3 + c] = t2[c];
            }
        }
    }

    // D3DXComputeBoundingSphere: the centre is the average of the vertex positions and the radius the largest distance from it to a vertex
    public static float ComputeBoundingSphere(float[] positions, float[] center)
    {
        int count = positions.Length / 3;
        double sx = 0.0;
        double sy = 0.0;
        double sz = 0.0;
        for (int i = 0; i < count; i++)
        {
            sx += positions[i * 3];
            sy += positions[i * 3 + 1];
            sz += positions[i * 3 + 2];
        }
        center[0] = (float)(sx / count);
        center[1] = (float)(sy / count);
        center[2] = (float)(sz / count);
        float radius = 0.0f;
        for (int i = 0; i < count; i++)
        {
            float x = positions[i * 3] - center[0];
            float y = positions[i * 3 + 1] - center[1];
            float z = positions[i * 3 + 2] - center[2];
            float d = MathF.Sqrt(x * x + y * y + z * z);
            if (d > radius)
            {
                radius = d;
            }
        }
        return radius;
    }

    static float[] Sub(float[] a, float[] b)
    {
        return new float[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
    }

    static float[] Cross(float[] a, float[] b)
    {
        return new float[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }

    static float Length(float[] a)
    {
        return MathF.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
    }
}
