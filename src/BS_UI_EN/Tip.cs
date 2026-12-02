using System;
using System.Collections.Generic;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// A round badge holds one character in the game (the first of a sect's name, of a kind of martial art). In
    /// English it holds the first three letters of the word, and the whole name is shown in a small box while
    /// the mouse is on the badge. A layout rule names the boxes: "words" gives the short form, "tips" the name.
    /// The boxes are found by looking where the mouse is each frame; the badges themselves take no clicks, so
    /// nothing of the game's own handling changes.
    /// </summary>
    internal static class Tip
    {
        sealed class Mark_ { public GTextField Box; public string Text; }

        static readonly Dictionary<IntPtr, Mark_> Marks = new Dictionary<IntPtr, Mark_>();
        static GComponent _tip;
        static GGraph _back;
        static GTextField _label;
        static IntPtr _over;
        static bool _on;
        /// <summary>False: no name is shown on hover (the mod menu's "Badge names on hover").</summary>
        internal static bool Hover = true;
        const int Size = 22;

        public static int Shown { get; private set; }
        internal static string Last = "";
        internal static int Count => Marks.Count;

        internal static void Begin(Plugin plugin)
        {
            plugin.AddComponent<TipTick>();
            _on = true;
        }

        /// <summary>This box shows a short form of <paramref name="name"/> from now on (null: no longer).</summary>
        internal static void Mark(GTextField box, string name)
        {
            if (!_on || box == null) return;
            if (name == null) { Marks.Remove(box.Pointer); return; }
            Marks[box.Pointer] = new Mark_ { Box = box, Text = name };
        }

        internal static bool Has(GTextField box) { return Marks.Count > 0 && Marks.ContainsKey(box.Pointer); }

        internal static void Flush()
        {
            if (Marks.Count == 0 || !Hover) { Hide(); return; }
            var root = GRoot.inst;
            var stage = Stage.inst;
            if (root == null || stage == null) return;
            var m = root.GlobalToLocal(stage.touchPosition);
            Mark_ hit = null;
            List<IntPtr> gone = null;
            foreach (var kv in Marks)
            {
                var b = kv.Value.Box;
                bool dead;
                try { dead = b == null || b.isDisposed; } catch { dead = true; }
                if (dead) { (gone ?? (gone = new List<IntPtr>())).Add(kv.Key); continue; }
                if (hit != null) continue;
                try
                {
                    if (!b.onStage || !b.visible || string.IsNullOrEmpty(b.text)) continue;
                    // The ring: the small component the text lies in (a tag of a detail panel), or the text box
                    // itself with a few px around it (a ring drawn beside the text in a list row).
                    GObject area = b; float pad = 4f;
                    var p = b.parent;
                    if (p != null && p.width <= 64f && p.height <= 64f) { area = p; pad = 0f; }
                    var a = area.LocalToRoot(new Vector2(-pad, -pad), root);
                    var c = area.LocalToRoot(new Vector2(area.width + pad, area.height + pad), root);
                    if (m.x < Math.Min(a.x, c.x) || m.x > Math.Max(a.x, c.x) || m.y < Math.Min(a.y, c.y) || m.y > Math.Max(a.y, c.y)) continue;
                    if (!Under(root, b)) continue;
                    hit = kv.Value;
                }
                catch (Exception) { }
            }
            if (gone != null) foreach (var g in gone) Marks.Remove(g);
            if (hit == null) { Hide(); return; }
            Show(root, hit, m);
        }

        /// <summary>False when another panel lies over the badge: what the mouse is on must be the badge's own
        /// panel (one of the components it lies in).</summary>
        static bool Under(GRoot root, GTextField b)
        {
            var t = root.touchTarget;
            if (t == null) return true;
            for (GObject o = b; o != null; o = o.parent) if (o.Pointer == t.Pointer) return true;
            return false;
        }

        static void Show(GRoot root, Mark_ hit, Vector2 m)
        {
            if (_tip == null || _tip.isDisposed)
            {
                _tip = new GComponent();
                _tip.touchable = false;
                _back = new GGraph();
                _tip.AddChild(_back);
                _label = new GTextField();
                _label.autoSize = AutoSizeType.Both;
                _label.singleLine = true;
                var fmt = _label.textFormat;
                fmt.size = Size;
                fmt.color = Color.white;
                fmt.font = Fonts.Alias;
                _label.textFormat = fmt;
                _tip.AddChild(_label);
                _over = IntPtr.Zero;
            }
            if (_over != hit.Box.Pointer || _label.text != hit.Text)
            {
                _over = hit.Box.Pointer;
                _label.text = hit.Text;
                float w = (float)Math.Ceiling(_label.width) + 24f, h = (float)Math.Ceiling(_label.height) + 10f;
                _back.SetSize(w, h);
                _back.DrawRect(w, h, 2, new Color(0.85f, 0.85f, 0.85f, 1f), new Color(0.05f, 0.05f, 0.05f, 0.96f));
                _label.SetXY(12f, 5f);
                _tip.SetSize(w, h);
                root.AddChild(_tip);                 // last child: above the panel the badge lies in
                Shown++;
                Last = hit.Text;
            }
            float x = m.x + 18f, y = m.y + 26f;
            if (x + _tip.width > root.width - 6f) x = m.x - 12f - _tip.width;
            if (y + _tip.height > root.height - 6f) y = m.y - 12f - _tip.height;
            _tip.SetXY((float)Math.Round(x), (float)Math.Round(y));
            _tip.visible = true;
        }

        static void Hide()
        {
            _over = IntPtr.Zero;
            if (_tip != null && !_tip.isDisposed && _tip.visible) _tip.visible = false;
        }
    }

    public class TipTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("badge-tips");
        public TipTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate()
        {
            long t = Perf.Start();
            if (!F.Ok) return; try { Tip.Flush(); } catch (Exception e) { Compat.Fail(F, e); }
            Perf.Stop(Perf.Tip, t);
        }
    }
}
