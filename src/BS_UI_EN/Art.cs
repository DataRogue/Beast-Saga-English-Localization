using System;
using System.Collections.Generic;
using System.IO;
using FairyGUI;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// Pictures with Chinese painted in never pass through the text hooks, so the mod carries English
    /// versions of them (tools/build_art.py draws them) and puts them in place while the game runs:
    ///   art/textures/&lt;texture name&gt;.png     a Unity texture, found by its name (the tutorial hint boxes)
    ///   art/fgui/&lt;package&gt;/&lt;item id&gt;.png    a FairyGUI picture (the clock faces, the tags on the martial arts page)
    /// Nothing in the game's own files is changed. A picture that is missing from the folder stays as the
    /// game drew it.
    /// </summary>
    public class ArtSwap : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("art");
        public ArtSwap(IntPtr ptr) : base(ptr) { }

        class Fgui
        {
            public string Package, Item, File;
            public Texture2D Texture;
            public NTexture Ours;
            public bool Failed;
        }

        static readonly Dictionary<string, string> TextureFiles = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, byte[]> TextureBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        // By Unity's instance id, not the wrapper's address: an address freed with a map's textures can come back for the
        // same picture loaded again, which was then taken as done and stayed Chinese.
        static readonly HashSet<int> DoneTextures = new HashSet<int>();
        static readonly List<Fgui> FguiItems = new List<Fgui>();
        static int _swappedTextures, _swappedFgui;

        int _tick, _bundles = -1, _scenes = -1;
        string _scene;
        float _scanAt = 1f, _scanAgainAt = -1f, _scanLateAt = -1f;

        public static int Count => TextureFiles.Count + FguiItems.Count;

        internal static void Begin(Plugin plugin, string dir)
        {
            if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("no art folder, pictures stay as the game drew them");
            var tex = Path.Combine(dir, "textures");
            if (Directory.Exists(tex))
                foreach (var f in Directory.GetFiles(tex, "*.png"))
                    TextureFiles[Path.GetFileNameWithoutExtension(f)] = f;
            var fgui = Path.Combine(dir, "fgui");
            if (Directory.Exists(fgui))
                foreach (var p in Directory.GetDirectories(fgui))
                    foreach (var f in Directory.GetFiles(p, "*.png"))
                        FguiItems.Add(new Fgui { Package = Path.GetFileName(p), Item = Path.GetFileNameWithoutExtension(f), File = f });
            if (Count == 0) throw new FileNotFoundException("the art folder holds no pictures");
            // The calls the swap depends on: fail here, with a line in the report, when the game no longer has them.
            if (typeof(UIPackage).GetMethod("GetByName", new[] { typeof(string) }) == null || typeof(UIPackage).GetMethod("GetItem", new[] { typeof(string) }) == null)
                throw new MissingMethodException("UIPackage.GetByName / GetItem");
            if (typeof(PackageItem).GetProperty("texture") == null) throw new MissingMemberException("PackageItem.texture");
            plugin.AddComponent<ArtSwap>();
            Compat.Note($"art: {TextureFiles.Count} textures by name, {FguiItems.Count} FairyGUI pictures");
        }

        void Update()
        {
            if (!F.Ok) return;
            long __t = Perf.Start();
            try { Step(); } catch (Exception e) { Compat.Fail(F, e); } finally { Perf.Stop(Perf.Art, __t); }
        }

        void Step()
        {
            if (_pending != null)
            {
                long t = Perf.Start();
                try { ScanSome(); }
                catch (Exception e) { _pending = null; Plugin.L.LogWarning("art (textures): " + e.GetType().Name + ": " + e.Message); Compat.Fail(F, e); }
                finally { Perf.Stop(Perf.Extra, t); }
            }
            if (++_tick % 30 != 0) return;
            try { FguiPass(); }
            catch (Exception e) { Plugin.L.LogWarning("art (FairyGUI): " + e.GetType().Name + ": " + e.Message); Compat.Fail(F, e); }
            if (TextureFiles.Count == 0) return;
            try
            {
                // Maps arrive as asset bundles and scenes; look again shortly after either changes, and now and then anyway
                // (the controller variants of the hint boxes load only when a controller is picked up).
                float now = Time.realtimeSinceStartup;
                var loaded = AssetBundle.GetAllLoadedAssetBundles_Native();
                int bundles = loaded == null ? 0 : loaded.Length;
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                int scenes = UnityEngine.SceneManagement.SceneManager.sceneCount;
                if (bundles != _bundles || scenes != _scenes || scene != _scene)
                {
                    // Whatever the game threw away with the change: our pictures get new wrappers (GitHub issues 17, 18).
                    // Only pictures that really broke are made again. Making every one again at each change (as before
                    // 0.1.6) cost 5 to 60 ms right when the game loads something, in a cutscene too, and left the old
                    // wrappers' materials behind each time.
                    if (_scene != null) { if (OldRenew) { Badge.Renew(); Renew(); } else { Badge.Check(); Check(); } Renews++; }
                    _bundles = bundles; _scenes = scenes; _scene = scene;
                    _scanAt = now + 0.2f; _scanAgainAt = now + 1.5f; _scanLateAt = now + 4f;
                }
                if (_scanAt >= 0 && now >= _scanAt) { _scanAt = now + 20f; TexturePass(); }
                else if (_scanAgainAt >= 0 && now >= _scanAgainAt) { _scanAgainAt = -1f; TexturePass(); }
                else if (_scanLateAt >= 0 && now >= _scanLateAt) { _scanLateAt = -1f; TexturePass(); }
            }
            catch (Exception e) { Plugin.L.LogWarning("art (textures): " + e.GetType().Name + ": " + e.Message); }
        }

        static void TexturePass()
        {
            long __t = Perf.Start();
            try { TexturePassBody(); } finally { Perf.Stop(Perf.Extra, __t); }
        }

        // The textures of one look, worked through a few at a time: one pass over all of them (1,200 to 1,800, each
        // name read through the interop, a picture decoded for each match) took 25 to 60 ms in one frame after every
        // map change, and the game may load in the middle of a cutscene.
        static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> _pending;
        static int _at;
        const double Budget = 2.0;                 // ms of one frame
        // Every texture whose name was read once (a name does not change): a later look skips it.
        static readonly HashSet<int> Looked = new HashSet<int>();

        static void TexturePassBody()
        {
            if (_pending != null) return;          // a look is still going on
            var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<Texture2D>());
            if (all == null || all.Length == 0) return;
            _pending = all; _at = 0;
            ScanSome();
        }

        static void ScanSome()
        {
            var all = _pending;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double tick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            while (_at < all.Length)
            {
                if ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * tick > Budget) return;
                var o = all[_at++];
                if (o == null) continue;
                int id = o.GetInstanceID();
                if (DoneTextures.Contains(id) || !Looked.Add(id)) continue;
                var name = o.name;
                if (string.IsNullOrEmpty(name) || !TextureFiles.TryGetValue(name, out var file)) continue;
                DoneTextures.Add(id);
                var tex = o.TryCast<Texture2D>();
                if (tex == null) continue;
                try
                {
                    if (!TextureBytes.TryGetValue(name, out var bytes)) TextureBytes[name] = bytes = File.ReadAllBytes(file);
                    int w = tex.width, h = tex.height;
                    if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)bytes, true))
                        throw new InvalidOperationException("Unity would not read the picture");
                    _swappedTextures++;
                    if (tex.width != w || tex.height != h)
                        Plugin.L.LogWarning($"art: {name} is {tex.width}x{tex.height}, the game's is {w}x{h}");
                    Plugin.L.LogInfo($"art: texture {name} is English now ({_swappedTextures} so far)");
                }
                catch (Exception e) { Plugin.L.LogWarning($"art: texture {name} stays as it was: {e.GetType().Name}: {e.Message}"); }
            }
            _pending = null;
        }

        internal static int Renews;
        /// <summary>Dev ("renew old"): make every picture again at each change, as before, to compare.</summary>
        internal static bool OldRenew;

        /// <summary>After the game loaded or unloaded something: a swapped picture whose texture, shader or materials the
        /// game threw away gets a new wrapper on the next pass; the others stay as they are.</summary>
        static void Check()
        {
            foreach (var a in FguiItems)
            {
                if (a.Failed || a.Ours == null || !Pictures.Broken(a.Ours)) continue;
                Pictures.Free(a.Ours);
                a.Ours = null;
            }
        }

        /// <summary>Times a FairyGUI picture was made again because the game had disposed of it.</summary>
        internal static int Rebuilt { get; private set; }

        /// <summary>Every swapped FairyGUI picture gets a new wrapper round the Unity picture it has; the next pass
        /// (within half a second) puts it in place and hands it to the pictures on screen.</summary>
        internal static void Renew()
        {
            foreach (var a in FguiItems) if (!a.Failed) a.Ours = null;
        }

        /// <summary>Dev: dispose of every swapped FairyGUI picture the way the game does when it unloads a package.</summary>
        internal static string Kill(bool native = false)
        {
            int n = 0;
            foreach (var a in FguiItems)
            {
                if (a.Ours == null) continue;
                try { if (native) UnityEngine.Object.Destroy(a.Ours.nativeTexture); else a.Ours.Dispose(); n++; } catch (Exception) { }
            }
            return n + " swapped pictures disposed of; made again so far: " + Rebuilt;
        }

        static void FguiPass()
        {
            List<Fgui> fresh = null;
            foreach (var a in FguiItems)
            {
                if (a.Failed) continue;
                var pkg = UIPackage.GetByName(a.Package);
                if (pkg == null) continue;                       // not loaded yet
                var item = pkg.GetItem(a.Item);
                if (item == null) { a.Failed = true; Plugin.L.LogWarning($"art: {a.Package} has no picture {a.Item}"); continue; }
                var cur = item.texture;
                // Ours, but disposed of by the game (it does that when it unloads a UI package): a disposed
                // NTexture is drawn as a pink rectangle (GitHub issue 18). Make it again.
                if (a.Ours != null && !Badge.Holding && Badge.Dead(a.Ours))
                {
                    a.Ours = null;
                    try { if (a.Texture == null || a.Texture.m_CachedPtr == IntPtr.Zero) a.Texture = null; } catch { a.Texture = null; }
                    Rebuilt++;
                    Plugin.L.LogWarning($"art: the game disposed of {a.Package}/{a.Item}; made again ({Rebuilt})");
                }
                if (a.Ours != null && cur != null && cur.Pointer == a.Ours.Pointer) continue;   // still in place
                try
                {
                    if (a.Texture == null)
                    {
                        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!ImageConversion.LoadImage(t, (Il2CppStructArray<byte>)File.ReadAllBytes(a.File), true))
                            throw new InvalidOperationException("Unity would not read the picture");
                        t.wrapMode = TextureWrapMode.Clamp;
                        t.hideFlags = HideFlags.HideAndDontSave;
                        a.Texture = t;
                        if (t.width != item.width || t.height != item.height)
                            Plugin.L.LogWarning($"art: {a.Package}/{a.Item} is {t.width}x{t.height}, the game's is {item.width}x{item.height}");
                    }
                    if (a.Ours == null)
                    {
                        a.Ours = new NTexture(a.Texture);
                        try { a.Ours.destroyMethod = DestroyMethod.None; } catch (Exception) { }   // an Unload by the game leaves our picture alive
                    }
                    item.texture = a.Ours;
                    _swappedFgui++;
                    (fresh ??= new List<Fgui>()).Add(a);
                    Plugin.L.LogInfo($"art: {a.Package}/{a.Item} is English now");
                }
                catch (Exception e)
                {
                    a.Failed = true;
                    Plugin.L.LogWarning($"art: {a.Package}/{a.Item} stays as it was: {e.GetType().Name}: {e.Message}");
                }
            }
            if (fresh != null) Refresh(fresh);
        }

        /// <summary>Pictures already on screen keep the texture they were made with: hand them the new one.</summary>
        static void Refresh(List<Fgui> fresh)
        {
            var ends = new List<(string end, Fgui art)>();
            foreach (var a in fresh) ends.Add((a.Item, a));
            try { Visit(GRoot.inst, ends, 0); } catch { }
            foreach (var panel in UnityEngine.Object.FindObjectsOfType<UIPanel>())
            {
                try { if (panel != null && panel.ui != null) Visit(panel.ui, ends, 0); } catch { }
            }
        }

        static void Visit(GObject o, List<(string end, Fgui art)> ends, int depth)
        {
            if (o == null || depth > 24) return;
            var img = o.TryCast<GImage>();
            if (img != null)
            {
                var pi = img.packageItem;
                if (pi != null)
                    foreach (var (end, art) in ends)
                        if (pi.id == end && pi.owner != null && pi.owner.name == art.Package) { img.texture = art.Ours; break; }
                return;
            }
            var loader = o.TryCast<GLoader>();
            if (loader != null)
            {
                var url = loader.url;
                if (!string.IsNullOrEmpty(url))
                    foreach (var (end, art) in ends)
                        if (url.EndsWith(end, StringComparison.Ordinal)) { loader.url = null; loader.url = url; break; }
                return;
            }
            var c = o.TryCast<GComponent>();
            if (c == null) return;
            int n = c.numChildren;
            for (int i = 0; i < n; i++) Visit(c.GetChildAt(i), ends, depth + 1);
        }
    }
}
