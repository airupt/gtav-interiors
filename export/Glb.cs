using System.Text.Json.Nodes;

sealed class GPrim
{
    public List<float> Pos = new(), Nrm = new(), Uv = new();
    public List<int> Idx = new();
    public int Mat;

    public void Add(Piece p, Func<float, float, (float, float)> map)
    {
        int b = Pos.Count / 3;
        Pos.AddRange(p.Pos);
        Nrm.AddRange(p.Nrm);
        for (int i = 0; i < p.Uv.Length; i += 2)
        {
            var (u, v) = map(p.Uv[i], p.Uv[i + 1]);
            Uv.Add(u);
            Uv.Add(v);
        }
        foreach (var i in p.Idx) Idx.Add(b + i);
    }
}

sealed class GMat
{
    public byte[] Png;
    public bool Cutout;
    public bool Repeat;
}

static class Glb
{
    public static byte[] Write(List<GPrim> prims, List<GMat> mats)
    {
        var bin = new MemoryStream();
        var views = new JsonArray();
        var accessors = new JsonArray();
        int View(byte[] data, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var v = new JsonObject { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = data.Length };
            if (target != null) v["target"] = target;
            bin.Write(data);
            views.Add(v);
            return views.Count - 1;
        }
        int Acc(float[] f, int comps, string type, bool minmax)
        {
            var bytes = new byte[f.Length * 4];
            Buffer.BlockCopy(f, 0, bytes, 0, bytes.Length);
            var a = new JsonObject { ["bufferView"] = View(bytes, 34962), ["componentType"] = 5126, ["count"] = f.Length / comps, ["type"] = type };
            if (minmax)
            {
                var mn = new JsonArray(); var mx = new JsonArray();
                for (int c = 0; c < comps; c++)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = c; i < f.Length; i += comps) { lo = Math.Min(lo, f[i]); hi = Math.Max(hi, f[i]); }
                    mn.Add(lo); mx.Add(hi);
                }
                a["min"] = mn; a["max"] = mx;
            }
            accessors.Add(a);
            return accessors.Count - 1;
        }
        var primitives = new JsonArray();
        foreach (var p in prims)
        {
            if (p.Idx.Count == 0) continue;
            var ib = new byte[p.Idx.Count * 4];
            Buffer.BlockCopy(p.Idx.ToArray(), 0, ib, 0, ib.Length);
            accessors.Add(new JsonObject { ["bufferView"] = View(ib, 34963), ["componentType"] = 5125, ["count"] = p.Idx.Count, ["type"] = "SCALAR" });
            int ia = accessors.Count - 1;
            primitives.Add(new JsonObject
            {
                ["attributes"] = new JsonObject
                {
                    ["POSITION"] = Acc(p.Pos.ToArray(), 3, "VEC3", true),
                    ["NORMAL"] = Acc(p.Nrm.ToArray(), 3, "VEC3", false),
                    ["TEXCOORD_0"] = Acc(p.Uv.ToArray(), 2, "VEC2", false),
                },
                ["indices"] = ia,
                ["material"] = p.Mat,
            });
        }
        var images = new JsonArray();
        var textures = new JsonArray();
        var materials = new JsonArray();
        var samplers = new JsonArray
        {
            new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 33071, ["wrapT"] = 33071 },
            new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 },
        };
        for (int i = 0; i < mats.Count; i++)
        {
            var m = mats[i];
            images.Add(new JsonObject { ["bufferView"] = View(m.Png, null), ["mimeType"] = "image/png" });
            textures.Add(new JsonObject { ["source"] = i, ["sampler"] = m.Repeat ? 1 : 0 });
            var mat = new JsonObject
            {
                ["name"] = m.Cutout ? $"cutout{i}" : $"opaque{i}",
                ["doubleSided"] = true,
                ["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = new JsonObject { ["index"] = i }, ["metallicFactor"] = 0, ["roughnessFactor"] = 1 },
            };
            if (m.Cutout) { mat["alphaMode"] = "MASK"; mat["alphaCutoff"] = 0.33; }
            materials.Add(mat);
        }
        while (bin.Length % 4 != 0) bin.WriteByte(0);
        var root = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0" },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
            ["nodes"] = new JsonArray(new JsonObject { ["mesh"] = 0 }),
            ["meshes"] = new JsonArray(new JsonObject { ["primitives"] = primitives }),
            ["accessors"] = accessors,
            ["bufferViews"] = views,
            ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length }),
            ["images"] = images,
            ["textures"] = textures,
            ["samplers"] = samplers,
            ["materials"] = materials,
        };
        var json = System.Text.Encoding.UTF8.GetBytes(root.ToJsonString());
        int jpad = (4 - json.Length % 4) % 4;
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + json.Length + jpad + 8 + bin.Length));
        w.Write((uint)(json.Length + jpad)); w.Write(0x4E4F534Au); w.Write(json); for (int i = 0; i < jpad; i++) w.Write((byte)0x20);
        w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
        return o.ToArray();
    }
}
