using System;
using FairyGUI;

namespace BeastSagaEN
{
    /// <summary>
    /// Arrangements too particular for a rule's fields. A layout rule names one with "arrange"; it runs on the
    /// frames after the rule's text went in, when the panel around it is complete.
    ///
    ///   "kungfu-rows" (GitHub issue 2). On the martial arts page the three rows of slots (Martial Arts, Grand
    ///   Circulation, Minor Circulation) carry their name on an upright plaque left of the row, a picture made
    ///   for two Chinese characters one above the other; the English on it read from top to bottom. The plaque
    ///   is turned to lie flat (the same picture, a quarter turn) and sits as a tab on the upper left corner of
    ///   the row's frame. Each row is 31 px higher for it, so the rows below move down; the panel has the room.
    ///   The rule is on the label of the internal skill's row, the one text of that panel that is always set.
    ///
    ///   "filter-drop". The filters above the list of martial arts (Sect, Quality, Slot, Five Elements, Martial
    ///   Arts) each open a narrow drop-down made for words of two to four Chinese characters: its rows are 94 to
    ///   132 px wide and "Fist Technique" was cut to "Fist Tec". A drop-down becomes as wide as its longest word
    ///   needs, and stays in the middle under its button. The rule is on the title of a row.
    /// </summary>
    internal static class Arrange
    {
        public static int Done { get; private set; }
        public static string Last = "";
        static string What = "";

        public static void Run(string what, GTextField box)
        {
            try
            {
                if (what == "filter-drop")
                {
                    // box: the title of a row; row, list, drop-down panel above it
                    var item = box.parent;
                    var list = item == null ? null : item.parent;
                    var drop = list == null ? null : list.parent;
                    if (drop == null) return;
                    if (!Drops.ContainsKey(drop.Pointer)) Drops[drop.Pointer] = new Drop { Panel = drop, PanelW = drop.width, PanelX = drop.x, ListW = list.width };
                    FilterDrop(Drops[drop.Pointer]);
                    return;
                }
                if (what != "kungfu-rows") return;
                // box: the label of the internal skill's row; above that row the panel with the three rows.
                var panel = box.parent == null ? null : box.parent.parent;
                if (panel == null) return;
                Watched[panel.Pointer] = panel;
                KungFuRows(panel);
            }
            catch (Exception e) { Last = what + " failed: " + e.GetType().Name + ": " + e.Message; }
        }

        // The game puts the rows back to their designed size whenever it fills the page again (the panel's
        // controller), any number of frames after the label was set. So a panel once arranged is looked at at the
        // end of every frame while it lives: a few comparisons when nothing moved.
        static readonly System.Collections.Generic.Dictionary<IntPtr, GComponent> Watched = new System.Collections.Generic.Dictionary<IntPtr, GComponent>();
        static readonly System.Collections.Generic.List<IntPtr> Gone = new System.Collections.Generic.List<IntPtr>();

        sealed class Drop { public GComponent Panel; public float PanelW, PanelX, ListW; public System.Collections.Generic.Dictionary<IntPtr, float> Sides = new System.Collections.Generic.Dictionary<IntPtr, float>(); }
        static readonly System.Collections.Generic.Dictionary<IntPtr, Drop> Drops = new System.Collections.Generic.Dictionary<IntPtr, Drop>();
        public static int Dropped { get; private set; }
        public static string DropLast = "";

