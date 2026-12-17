using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CodeWalker.GameFiles;
using SharpDX;

var gta = Environment.GetEnvironmentVariable("GTAV_DIR") ?? @"C:\Program Files\Rockstar Games\Grand Theft Auto V Legacy";
var atOnly = args.Length > 0 && args[0] == "at";
if (atOnly) args = args[1..];
var outDir = Path.GetFullPath(args.Length > 0 ? args[0] : "raw");
var limit = args.Length > 1 ? int.Parse(args[1]) : int.MaxValue;
Directory.CreateDirectory(Path.Combine(outDir, "models"));

Game.Init(gta);
var archetypes = (Dictionary<uint, Archetype>)typeof(GameFileCache).GetField("archetypeDict", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Game.Cache);
var mlos = archetypes.Values.OfType<MloArchetype>()
    .Where(m => !string.IsNullOrEmpty(m.Name))
    .GroupBy(m => m.Name.ToLowerInvariant()).Select(g => g.First())
    .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
    .Take(limit)
    .ToList();
var wanted = mlos.Select(m => m.Hash).ToHashSet();
Console.WriteLine($"interiors {mlos.Count}");

var instances = new ConcurrentDictionary<uint, ConcurrentBag<float[]>>();
Parallel.ForEach(Game.Cache.YmapDict.Values, new ParallelOptions { MaxDegreeOfParallelism = 8 }, e =>
{
    var y = Game.Ymap(e);
    if (y?.CMloInstanceDefs == null) return;
    foreach (var inst in y.CMloInstanceDefs)
    {
        uint h = inst.CEntityDef.archetypeName;
        if (!wanted.Contains(h)) continue;
        var p = inst.CEntityDef.position;
        var q = Quaternion.Normalize(new Quaternion(inst.CEntityDef.rotation));
        instances.GetOrAdd(h, _ => new()).Add(new[] { MathF.Round(p.X, 2), MathF.Round(p.Y, 2), MathF.Round(p.Z, 2), MathF.Round(q.X, 5), MathF.Round(q.Y, 5), MathF.Round(q.Z, 5), MathF.Round(q.W, 5) });
    }
});
Console.WriteLine($"placed {instances.Count}");
if (atOnly)
{
    var file = Path.Combine(outDir, "interiors.json");
    var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file));
    int rotated = 0;
    foreach (var r in root["interiors"].AsArray())
    {
        var h = JenkHash.GenHash((string)r["name"]);
        var list = instances.TryGetValue(h, out var at) ? at.OrderBy(p => p[0]).ThenBy(p => p[1]).ThenBy(p => p[2]).ToList() : new List<float[]>();
        rotated += list.Count(p => p[6] < 0.99999f);
        r["at"] = JsonSerializer.SerializeToNode(list);
    }
    File.WriteAllText(file, root.ToJsonString());
    Console.WriteLine($"at patched, rotated {rotated}");
    return;
}

var setHashes = mlos.SelectMany(m => m.entitySets ?? []).Select(s => (uint)s._Data.name).ToHashSet();
var names = new ConcurrentDictionary<uint, string>();
foreach (var h in setHashes)
{
    var s = JenkIndex.TryGetString(h);
    if (!string.IsNullOrEmpty(s)) names[h] = s;
}
Parallel.ForEach(Game.Cache.RpfMan.AllRpfs.Where(r => r.AllEntries != null).SelectMany(r => r.AllEntries).OfType<RpfFileEntry>().Where(f => f.NameLower.EndsWith(".ysc")), e =>
{
    byte[] d;
    try { d = Game.Cache.RpfMan.GetFileData(e.Path); } catch { return; }
    if (d == null) return;
    int start = -1;
    for (int i = 0; i <= d.Length; i++)
    {
        if (i < d.Length && d[i] >= 32 && d[i] < 127) { if (start < 0) start = i; continue; }
        if (start >= 0 && i - start >= 3 && i - start < 80)
        {
            var s = Encoding.ASCII.GetString(d, start, i - start);
            var h = JenkHash.GenHash(s.ToLowerInvariant());
            if (setHashes.Contains(h)) names.TryAdd(h, s);
        }
        start = -1;
    }
});
Console.WriteLine($"entity sets {setHashes.Count}, named {names.Count}");

static bool Helper(string n)
{
    n = n.ToLowerInvariant();
    return n.Contains("ducttape") || n.Contains("proxy") || (n.Contains("shadow") && !n.Contains("shadowdecal")) || n.EndsWith("_shad");
}

string SetName(uint h) => names.TryGetValue(h, out var s) ? s : $"0x{h:X8}";

