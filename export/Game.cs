using System.Collections.Concurrent;
using System.Reflection;
using CodeWalker.GameFiles;

static class Game
{
    public static GameFileCache Cache;
    static Dictionary<uint, RpfFileEntry> textureLookup;
    static readonly ConcurrentDictionary<uint, Lazy<YdrFile>> ydrs = new();
    static readonly ConcurrentDictionary<uint, Lazy<YddFile>> ydds = new();
    static readonly ConcurrentDictionary<uint, Lazy<YftFile>> yfts = new();
    static readonly ConcurrentDictionary<uint, Lazy<YtdFile>> ytds = new();

    public static void Init(string folder)
    {
        GTA5Keys.LoadFromPath(folder, false, null);
        Cache = new GameFileCache(2L << 30, 3600, folder, false, null, false, "Installers;_CommonRedist");
        Cache.EnableDlc = true;
        Cache.SelectedDlc = string.Empty;
        Cache.LoadVehicles = false;
        Cache.LoadPeds = false;
        Cache.LoadAudio = false;
        Cache.Init(_ => { }, _ => { });
        textureLookup = (Dictionary<uint, RpfFileEntry>)typeof(GameFileCache).GetField("textureLookup", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Cache);
    }

    public static void Trim()
    {
        ydrs.Clear();
        ydds.Clear();
        yfts.Clear();
        ytds.Clear();
    }

    static T Load<T>(ConcurrentDictionary<uint, Lazy<T>> cache, Dictionary<uint, RpfFileEntry> source, uint hash) where T : class, PackedFile, new()
    {
        if (hash == 0) return null;
        return cache.GetOrAdd(hash, h => new Lazy<T>(() =>
        {
            if (!source.TryGetValue(h, out var e)) return null;
            try { return Cache.RpfMan.GetFile<T>(e); }
            catch { return null; }
        })).Value;
    }

    public static YmapFile Ymap(RpfFileEntry e)
    {
        try { return Cache.RpfMan.GetFile<YmapFile>(e); }
        catch { return null; }
    }

    public static YtdFile Ytd(uint h) => Load(ytds, Cache.YtdDict, h);

    public static DrawableBase Drawable(Archetype a)
    {
        if (a == null) return null;
        if (a.DrawableDict != 0)
        {
            var ydd = Load(ydds, Cache.YddDict, a.DrawableDict);
            if (ydd?.Dict != null && ydd.Dict.TryGetValue(a.Hash, out var d)) return d;
        }
        var ydr = Load(ydrs, Cache.YdrDict, a.Hash);
        if (ydr?.Drawable != null) return ydr.Drawable;
        var yft = Load(yfts, Cache.YftDict, a.Hash);
        return yft?.Fragment?.Drawable;
    }

    public static Texture FindTexture(uint tex, Archetype a, DrawableBase d)
    {
        var t = d?.ShaderGroup?.TextureDictionary?.Lookup(tex);
        if (t != null) return t;
        uint txd = a?.TextureDict ?? 0;
        for (int i = 0; txd != 0 && i < 8; i++)
        {
            t = Ytd(txd)?.TextureDict?.Lookup(tex);
            if (t != null) return t;
            txd = Cache.TryGetParentYtdHash(txd);
        }
        if (textureLookup.TryGetValue(tex, out var e)) return Ytd(e.ShortNameHash)?.TextureDict?.Lookup(tex);
        return null;
    }
}
