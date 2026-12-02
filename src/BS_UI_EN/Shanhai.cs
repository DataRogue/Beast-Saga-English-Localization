using System;
using System.Collections.Generic;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// The rows of an art with element lines, and the small panel a fight shows for an art (GitHub issue 42).
    ///
    /// An art with element lines (Seal Breaker: Burn, Acupoint Seal, Bleed ...) does not use the effect list of
    /// the other arts. Its panel shows two lists instead: ListShanhaidefault (rows of Common/SkillTextCopy2: Attack
    /// Power, "Can act again ...") and under it ListShanhai (rows of Common/ShanhaiText: up to five element
    /// pictures and beside them a list of lines, Common/ShanhaiListItemText). Both lists have a fixed place and
    /// height, drawn for two short Chinese rows and three one-line element rows; the lines start right of the
    /// room for five pictures although one shows; and the game gives an element row a height worked out for
    /// Chinese. In English the second or third plain row lay under the first element row, the lines broke after
    /// three words and the rows stood far apart.
    ///   - Rows(): in an element row the lines start right after the pictures that show and take the rest of
    ///     the row's width; the row is as high as its lines.
    ///   - Plain(): a plain row is as high as its text.
    ///   - DetailPanel puts the two lists one under the other, each as high as its rows, in the large panel.
    ///   - The small panel of a fight (Common/DetailKFSimplePanel, 350x350 in the game) had no room of its own
    ///     for more than a few short rows: the name, the ability bonus, the rows and the cooldown now stand one
    ///     under the other, and the panel is as high as what it holds. It grows upwards: its lower edge stays
    ///     where the game put it, above the row of arts.
    /// </summary>
    internal static class Shanhai
    {
        /// <summary>Element rows ride on the detail panels and the layout rules; they fail on their own.</summary>
        internal static readonly Feature F = Compat.Get("element-rows");

        const float IconGap = 8f;         // between the last picture of an element row and its lines
        const float TipTop = 58f;         // under the name of the small panel (a rule gives the name 4 to 58)
        const float TipLeft = 10f;
        const float TipFoot = 10f;
        const float TipLeast = 96f;
        const int TipFrames = 8;          // how long the small panel is looked at again after it was filled

        public static bool Changed;       // the last Rows() or Plain() moved something: the caller looks again next frame
        public static int Done { get; private set; }
        public static string Last = "";
        public static string Why = "";    // dev: the last thing moved or sized
        public static int Moves;
        static readonly HashSet<string> Said = new HashSet<string>();

        static bool Shown(GObject o) => o != null && o.visible && o.displayObject != null && o.displayObject.parent != null;

        static void XY(GObject o, float x, float y)
        {
            if (Math.Abs(o.x - x) <= 0.5f && Math.Abs(o.y - y) <= 0.5f) return;
            bool was = o._gearLocked;
            o._gearLocked = true;
            if (Plugin.DevCommandsOn.Value) Why = (o.name ?? "?") + " place " + o.x.ToString("0.#") + "," + o.y.ToString("0.#") + " to " + x.ToString("0.#") + "," + y.ToString("0.#");
            try { o.SetXY(x, y); } finally { o._gearLocked = was; }
            Changed = true;
        }

        static void Size(GObject o, float w, float h)
        {
            if (Math.Abs(o.width - w) <= 0.5f && Math.Abs(o.height - h) <= 0.5f) return;
            bool was = o._gearLocked;
            o._gearLocked = true;
            if (Plugin.DevCommandsOn.Value) Why = (o.name ?? "?") + " size " + o.width.ToString("0.#") + "x" + o.height.ToString("0.#") + " to " + w.ToString("0.#") + "x" + h.ToString("0.#");
            try { o.SetSize(w, h); } finally { o._gearLocked = was; }
            Changed = true; Moves++;
        }

        /// <summary>A text box gets another width: its lines break anew, so the line ends that were put in for the
        /// old width (Rewrap) are looked for again.</summary>
        static void Width(GTextField title, float w)
        {
            if (Math.Abs(title.width - w) <= 0.5f) return;
            Size(title, w, title.height);
            Rewrap.Again(title);
        }

        /// <summary>How high the rows of a list are together (its rows stand one under the other).</summary>
        static float Stack(GComponent list, int gap)
        {
            float h = 0f; int n = list.numChildren, seen = 0;
            for (int i = 0; i < n; i++)
            {
                var k = list.GetChildAt(i);
                if (k == null || !k.visible) continue;
                h += k.height; seen++;
            }
            return seen == 0 ? 0f : h + gap * (seen - 1);
        }

        /// <summary>A list of plain rows (Common/SkillTextCopy2): each row as high as its text. Returns the height of
        /// the rows together, in the list's own measure.</summary>
        internal static float Plain(GObject listObj)
        {
            var list = listObj == null ? null : listObj.TryCast<GList>();
            if (list == null) return 0f;
            int n = list.numChildren;
            for (int i = 0; i < n; i++)
            {
                var ko = list.GetChildAt(i);
                var row = ko == null ? null : ko.TryCast<GComponent>();
                if (row == null || !row.visible) continue;
                var to = row.GetChild("title");
                var title = to == null ? null : to.TryCast<GTextField>();
                if (title == null || !title.visible || string.IsNullOrEmpty(title.text)) continue;
                Width(title, row.width);
                Size(row, row.width, Mathf.Ceil(Math.Max(title.height, title._textField.textHeight + 4f)));
            }
            return Stack(list, list.lineGap);
        }

        /// <summary>A list of element rows (Common/ShanhaiText). Returns the height of the rows together, in the
        /// list's own measure.</summary>
        internal static float Rows(GObject listObj)
        {
            var list = listObj == null ? null : listObj.TryCast<GList>();
            if (list == null) return 0f;
            int n = list.numChildren;
            for (int i = 0; i < n; i++)
            {
                var ko = list.GetChildAt(i);
                var row = ko == null ? null : ko.TryCast<GComponent>();
                if (row == null || !row.visible) continue;
                var io = row.GetChild("List");
                var inner = io == null ? null : io.TryCast<GList>();
                if (inner == null) continue;
                float right = 0f; int icons = 0;
                for (int k = 1; k <= 5; k++)
                {
                    var ic = row.GetChild("icon" + k);
                    var ld = ic == null ? null : ic.TryCast<GLoader>();
                    if (ld == null || !ic.visible || string.IsNullOrEmpty(ld.url)) continue;
                    right = Math.Max(right, ic.x + ic.width); icons++;
                }
                float x = icons == 0 ? 0f : right + IconGap, w = row.width - x;
                XY(inner, x, inner.y);
                int m = inner.numChildren;
                for (int j = 0; j < m; j++)
                {
                    var lo = inner.GetChildAt(j);
                    var line = lo == null ? null : lo.TryCast<GComponent>();
                    if (line == null || !line.visible) continue;
                    var to = line.GetChild("title");
                    var title = to == null ? null : to.TryCast<GTextField>();
                    if (title == null) continue;
                    Width(title, w);
                    Size(line, w, Mathf.Ceil(Math.Max(title.height, title._textField.textHeight + 4f)));
                }
                float h = Math.Max(34f, Stack(inner, inner.lineGap));
                Size(inner, w, h);
                Size(row, row.width, h);
            }
            Virtual(list);
            return Stack(list, list.lineGap);
        }

        /// <summary>The list a fight shows to choose from is a virtual list: it places its rows by the heights it
        /// noted when the game filled them (for the game's letters and width), not by what they are now, which
        /// left rows of one height unevenly apart. The noted heights are set right, the rows stand one under the
        /// other, and the scroll area is told how high they are together.</summary>
        static void Virtual(GList list)
        {
            if (!list.isVirtual) return;
            var items = list._virtualItems;
            if (items == null) return;
            int gap = list.lineGap, n = items.Count;
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                var ii = items[i];
                if (ii == null) continue;
                var o = ii.obj;
                if (o != null && !o.isDisposed && o.parent != null && o.parent.Pointer == list.Pointer)
                {
                    if (Math.Abs(ii.size.y - o.height) > 0.5f) { ii.size = new Vector2(o.width, o.height); Changed = true; }
                    XY(o, o.x, y);
                }
                y += ii.size.y + gap;
            }
            if (n > 0) y -= gap;
            var sp = list.scrollPane;
            if (sp != null && Math.Abs(sp.contentHeight - y) > 0.5f) { sp.SetContentSize(sp.contentWidth, y); Changed = true; }
        }

        // ---- the small panel of a fight ----

        sealed class Tip
        {
            public GComponent Base, Panel;
            public float BaseH, PanelH, BgH;      // as the game made them
            public float Off, LeftY;              // how far I lifted the panel, and where that left it
            public int Frames;
        }
        static readonly Dictionary<IntPtr, Tip> Tips = new Dictionary<IntPtr, Tip>();
        static readonly List<Tip> Due = new List<Tip>();

        /// <summary>A value went into a text box of a Common/DetailKFSimpleBase: it shows another art.</summary>
        internal static void TipVar(GComponent b)
        {
            try
            {
                if (!Tips.TryGetValue(b.Pointer, out var t))
                {
                    if (Tips.Count > 16) Prune();
                    t = new Tip { Base = b, BaseH = b.height };
                    var p = b.parent;
                    if (p != null && p.packageItem != null && p.packageItem.name == "DetailKFSimplePanel")
                    {
                        t.Panel = p; t.PanelH = p.height;
                        var bg = p.GetChild("BGroundaotu");
                        if (bg != null) t.BgH = bg.height;
                    }
                    Tips[b.Pointer] = t;
                }
                if (t.Frames <= 0) Due.Add(t);
                t.Frames = TipFrames;
            }
            catch (Exception e) { Once(e); }
        }

        // ---- element rows anywhere else (the list a fight shows to choose a Seal Breaker from, a Shanhai record
        //      in the item panel): the rows are arranged, the list keeps the place and height the game gave it ----

        sealed class Rows_ { public GObject List; public int Frames; }
        static readonly Dictionary<IntPtr, Rows_> Lists = new Dictionary<IntPtr, Rows_>();
        static readonly List<IntPtr> Gone = new List<IntPtr>();

        /// <summary>A line of an element row got its text (the rule "arrange": "shanhai-rows" on its title).</summary>
        internal static void RowsDue(GTextField title)
        {
            if (!F.Ok) return;
            try
            {
                var line = title.parent;
                var inner = line == null ? null : line.parent;
                var row = inner == null ? null : inner.parent;
                var list = row == null ? null : row.parent;
                if (list == null) return;
                var holder = list.parent;
                var pi = holder == null ? null : holder.packageItem;
                // the large panel of an art and the small one of a fight arrange their rows with the rest of the panel
                if (pi != null && (pi.name == "DetailKFBase" || pi.name == "DetailKFSimpleBase")) return;
                if (!Lists.TryGetValue(list.Pointer, out var r)) Lists[list.Pointer] = r = new Rows_ { List = list };
                r.Frames = TipFrames;
            }
            catch (Exception e) { Once(e); }
        }

        static void FlushRows()
        {
            foreach (var kv in Lists)
            {
                var r = kv.Value;
                try
                {
                    if (r.List == null || r.List.isDisposed || r.Frames <= 0) { Gone.Add(kv.Key); continue; }
                    bool was = Changed; Changed = false;
                    Rows(r.List);
                    r.Frames--;
                    if (Changed) { Done++; if (r.Frames < 3) r.Frames = 3; Last = "element rows arranged in " + Hooks.PathOf(r.List); }
                    Changed |= was;
                }
                catch (Exception e) { Gone.Add(kv.Key); Once(e); }
            }
            if (Gone.Count == 0) return;
            foreach (var g in Gone) Lists.Remove(g);
            Gone.Clear();
        }

        internal static void Flush()
        {
            if (Lists.Count > 0) FlushRows();
            if (Due.Count == 0) return;
            for (int i = Due.Count - 1; i >= 0; i--)
            {
                var t = Due[i];
                try
                {
                    if (t.Base == null || t.Base.isDisposed) t.Frames = 0;
                    else { TipLayout(t); t.Frames--; }
                }
                catch (Exception e) { t.Frames = 0; Once(e); }
                if (t.Frames <= 0) Due.RemoveAt(i);
            }
        }

        // The game draws the effect list and the element rows of the small panel at 0.8 (rows of 415 px in a panel
        // of 350) and the plain rows of an art with element lines at their full size: 22 px beside 17.6. The plain
        // rows are drawn at the scale of the others, as wide on the screen as the game made them.
        static float Under(GObject list, float y, bool element, float scale)
        {
            if (!Shown(list)) return y;
            float w = list.width;
            if (Math.Abs(list.scaleY - scale) > 0.001f && list.scaleY > 0.01f)
            {
                w = Mathf.Round(list.width * list.scaleX / scale);
                list.SetScale(scale, scale);
                Changed = true;
            }
            float h = element ? Rows(list) : Plain(list);
            XY(list, 12f, y);
            Size(list, w, h + 2f);
            return y + (h + 2f) * scale + 2f;
        }

        static void TipLayout(Tip t)
        {
            var b = t.Base;
            bool was = Changed; Changed = false;
            float y = TipTop;
            var t3 = b.GetChild("Txt_3");
            if (Shown(t3))
            {
                XY(t3, TipLeft, y);
                var tf = t3.TryCast<GTextField>();
                y += (tf == null ? t3.height : Mathf.Ceil(Math.Max(t3.height, tf._textField.textHeight + 4f))) + 2f;
            }
            // the effect rows of an ordinary art keep the height the game gives them (they follow their text)
            var plain = b.GetChild("List");
            if (Shown(plain))
            {
                var pl = plain.TryCast<GList>();
                float sy = plain.scaleY > 0.01f ? plain.scaleY : 1f;
                float h = pl == null ? plain.height : Stack(pl, pl.lineGap);
                XY(plain, 12f, y);
                Size(plain, plain.width, h + 2f);
                y += (h + 2f) * sy + 2f;
            }
            float scale = plain != null && plain.scaleY > 0.01f ? plain.scaleY : 0.8f;
            y = Under(b.GetChild("ListShanhaidefault"), y, false, scale);
            y = Under(b.GetChild("ListShanhai"), y, true, scale);
            var cool = b.GetChild("Txt_cool");
            if (Shown(cool)) { XY(cool, cool.x, y); y += cool.height; }
            // the two round badges stood 1 px from the panel's edge, and "None" reaches past its ring
            GObject kft = b.GetChild("KFT"), kfs = b.GetChild("KFS");
            if (kft != null && kfs != null) { XY(kfs, 302f, kfs.y); XY(kft, 258f, kft.y); }
            float want = Mathf.Ceil(Math.Max(TipLeast, y + TipFoot));
            Size(b, b.width, want);
            var p = t.Panel;
            if (p != null)
            {
                // back to where the game put it, unless the game has placed it anew since
                if (t.Off != 0f && Math.Abs(p.y - t.LeftY) < 0.5f) p.SetXY(p.x, p.y - t.Off);
                t.Off = 0f;
                float px = p.x, py = p.y;
                if (Math.Abs(p.height - want) > 0.5f) { p.SetSize(p.width, want); p.SetXY(px, py); Changed = true; }
                var bg = p.GetChild("BGroundaotu");
                if (bg != null) Size(bg, bg.width, t.BgH + (want - t.PanelH));
                XY(b, 0f, 0f);
                // the lower edge stays: a box is scaled about its pivot, and placed by it when the pivot is its anchor
                float s = p.scaleY > 0.01f ? p.scaleY : 1f, pv = p.pivotY;
                float lift = (want - t.PanelH) * (p.pivotAsAnchor ? (1f - pv) * s : pv + s - pv * s);
                if (Math.Abs(lift) > 0.01f) { p.SetXY(p.x, p.y - lift); t.Off = -lift; t.LeftY = p.y; }
            }
            if (Changed) { Done++; if (t.Frames < 3) t.Frames = 3; }
            Last = $"small panel {want:0} high (the game: {t.PanelH:0}), lifted {-t.Off:0}, changed {Changed}";
            Changed |= was;
        }

        static void Prune()
        {
            var dead = new List<IntPtr>();
            foreach (var kv in Tips)
            {
                bool gone;
                try { gone = kv.Value.Base == null || kv.Value.Base.isDisposed; } catch { gone = true; }
                if (gone) dead.Add(kv.Key);
            }
            foreach (var k in dead) Tips.Remove(k);
        }

        internal static string Sizes() => "moves " + Moves + ", last " + Why + "; shanhai tips " + Tips.Count + " due " + Due.Count + " lists " + Lists.Count;

        static void Once(Exception e)
        {
            var root = e.InnerException ?? e;
            if (Said.Add(root.GetType().Name + root.Message)) Plugin.L.LogWarning("shanhai: " + root.GetType().Name + ": " + root.Message);
            Compat.Fail(F, e);
        }
    }
}
