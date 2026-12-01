using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using FairyGUI;

namespace BeastSagaEN
{
    /// <summary>
    /// logs/overflow.tsv: every text on screen that does not fit where the game put it, measured by the
    /// game's own text engine, once per box and text. The screens were laid out for two to four Chinese
    /// characters; this is the list of the places where the English is cut, pressed small, sticks out of
    /// its button or lies over its neighbour. A look at the screen every two seconds while the log is on.
    ///   CUT      a box of fixed size, the text is wider or higher than the box
    ///   SMALL    a shrinking box, the text is drawn at under 80% of its size
    ///   OUT      the text of a button or label reaches beyond the button
    ///   OVER     two texts of one panel lie over each other
    ///   GROW     a box of fixed size holds a name and a small number ("Lockpicking 1") and would cut the
    ///            number once it has three digits (GitHub issue 26: Lockpicking 25 showed as Lockpicking 2)
    ///   UNDER    a text lies under a small control of the same panel: a button, or a control that is hidden
    ///            now and shows in another state of the page (GitHub issue 37: the plus buttons of the attributes
    ///            are hidden until there is a point to spend, and a layout rule had moved the numbers to their place)
    /// </summary>
    internal static class Overflow
    {
        static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        static readonly Regex GrowRx = new Regex(@"^[^\d\n]+[ :](\d{1,2})$", RegexOptions.Compiled);
        const float DigitWidth = 0.56f; // of the text size, measured with the game's font (Lockpicking 1 and 100 at 18 px: 105 and 125)
        static StreamWriter _w;
        static int _frame;
        static bool _failed;
        public static int Found { get; private set; }
        public static readonly List<string> Last = new List<string>();

        public static void Tick()
        {
            // A walk over every text of every panel, hidden ones too, every two seconds: a check for making the mod,
            // not for play (it ran for every player before 0.1.4 and cost a hitch each time). Only with Dev.Commands on.
            if (_failed || !Plugin.LogOverflow.Value || !Plugin.DevCommandsOn.Value || ++_frame % 120 != 0) return;
            try { Scan(); }
            catch (Exception e) { _failed = true; Plugin.L.LogWarning("overflow log switched off: " + e.Message); }
        }

        // all: also what is hidden now (a closed drop-down, a panel of another tab). Its texts are set and will
        // show as they are, so they are measured too; only two texts over each other are judged on what shows.
        internal static void Walk(GObject o, List<GObject> hits, int depth, bool all = false)
        {
            if (o == null || depth > 16) return;
            if (!all && (!o.visible || o.alpha <= 0.01f)) return;
            hits.Add(o);
            var c = o.TryCast<GComponent>();
            if (c == null) return;
            int n = c.numChildren;
            for (int i = 0; i < n; i++) Walk(c.GetChildAt(i), hits, depth + 1, all);
        }

        internal static List<GObject> OnScreen(bool all = false)
        {
            var hits = new List<GObject>();
            Walk(GRoot.inst, hits, 0, all);
            foreach (var panel in UnityEngine.Object.FindObjectsOfType<UIPanel>())
                if (panel != null) Walk(panel.ui, hits, 0, all);
            return hits;
        }

        static bool Shows(GObject o)
        {
            for (int i = 0; o != null && i < 20; i++, o = o.parent) if (!o.visible || o.alpha <= 0.01f) return false;
            return true;
        }

        sealed class Box { public GTextField T; public float X, Y, W, H; public string Text; }

