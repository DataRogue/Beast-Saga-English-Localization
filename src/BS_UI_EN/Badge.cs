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
        sealed class Icon_ { public GTextField Box; public GLoader Pic; public float Size; public string Name; }

        static readonly Dictionary<IntPtr, Icon_> Icons = new Dictionary<IntPtr, Icon_>();
        static readonly Dictionary<string, NTexture> Textures = new Dictionary<string, NTexture>(StringComparer.Ordinal);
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

        static NTexture Texture(string name)
        {
            if (Textures.TryGetValue(name, out var t)) return t;
            t = null;
            try
            {
                var f = Path.Combine(_dir, name + ".png");
                if (File.Exists(f))
                {
                    // With smaller copies of itself: the same picture is drawn from 17 to 36 px.
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)File.ReadAllBytes(f), true))
                        throw new InvalidOperationException("Unity would not read the picture");
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Trilinear;
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    t = new NTexture(tex);
                }
                else Plugin.L.LogWarning($"badge: no picture {name}.png, the badge keeps its letters");
            }
            catch (Exception e) { Plugin.L.LogWarning($"badge: {name} keeps its letters: {e.GetType().Name}: {e.Message}"); }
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
                if (ic.Name != name) { ic.Pic.texture = tex; ic.Name = name; }
                ic.Size = size;
                Place(ic);
                Last = name;
                return true;
            }
            catch (Exception e) { Plugin.L.LogWarning($"badge: {name}: {e.GetType().Name}: {e.Message}"); return false; }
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
                try { if (ic.Box.onStage) Place(ic); } catch (Exception) { }
            }
            if (gone != null) foreach (var g in gone) Icons.Remove(g);
        }
    }

    public class BadgeTick : MonoBehaviour
    {
        public BadgeTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate()
        {
            try { Badge.Flush(); } catch (Exception) { }
        }
    }
}