        // A row of <KungFu/MBtnFilter> as designed (100 wide): title 5,0 64 wide; its backing n10 5,8 64 wide; the
        // tick n5 at 72; the line n4 4,40 92 wide. So a row is its title and 36 px, the panel its row and 6 px.
        static void FilterDrop(Drop d)
        {
            var panel = d.Panel;
            if (panel == null || panel.isDisposed) return;
            var lo = panel.GetChild("List");
            var list = lo == null ? null : lo.TryCast<GComponent>();
            if (list == null) return;
            float need = 0f;
            int rows = list.numChildren;
            for (int i = 0; i < rows; i++)
            {
                var row = list.GetChildAt(i).TryCast<GComponent>();
                var to = row == null ? null : row.GetChild("title");
                var title = to == null ? null : to.TryCast<GTextField>();
                if (title == null || title._textField == null || string.IsNullOrEmpty(title.text)) continue;
                need = Math.Max(need, title._textField.textWidth);
            }
            if (need <= 0f) return;
            float rowW = Math.Max(d.ListW, (float)Math.Ceiling(need) + 4f + 36f);
            float more = rowW - d.ListW;
            int moved = 0;
            // the frames of the panel first (each keeps its own margin to the panel's width), then the panel
            for (int i = 0; i < panel.numChildren; i++)
            {
                var k = panel.GetChildAt(i);
                if (k.Pointer == lo.Pointer) continue;
                if (!d.Sides.TryGetValue(k.Pointer, out var w0)) d.Sides[k.Pointer] = w0 = k.width;
                if (Math.Abs(w0 - d.PanelW) > 12f) continue;                  // not a frame of the whole panel
                moved += Size(k, w0 + more, k.height);
            }
            moved += Size(panel, d.PanelW + more, panel.height);
            moved += XY(panel, (float)Math.Round(d.PanelX - more / 2f), panel.y);
            for (int i = 0; i < panel.numChildren; i++)
            {
                var k = panel.GetChildAt(i);
                if (k.Pointer == lo.Pointer || !d.Sides.TryGetValue(k.Pointer, out var w0) || Math.Abs(w0 - d.PanelW) > 12f) continue;
                moved += Size(k, w0 + more, k.height);                        // again: the panel's relations may have moved them
            }
            moved += Size(list, rowW, list.height);
            for (int i = 0; i < rows; i++)
            {
                var row = list.GetChildAt(i).TryCast<GComponent>();
                if (row == null) continue;
                moved += Size(row, rowW, row.height);
                var t = row.GetChild("title"); if (t != null) moved += Size(t, rowW - 36f, t.height);
                var back = row.GetChild("n10"); if (back != null) moved += Size(back, rowW - 36f, back.height);
                var line = row.GetChild("n4"); if (line != null) moved += Size(line, rowW - 8f, line.height);
                var tick = row.GetChild("n5"); if (tick != null) moved += XY(tick, rowW - 28f, tick.y);
            }
            if (moved > 0) { Dropped++; DropLast = "filter-drop: " + rows + " rows, longest " + need.ToString("0") + " px, rows " + d.ListW + " -> " + rowW + ", " + moved + " changes, the last: " + What; }
        }

        internal static void Tick()
        {
            if (Drops.Count > 0)
            {
                foreach (var kv in Drops)
                {
                    try
                    {
                        var p = kv.Value.Panel;
                        if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                        if (p.parent != null) FilterDrop(kv.Value);
                    }
                    catch (Exception e) { Gone.Add(kv.Key); DropLast = "watch failed: " + e.GetType().Name + ": " + e.Message; }
                }
                foreach (var g in Gone) Drops.Remove(g);
                Gone.Clear();
            }
            if (Watched.Count == 0) return;
            foreach (var kv in Watched)
            {
                try
                {
                    var p = kv.Value;
                    if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                    if (p.parent == null) continue;
                    KungFuRows(p);
                }
                catch (Exception e) { Gone.Add(kv.Key); Last = "watch failed: " + e.GetType().Name + ": " + e.Message; }
            }
            if (Gone.Count == 0) return;
            foreach (var g in Gone) Watched.Remove(g);
            Gone.Clear();
        }

        // The design of <KungFu/CostPanel> (434x110): connector n1 0,38; frame n3 47,8 387x86; plaque n2 25,0 45x92;
        // arrows n5 225,82 and n8 225,92; click areas emptyclick2 0,0 434x110 and emptyclick 0,2 434x108; hint
        // title 122,21; slots List 68,12 357x82. In <KungFu/AllCostPanel> the rows stand at y 60, 178, 296 and the
        // trunk n1 (2x305 at 16,43) joins their connectors.
        const float Lift = 31f;          // the flat plaque is 45 high: 8 px were free above the frame, and it laps 6 px over it
        const float RowH = 110f, Pitch = 118f, FirstY = 60f;

        const float Line = 41f;          // a slot in a row's list: 36 px and 5 px to the next
        static readonly GComponent[] RowOf = new GComponent[3];
        static readonly int[] Lines = new int[3];
        static readonly int[] Slots = new int[3];
        static readonly int[] Used = new int[3];

