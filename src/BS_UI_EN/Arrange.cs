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

        internal static void Tick()
        {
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

        static void KungFuRows(GComponent panel)
        {
            int rows = 0, moved = 0;
            for (int i = 1; i <= 3; i++)
            {
                var o = panel.GetChild("Cost" + i);
                var row = o == null ? null : o.TryCast<GComponent>();
                if (row == null) continue;
                var tag = row.GetChild("n2");
                if (tag == null) continue;
                rows++;
                // The row first: its frame and list are tied to its size, and the rows below to its lower edge.
                moved += Size(row, row.width, RowH + Lift);
                moved += XY(row, row.x, FirstY + (i - 1) * (Pitch + Lift));
                if (Math.Abs(tag.rotation + 90f) > 0.5f)
                {
                    tag.SetPivot(0.5f, 0.5f, false);
                    tag.rotation = -90f;
                    moved++;
                }
                // Flat, the plaque covers 29..121 x 0..45; its box keeps its upright size and turns round its middle.
                moved += XY(tag, 52.5f, -23.5f);
                moved += Place(row, "n1", 0f, 14f);
                moved += Place(row, "n3", 47f, 8f + Lift, 387f, 86f);
                moved += Place(row, "List", 68f, 12f + Lift, 357f, 82f);
                moved += Place(row, "n5", 225f, 82f + Lift);
                moved += Place(row, "n8", 225f, 92f + Lift);
                moved += Place(row, "title", 122f, 21f + Lift);
                moved += Place(row, "emptyclick2", 0f, 0f, 434f, RowH + Lift);
                moved += Place(row, "emptyclick", 0f, 2f, 434f, RowH + Lift - 2f);
            }
            if (rows == 0) return;
            // The trunk ends at the last connector: two lifts lower, less the 24 px the connector went up in its row.
            var trunk = panel.GetChild("n1");
            if (trunk != null) moved += Size(trunk, trunk.width, 305f + 2f * Lift - 24f);
            if (moved > 0) { Done++; Last = "kungfu-rows: " + rows + " rows, " + moved + " changes, the last: " + What; }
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
