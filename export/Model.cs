using CodeWalker.GameFiles;
using SharpDX;

sealed class Piece
{
    public Texture Tex;
    public bool Cutout;
    public float[] Pos;
    public float[] Nrm;
    public float[] Uv;
    public int[] Idx;
    public bool InRange;
}

static class Model
{
    static readonly uint[] DiffuseNames = { 4059966321, 3576369631, 3004704155, 181641832 };

    static bool Skip(string s) =>
        s.Contains("water") || s.Contains("mirror") || s.StartsWith("decal_normal_only") || s.StartsWith("decal_amb_only") || s.StartsWith("cpv_only") || s.Contains("shadow_proxy") || s.Contains("shadow_only") || s.Contains("cable");

    static Vector3 Read3(byte[] b, int o, VertexComponentType t) => t switch
    {
        VertexComponentType.Float3 or VertexComponentType.Float4 => new Vector3(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8)),
        VertexComponentType.Half4 => new Vector3((float)BitConverter.ToHalf(b, o), (float)BitConverter.ToHalf(b, o + 2), (float)BitConverter.ToHalf(b, o + 4)),
        VertexComponentType.Colour or VertexComponentType.UByte4 => new Vector3(b[o] / 127.5f - 1, b[o + 1] / 127.5f - 1, b[o + 2] / 127.5f - 1),
        VertexComponentType.RGBA8SNorm => new Vector3((sbyte)b[o] / 127f, (sbyte)b[o + 1] / 127f, (sbyte)b[o + 2] / 127f),
        _ => Vector3.UnitZ,
    };

    static Vector2 Read2(byte[] b, int o, VertexComponentType t) => t switch
    {
        VertexComponentType.Float2 or VertexComponentType.Float3 or VertexComponentType.Float4 => new Vector2(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4)),
        VertexComponentType.Half2 or VertexComponentType.Half4 => new Vector2((float)BitConverter.ToHalf(b, o), (float)BitConverter.ToHalf(b, o + 2)),
        _ => Vector2.Zero,
    };

    static Texture DiffuseOf(ShaderFX sh, Archetype a, DrawableBase d)
    {
        var pl = sh?.ParametersList;
        if (pl?.Parameters == null) return null;
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < pl.Parameters.Length; i++)
        {
            if (pl.Parameters[i].DataType != 0 || pl.Parameters[i].Data is not TextureBase) continue;
            int r = Array.IndexOf(DiffuseNames, (uint)pl.Hashes[i]);
            if (r < 0) r = 100 + i;
            if (r < bestRank) { bestRank = r; best = i; }
        }
        if (best < 0) return null;
        var tb = (TextureBase)pl.Parameters[best].Data;
        if (tb is Texture t && t.Data != null) return t;
        return Game.FindTexture(tb.NameHash, a, d);
    }

    public static List<Piece> Extract(Archetype a, DrawableBase d, Vector3 at, Quaternion rot, Vector3 scale)
    {
        var list = new List<Piece>();
        var models = d.DrawableModels?.High;
        if (models == null) return list;
        foreach (var m in models)
        {
            if (m?.Geometries == null) continue;
            foreach (var g in m.Geometries)
            {
                var sh = g.Shader;
                var sname = JenkIndex.GetString(sh?.FileName ?? 0) ?? "";
                if (Skip(sname)) continue;
                var vd = g.VertexData;
                var ib = g.IndexBuffer?.Indices;
                if (vd?.VertexBytes == null || vd.Info == null || ib == null || ib.Length < 3) continue;
                var info = vd.Info;
                if ((info.Flags & 1) == 0) continue;
                int n = vd.VertexCount, stride = vd.VertexStride;
                var b = vd.VertexBytes;
                bool hasN = (info.Flags & (1 << 3)) != 0, hasT = (info.Flags & (1 << 6)) != 0;
                int oP = info.GetComponentOffset(0), oN = hasN ? info.GetComponentOffset(3) : 0, oT = hasT ? info.GetComponentOffset(6) : 0;
                var tP = info.GetComponentType(0);
                var tN = hasN ? info.GetComponentType(3) : 0;
                var tT = hasT ? info.GetComponentType(6) : 0;
                var pos = new float[n * 3];
                var nrm = new float[n * 3];
                var uv = new float[n * 2];
                bool inRange = true;
                for (int i = 0; i < n; i++)
                {
                    int o = i * stride;
                    var p = at + Vector3.Transform(Read3(b, o + oP, tP) * scale, rot);
                    var nv = hasN ? Vector3.Normalize(Vector3.Transform(Read3(b, o + oN, tN), rot)) : Vector3.UnitZ;
                    var t = hasT ? Read2(b, o + oT, tT) : Vector2.Zero;
                    if (!float.IsFinite(t.X) || !float.IsFinite(t.Y)) t = Vector2.Zero;
                    pos[3 * i] = p.X; pos[3 * i + 1] = p.Z; pos[3 * i + 2] = -p.Y;
                    nrm[3 * i] = nv.X; nrm[3 * i + 1] = nv.Z; nrm[3 * i + 2] = -nv.Y;
                    uv[2 * i] = t.X; uv[2 * i + 1] = t.Y;
                    if (t.X < -0.02f || t.X > 1.02f || t.Y < -0.02f || t.Y > 1.02f) inRange = false;
                }
                var idx = new int[ib.Length - ib.Length % 3];
                for (int i = 0; i < idx.Length; i++) idx[i] = ib[i] < n ? ib[i] : 0;
                var diffuse = DiffuseOf(sh, a, d);
                if (diffuse?.Name != null && diffuse.Name.EndsWith("_default", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new Piece
                {
                    Tex = diffuse,
                    Cutout = sname.Contains("cutout") || sname.Contains("alpha") || sname.Contains("decal") || sname.StartsWith("trees"),
                    Pos = pos, Nrm = nrm, Uv = uv, Idx = idx, InRange = inRange,
                });
            }
        }
        return list;
    }
}