(byte[] glb, int tris, float[] min, float[] max, int missing)? Build(IEnumerable<MCEntityDef> ents)
{
    var prims = new List<GPrim>();
    var mats = new List<GMat>();
    var byTex = new Dictionary<(Texture, bool, bool), int>();
    int tris = 0, missing = 0;
    var min = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
    var max = new[] { float.MinValue, float.MinValue, float.MinValue };
    foreach (var ent in ents)
    {
        var c = ent._Data;
        if ((c.flags & 0x2800000) != 0) continue;
        var a = Game.Cache.GetArchetype(c.archetypeName);
        if (a != null && Helper(a.Name)) continue;
        var d = a == null ? null : Game.Drawable(a);
        if (d == null) { missing++; continue; }
        var q = new Quaternion(c.rotation);
        if (q != Quaternion.Identity) q = Quaternion.Invert(q);
        var pieces = Model.Extract(a, d, c.position, q, new Vector3(c.scaleXY, c.scaleXY, c.scaleZ));
        foreach (var p in pieces)
        {
            var key = (p.Tex, p.Cutout, !p.InRange);
            if (!byTex.TryGetValue(key, out var mi))
            {
                mi = mats.Count;
                byTex[key] = mi;
                mats.Add(new GMat { Png = Png.Encode(Tex.Get(p.Tex, 256)), Cutout = p.Cutout, Repeat = !p.InRange });
                prims.Add(new GPrim { Mat = mi });
            }
            prims[mi].Add(p, (u, v) => (u, v));
            tris += p.Idx.Length / 3;
            for (int i = 0; i < p.Pos.Length; i += 3)
                for (int k = 0; k < 3; k++) { min[k] = Math.Min(min[k], p.Pos[i + k]); max[k] = Math.Max(max[k], p.Pos[i + k]); }
        }
    }
    if (tris == 0) return null;
    return (Glb.Write(prims, mats), tris, min, max, missing);
}

static float[] R(float[] v) => v.Select(x => MathF.Round(x, 2)).ToArray();

var rows = new ConcurrentBag<Dictionary<string, object>>();
int done = 0;
Parallel.ForEach(mlos, new ParallelOptions { MaxDegreeOfParallelism = 6 }, m =>
{
    try
    {
        var name = m.Name.ToLowerInvariant();
        var b = Build(m.entities ?? []);
        if (b == null) return;
        File.WriteAllBytes(Path.Combine(outDir, "models", $"{name}.glb"), b.Value.glb);
        var sets = new List<object[]>();
        foreach (var s in m.entitySets ?? [])
        {
            var setName = SetName(s._Data.name);
            var count = s.Entities?.Length ?? 0;
            var sb = count > 0 ? Build(s.Entities) : null;
            string key = null;
            if (sb != null)
            {
                key = $"{name}/{setName.ToLowerInvariant()}";
                Directory.CreateDirectory(Path.Combine(outDir, "sets", name));
                File.WriteAllBytes(Path.Combine(outDir, "sets", $"{key}.glb"), sb.Value.glb);
            }
            sets.Add(new object[] { setName, count, key });
        }
        var rooms = (m.rooms ?? []).Select(r => new object[] { r.RoomName, r.AttachedObjects?.Length ?? 0 }).ToList();
        rows.Add(new Dictionary<string, object>
        {
            ["name"] = name,
            ["ytyp"] = Path.GetFileNameWithoutExtension(m.Ytyp?.RpfFileEntry?.Name ?? ""),
            ["entities"] = m.entities?.Length ?? 0,
            ["missing"] = b.Value.missing,
            ["triangles"] = b.Value.tris,
            ["min"] = R(b.Value.min),
            ["max"] = R(b.Value.max),
            ["rooms"] = rooms,
            ["portals"] = m.portals?.Length ?? 0,
            ["sets"] = sets,
            ["at"] = instances.TryGetValue(m.Hash, out var at) ? at.OrderBy(p => p[0]).ThenBy(p => p[1]).ThenBy(p => p[2]).ToList() : new List<float[]>(),
        });
    }
    catch (Exception ex) { Console.WriteLine($"{m.Name}: {ex.Message}"); }
    var n = Interlocked.Increment(ref done);
    if (n % 25 == 0) { Console.WriteLine($"{n}/{mlos.Count}"); Game.Trim(); Tex.Trim(); }
});
var sorted = rows.OrderBy(r => (string)r["name"], StringComparer.Ordinal).ToList();
File.WriteAllText(Path.Combine(outDir, "interiors.json"), JsonSerializer.Serialize(new { interiors = sorted }));
Console.WriteLine($"exported {sorted.Count}, sets {sorted.Sum(r => ((List<object[]>)r["sets"]).Count(s => s[2] != null))}, unplaced {sorted.Count(r => ((List<float[]>)r["at"]).Count == 0)}");