        public static int Scan()
        {
            int before = Found;
            var byParent = new Dictionary<IntPtr, List<Box>>();
            foreach (var o in OnScreen(true))
            {
                var t = o.TryCast<GTextField>();
                if (t == null || o.TryCast<GTextInput>() != null) continue;
                string text = t.text;
                if (string.IsNullOrWhiteSpace(text)) continue;
                var tf = t._textField;
                var parent = t.parent;
                if (tf == null || parent == null) continue;
                bool shows = Shows(t);
                // what is hidden and still Chinese is a designer's placeholder, not a text of ours
                if (!shows && TextStore.HasHan(text)) continue;
                float tw = tf.textWidth, th = tf.textHeight, w = t.width, h = t.height;
                int size = t.textFormat.size;
                var auto = t.autoSize;
                string kind = null;
                float left = t.pivotAsAnchor ? t.x - t.pivotX * w : t.x;
                if (auto == AutoSizeType.None && (tw > w + 3f || th > h + Math.Max(4f, size * 0.4f))) kind = "CUT";
                else if (auto == AutoSizeType.Shrink && tf._fontSizeScale > 0f && tf._fontSizeScale < 0.8f) kind = "SMALL";
                else if ((parent.TryCast<GButton>() != null || parent.TryCast<GLabel>() != null) && parent.width > 8f
                    && (left < -4f || left + w > parent.width + 4f) && (auto == AutoSizeType.Both || auto == AutoSizeType.Height)) kind = "OUT";
                if (kind == null && auto == AutoSizeType.None)
                {
                    var gm = GrowRx.Match(text);
                    if (gm.Success && tw + (3 - gm.Groups[1].Length) * DigitWidth * size > w + 3f)
                        Note(shows ? "GROW" : "GROW (hidden)", t, text, $"size {size} box {w:0}x{h:0} text {tw:0} now, {tw + (3 - gm.Groups[1].Length) * DigitWidth * size:0} with three digits");
                }
                if (kind != null) Note(shows ? kind : kind + " (hidden)", t, text, $"size {size} scale {tf._fontSizeScale:0.00} box {w:0}x{h:0} text {tw:0}x{th:0} in {parent.width:0}x{parent.height:0} at {t.x:0},{t.y:0} {auto}");
                // the drawn text, not the box: a box of fixed size is often wider than its text
                float dw = Math.Min(tw, auto == AutoSizeType.None || auto == AutoSizeType.Shrink ? w : tw), dh = Math.Min(th, Math.Max(h, size));
                if (!shows || dw < 4f || dh < 4f) continue;
                var dobj = t.displayObject;
                if (dobj == null || dobj.parent == null) continue;
                float dx = t.x, dy = t.y;
                if (auto == AutoSizeType.None || auto == AutoSizeType.Shrink)
                {
                    var al = t.align;
                    if (al == AlignType.Center) dx += (w - dw) / 2f; else if (al == AlignType.Right) dx += w - dw;
                    var va = t.verticalAlign;
                    if (va == VertAlignType.Middle) dy += (h - dh) / 2f; else if (va == VertAlignType.Bottom) dy += h - dh;
                }
                if (t.pivotAsAnchor) { dx -= t.pivotX * w; dy -= t.pivotY * h; }
                if (!byParent.TryGetValue(parent.Pointer, out var list)) byParent[parent.Pointer] = list = new List<Box>();
                list.Add(new Box { T = t, X = dx, Y = dy, W = dw, H = dh, Text = text });
                int kids = parent.numChildren;
                if (kids > 80) continue;
                for (int i = 0; i < kids; i++)
                {
                    var s = parent.GetChildAt(i);
                    if (s == null || s.Pointer == t.Pointer || s.TryCast<GTextField>() != null) continue;
                    float sw = s.width * Math.Abs(s.scaleX), sh = s.height * Math.Abs(s.scaleY);
                    if (sw < 6f || sh < 6f || sw > 120f || sh > 120f) continue;
                    var sd = s.displayObject;
                    bool hidden = !s.visible || s.alpha <= 0.01f || sd == null || sd.parent == null;
                    if (!hidden && s.TryCast<GButton>() == null) continue;
                    float sx = s.pivotAsAnchor ? s.x - s.pivotX * sw : s.x, sy = s.pivotAsAnchor ? s.y - s.pivotY * sh : s.y;
                    float ox = Math.Min(dx + dw, sx + sw) - Math.Max(dx, sx);
                    float oy = Math.Min(dy + dh, sy + sh) - Math.Max(dy, sy);
                    if (ox < 6f || oy < Math.Max(6f, 0.35f * dh)) continue;
                    // what covers the whole text is its background or the zone that takes the pointer, not a neighbour
                    if (ox * oy > 0.9f * dw * dh) continue;
                    Note(hidden ? "UNDER (hidden control)" : "UNDER", t, text, $"{ox:0}x{oy:0} px under {s.name} at {sx:0},{sy:0} {sw:0}x{sh:0} | text at {dx:0},{dy:0} {dw:0}x{dh:0}");
                }
            }
            foreach (var list in byParent.Values)
            {
                if (list.Count < 2 || list.Count > 60) continue;
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        Box a = list[i], b = list[j];
                        float ox = Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X);
                        float oy = Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y);
                        if (ox < 8f || oy < Math.Max(8f, 0.35f * Math.Min(a.H, b.H))) continue;
                        Note("OVER", a.T, a.Text, $"{ox:0}x{oy:0} px over {b.T.name}: {b.Text.Replace("\n", " ")} | {a.X:0},{a.Y:0} {a.W:0}x{a.H:0} and {b.X:0},{b.Y:0} {b.W:0}x{b.H:0}");
                    }
            }
            return Found - before;
        }

        static void Note(string kind, GTextField t, string text, string detail)
        {
            string path = Hooks.PathOf(t);
            if (!Seen.Add(kind + "\u0001" + path + "\u0001" + text)) return;
            Found++;
            string line = kind + "\t" + path + "\t" + text.Replace("\\", "\\\\").Replace("\t", " ").Replace("\r", "").Replace("\n", "\\n") + "\t" + detail;
            if (Last.Count >= 40) Last.RemoveAt(0);
            Last.Add(line);
            if (_w == null)
            {
                _w = new StreamWriter(Path.Combine(Plugin.Dir, "logs", "overflow.tsv"), false, new UTF8Encoding(false)) { AutoFlush = true };
                _w.WriteLine("kind\tpath\ttext\tmeasure");
            }
            _w.WriteLine(line);
        }
    }
}
