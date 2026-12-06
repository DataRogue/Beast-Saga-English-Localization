using System;
using System.Collections.Generic;
using System.IO;
using FairyGUI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// A round badge (the sect, the kind of art, the element of a martial art) shows a small picture in its own
    /// colour instead of letters: art/badges/&lt;name&gt;.png, named by a layout rule ("icons": the text on its way
    /// in and the picture for it, "iconSize": its side in the badge's own measure). The text box keeps its short
    /// word but is not drawn, so the hover name (Tip) and everything that reads the box work as before. A badge
    /// whose picture is missing keeps its letters.
    /// </summary>
    internal static class Badge
    {
        sealed class Icon_ { public GTextField Box; public GLoader Pic; public float Size; public string Name; public NTexture Tex; public int Gen; }

        static readonly Dictionary<IntPtr, Icon_> Icons = new Dictionary<IntPtr, Icon_>();
        static readonly Dictionary<string, NTexture> Textures = new Dictionary<string, NTexture>(StringComparer.Ordinal);
        static readonly Dictionary<string, Texture2D> Natives = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        /// <summary>Counts up when every picture gets a new wrapper (Renew): a badge with an older one takes the new.</summary>
        static int _gen;
        static string _dir;
        static bool _on;
        /// <summary>False: the letters are drawn and the pictures stay hidden (the mod menu's "Badge icons").</summary>
        internal static bool Show = true;

        internal static int Count => Icons.Count;
        internal static int Files { get; private set; }
        internal static string Last = "";

        internal static void Begin(Plugin plugin, string dir)
        {
            if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("no art/badges folder, the badges keep their letters");
            Files = Directory.GetFiles(dir, "*.png").Length;
            if (Files == 0) throw new FileNotFoundException("art/badges holds no pictures, the badges keep their letters");
            _dir = dir;
            plugin.AddComponent<BadgeTick>();
            _on = true;
            Compat.Note($"badges: {Files} pictures");
        }

        internal static bool Has(GTextField box) { return Icons.Count > 0 && box != null && Icons.ContainsKey(box.Pointer); }

        /// <summary>Times a picture was made again because the game had disposed of it.</summary>
        internal static int Rebuilt { get; private set; }
        /// <summary>Dev: until this time nothing is made again, so the broken state can be looked at ("texkill hold").</summary>
        internal static float HoldUntil;
        internal static bool Holding => Time.realtimeSinceStartup < HoldUntil;

        /// <summary>A picture of the mod that has to be made again before it is drawn. The game disposes of textures
        /// it finds in panels it closes, ours among them: a disposed NTexture has no Unity texture any more and
        /// FairyGUI draws its place as a pink square (GitHub issues 17 and 18). It also destroys the materials
        /// FairyGUI made for a picture when it unloads a map: FairyGUI then fails on the picture in its drawing
        /// pass, and everything drawn after it in that pass stays away (GitHub issue 48, the map page without
        /// its frame). So a picture counts as dead when its texture, its shader or one of its materials is gone.</summary>
        internal static bool Dead(NTexture t) => Pictures.Broken(t);

        static NTexture Texture(string name)
        {
            if (Textures.TryGetValue(name, out var t))
            {
                if (t == null || !Dead(t) || Holding) return t;
                Textures.Remove(name);                         // disposed by the game: make it again below
                Rebuilt++;
                Plugin.L.LogWarning($"badge: the game disposed of {name}; made again ({Rebuilt})");
            }
            t = null;
            try
            {
                var f = Path.Combine(_dir, name + ".png");
                Natives.TryGetValue(name, out var tex);
                bool alive = false;
                try { alive = tex != null && tex.m_CachedPtr != IntPtr.Zero; } catch { }
                if (!alive && File.Exists(f))
                {
                    // With smaller copies of itself: the same picture is drawn from 17 to 36 px.
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)File.ReadAllBytes(f), true))
                        throw new InvalidOperationException("Unity would not read the picture");
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Trilinear;
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    Natives[name] = tex;
                    alive = true;
                }
                if (alive)
                {
                    t = new NTexture(tex);
                    try { t.destroyMethod = DestroyMethod.None; } catch (Exception) { }   // an Unload by the game leaves our picture alive
                }
                else Plugin.L.LogWarning($"badge: no picture {name}.png, the badge keeps its letters");
            }
            catch (Exception e) { Plugin.L.LogWarning($"badge: {name} keeps its letters: {e.GetType().Name}: {e.Message}"); Compat.Fail("badge-icons", e); }
            Textures[name] = t;
            return t;
        }

        /// <summary>This box shows the picture <paramref name="name"/> from now on. False: it keeps its letters.</summary>
        internal static bool Set(GTextField box, string name, float size)
        {
            if (!_on || box == null || string.IsNullOrEmpty(name)) return false;
            try
            {
                var tex = Texture(name);
                var parent = box.parent;
                if (tex == null || parent == null) { Clear(box); return false; }
                if (!Icons.TryGetValue(box.Pointer, out var ic) || ic.Pic == null || ic.Pic.isDisposed || ic.Pic.parent == null)
                {
                    var pic = new GLoader();
                    pic.name = "bs_badge";
                    pic.touchable = false;
                    pic.fill = FillType.Scale;
                    pic.align = AlignType.Center;
                    pic.verticalAlign = VertAlignType.Middle;
                    parent.AddChild(pic);                       // last child: no place the game counts on changes
                    ic = new Icon_ { Box = box, Pic = pic };
                    Icons[box.Pointer] = ic;
                }
                if (ic.Name != name || ic.Tex == null || ic.Tex.Pointer != tex.Pointer) { ic.Pic.texture = tex; ic.Name = name; ic.Tex = tex; ic.Gen = _gen; }
                ic.Size = size;
                Place(ic);
                Last = name;
                return true;
            }
            catch (Exception e) { Plugin.L.LogWarning($"badge: {name}: {e.GetType().Name}: {e.Message}"); Compat.Fail("badge-icons", e); return false; }
        }

        internal static void Clear(GTextField box)
        {
            if (box == null || !Icons.TryGetValue(box.Pointer, out var ic)) return;
            Icons.Remove(box.Pointer);
            try
            {
                if (ic.Pic != null && !ic.Pic.isDisposed) ic.Pic.Dispose();
                if (!box.isDisposed && box.alpha < 0.5f) box.alpha = 1f;
            }
            catch (Exception) { }
        }

        /// <summary>The picture in the middle of the ring: the small component the text lies in (a tag of a detail
        /// panel), or the text box itself (a ring drawn behind the text in a list row).</summary>
        static void Place(Icon_ ic)
        {
            var b = ic.Box; var pic = ic.Pic; var p = b.parent;
            if (p == null) return;
            bool ring = p.width <= 64f && p.height <= 64f;
            float cx = ring ? p.width * 0.5f : b.x + b.width * 0.5f;
            float cy = ring ? p.height * 0.5f : b.y + b.height * 0.5f;
            float s = ic.Size > 0.5f ? ic.Size : (ring ? Math.Min(p.width, p.height) * 0.7f : 28f);
            if (Math.Abs(pic.width - s) > 0.1f || Math.Abs(pic.height - s) > 0.1f) pic.SetSize(s, s);
            float x = (float)Math.Round(cx - s * 0.5f), y = (float)Math.Round(cy - s * 0.5f);
            if (Math.Abs(pic.x - x) > 0.1f || Math.Abs(pic.y - y) > 0.1f) pic.SetXY(x, y);
            if (!Show)
            {
                if (pic.visible) pic.visible = false;
                if (b.alpha < 0.5f) b.alpha = 1f;
                return;
            }
            bool show = b.visible && !string.IsNullOrEmpty(b.text);
            if (pic.visible != show) pic.visible = show;
            if (b.alpha > 0.01f) b.alpha = 0f;                 // the letters stay in the box and are not drawn
        }

        /// <summary>Each frame: a badge the game moved, hid or showed again takes its picture along.</summary>
        internal static void Flush()
        {
            if (Icons.Count == 0) return;
            List<IntPtr> gone = null;
            foreach (var kv in Icons)
            {
                var ic = kv.Value;
                bool dead;
                try { dead = ic.Box == null || ic.Box.isDisposed || ic.Pic == null || ic.Pic.isDisposed; } catch { dead = true; }
                if (dead) { (gone ?? (gone = new List<IntPtr>())).Add(kv.Key); continue; }
                try
                {
                    // Off the stage while its panel is still there: the game took the badge's text out of the
                    // picture (an emptied slot, GitHub issue 22). Our picture is a child of its own and goes with it.
                    if (!ic.Box.onStage) { if (ic.Pic.visible) ic.Pic.visible = false; continue; }
                    // the picture this badge shows was disposed of by the game: hand it a fresh one
                    if (ic.Name != null && !Holding && (ic.Gen != _gen || Dead(ic.Tex)))
                    {
                        var fresh = Texture(ic.Name);
                        if (fresh != null) { ic.Pic.texture = fresh; ic.Tex = fresh; }
                        ic.Gen = _gen;
                    }
                    Place(ic);
                }
                catch (Exception) { }
            }
            if (gone != null) foreach (var g in gone) Icons.Remove(g);
        }

        /// <summary>
        /// The game unloaded or loaded a scene or an asset bundle: every badge picture gets a new FairyGUI wrapper
        /// (and with it new materials) round the Unity picture it already has. What the game throws away at such a
        /// moment (shaders, materials, textures it finds in its panels) cannot leave a badge broken then.
        /// </summary>
        /// <summary>The same, for broken pictures only: the game threw away the texture, the shader or a material of one.</summary>
        internal static void Check()
        {
            if (Textures.Count == 0) return;
            List<string> broken = null;
            foreach (var kv in Textures) if (kv.Value != null && Pictures.Broken(kv.Value)) (broken ??= new List<string>()).Add(kv.Key);
            if (broken == null) return;
            foreach (var k in broken) { Pictures.Free(Textures[k]); Textures.Remove(k); }
            _gen++;
        }

        internal static void Renew()
        {
            if (Textures.Count == 0) return;
            Textures.Clear();
            _gen++;
        }

        /// <summary>Dev: dispose of every badge picture the way the game does when it closes a panel.</summary>
        internal static string Kill(bool native = false)
        {
            int n = 0;
            foreach (var t in new List<NTexture>(Textures.Values))
            {
                if (t == null) continue;
                try { if (native) UnityEngine.Object.Destroy(t.nativeTexture); else t.Dispose(); n++; } catch (Exception) { }
            }
            return n + " badge pictures disposed of; made again so far: " + Rebuilt;
        }
    }

    public class BadgeTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("badge-icons");
        public BadgeTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate()
        {
            long t = Perf.Start();
            if (!F.Ok) return; try { Badge.Flush(); } catch (Exception e) { Compat.Fail(F, e); }
            Perf.Stop(Perf.Badge, t);
        }
    }
}