        /// <summary>
        /// The three rows of slots. Each row's box is as high as its slots need (GitHub issue 23: the design shows
        /// two slots and scrolls the rest without a sign, so a third equipped art was out of sight), as far as
        /// the panel has room: when the slots of all rows together need more lines than fit, the longest lists
        /// give way first and scroll as the game made them.
        /// </summary>
        static void KungFuRows(GComponent panel)
        {
            int rows = 0, moved = 0, sum = 0;
            for (int i = 0; i < 3; i++)
            {
                var o = panel.GetChild("Cost" + (i + 1));
                var row = o == null ? null : o.TryCast<GComponent>();
                if (row != null && row.GetChild("n2") == null) row = null;
                RowOf[i] = row;
                Lines[i] = 0;
                if (row == null) continue;
                rows++;
                var lo = row.GetChild("List");
                var list = lo == null ? null : lo.TryCast<GComponent>();
                Slots[i] = list == null ? 2 : list.numChildren;
                Used[i] = 0;
                // The equipped arts stand first in the list; an empty slot shows its two rings and no name.
                for (int k = 0; list != null && k < Slots[i]; k++)
                {
                    var item = list.GetChildAt(k).TryCast<GComponent>();
                    var bo = item == null ? null : item.GetChild("Base");
                    var bc = bo == null ? null : bo.TryCast<GComponent>();
                    var no = bc == null ? null : bc.GetChild("Name");
                    if (no != null && no.visible && no.onStage && !string.IsNullOrEmpty(no.text)) Used[i] = k + 1;
                }
                Lines[i] = Math.Max(1, Used[i]);
                sum += Lines[i];
            }
            if (rows == 0) return;
            // Room: three rows of two lines are the design (the third ends at 499 with the flat plaques), the panel is 558 high.
            int budget = 2 * rows + Math.Max(0, (int)Math.Floor((panel.height - (FirstY + 3f * (Pitch + Lift) - (Pitch - RowH))) / Line));
            // First the equipped arts (when even they need more than fits, the longest list gives way and scrolls),
            // then the empty slots, a line at a time from the top row down, as far as the room goes.
            while (sum > budget)
            {
                int big = 0;
                for (int i = 1; i < 3; i++) if (Lines[i] > Lines[big]) big = i;
                if (Lines[big] <= 1) break;
                Lines[big]--; sum--;
            }
            for (bool any = true; any && sum < budget;)
            {
                any = false;
                for (int i = 0; i < 3 && sum < budget; i++)
                    if (RowOf[i] != null && Lines[i] < Slots[i]) { Lines[i]++; sum++; any = true; }
            }
            float y = FirstY, grown = 0f;
            for (int i = 0; i < 3; i++)
            {
                var row = RowOf[i];
                if (row == null) continue;
                var tag = row.GetChild("n2");
                float more = (Lines[i] - 2) * Line;
                // The row first: its frame and list are tied to its size, and the rows below to its lower edge.
                moved += Size(row, row.width, RowH + Lift + more);
                moved += XY(row, row.x, y);
                y += Pitch + Lift + more;
                if (i < 2) grown += more;
                if (Math.Abs(tag.rotation + 90f) > 0.5f)
                {
                    tag.SetPivot(0.5f, 0.5f, false);
                    tag.rotation = -90f;
                    moved++;
                }
                // Flat, the plaque covers 29..121 x 0..45; its box keeps its upright size and turns round its middle.
                moved += XY(tag, 52.5f, -23.5f);
                moved += Place(row, "n1", 0f, 14f);
                moved += Place(row, "n3", 47f, 8f + Lift, 387f, 86f + more);
                moved += Place(row, "List", 68f, 12f + Lift, 357f, 82f + more);
                moved += Place(row, "n5", 225f, 82f + Lift + more);
                moved += Place(row, "n8", 225f, 92f + Lift + more);
                moved += Place(row, "title", 122f, 21f + Lift);
                moved += Place(row, "emptyclick2", 0f, 0f, 434f, RowH + Lift + more);
                moved += Place(row, "emptyclick", 0f, 2f, 434f, RowH + Lift + more - 2f);
            }
            // The trunk ends at the last connector: two lifts lower, less the 24 px the connector went up in its row,
            // and lower by what the two rows above it grew.
            var trunk = panel.GetChild("n1");
            if (trunk != null) moved += Size(trunk, trunk.width, 305f + 2f * Lift - 24f + grown);
            if (moved > 0) { Done++; Last = "kungfu-rows: " + rows + " rows, lines " + Lines[0] + "/" + Lines[1] + "/" + Lines[2] + " of " + budget + " (equipped " + Used[0] + "/" + Used[1] + "/" + Used[2] + ", slots " + Slots[0] + "/" + Slots[1] + "/" + Slots[2] + "), " + moved + " changes, the last: " + What; }
        }

        static int Place(GComponent row, string name, float x, float y, float w = -1f, float h = -1f)
        {
            var o = row.GetChild(name);
            if (o == null) return 0;
            int n = 0;
            if (w >= 0f) n += Size(o, w, h);
            n += XY(o, x, y);
            return n;
        }

        // Not kept out of a gear's memory (unlike the moves in DetailPanel): these are fixed places, and a row that
        // remembers its new height for the page that shows is put back less often.
        static int XY(GObject o, float x, float y)
        {
            if (Math.Abs(o.x - x) <= 0.5f && Math.Abs(o.y - y) <= 0.5f) return 0;
            What = o.name + " at " + o.x + "," + o.y;
            o.SetXY(x, y);
            return 1;
        }

        static int Size(GObject o, float w, float h)
        {
            if (Math.Abs(o.width - w) <= 0.5f && Math.Abs(o.height - h) <= 0.5f) return 0;
            What = o.name + " sized " + o.width + "x" + o.height;
            o.SetSize(w, h);
            return 1;
        }
    }
}
