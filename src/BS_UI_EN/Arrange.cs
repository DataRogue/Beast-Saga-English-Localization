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
    ///
    ///   "attack-list" (GitHub issue 34). On the attributes page every equipped art is a row of 324 px: its
    ///   picture, its name, and behind the name its attack power. 22 px were set for names of two to six
    ///   characters; an English name of 30 letters left no room and the number was cut at the row's end. A name
    ///   that does not fit on the line with its number takes a second line, with the number behind its last word
    ///   (one text for the two); the row is as high as its lines, and the five values under the list (Accuracy to
    ///   Crit Multiplier) follow the list. The rule is on the name of a row.
    ///
    ///   "companion" (GitHub issue 32). For a companion the game shows a text in the Life panel of the
    ///   attributes page, where the player has two round buttons: the sects whose arts the companion can learn
    ///   and the weapons it can use, as long as seven sect names and nine weapons. The English layout of the Life
    ///   skills (two columns of four beside the buttons) was made on the player's page and lay under that text.
    ///   On a companion's page the sects stand above the Life skills, whose four rows take the height that is
    ///   left, and the weapons stand under the nine kinds of art in the Arts panel beside it, whose rows move
    ///   together a little. The player's page is as it was. The rule is on that text.
    /// </summary>
    internal static class Arrange
    {
        public static int Done { get; private set; }
        public static string Last = "";
        static string What = "";

        // Each arrangement is a feature of its own: one that keeps failing after a game update is switched off and
        // its panel stays as the game (and the plain layout rules) drew it.
        static readonly Feature FDrop = Compat.Get("arrange-filter-drop"), FAttack = Compat.Get("arrange-attack-list"),
            FCompanion = Compat.Get("arrange-companion"), FRows = Compat.Get("arrange-kungfu-rows");

        static Feature FeatureOf(string what)
        {
            switch (what)
            {
                case "filter-drop": return FDrop;
                case "attack-list": return FAttack;
                case "companion": return FCompanion;
                case "kungfu-rows": return FRows;
                default: return null;
            }
        }

        public static void Run(string what, GTextField box)
        {
            var feature = FeatureOf(what);
            if (feature != null && !feature.Ok) return;
            try
            {
                if (what == "shanhai-rows") { Shanhai.RowsDue(box); return; }      // GitHub issue 42, see Shanhai.cs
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
                if (what == "attack-list")
                {
                    // box: the name of a row; row, list, the panel with the list and the five values
                    var row = box.parent;
                    var lst = row == null ? null : row.parent;
                    var pan = lst == null ? null : lst.parent;
                    if (pan == null) return;
                    Attacks[pan.Pointer] = pan;
                    AttackList(pan);
                    return;
                }
                if (what == "companion")
                {
                    // box: the text; the scroll box around it, the Life panel, the page
                    var txt = box.parent;
                    var life = txt == null ? null : txt.parent;
                    var page = life == null ? null : life.parent;
                    if (page == null) return;
                    if (!Companions.ContainsKey(life.Pointer)) Companions[life.Pointer] = new Companion_ { Life = life, Page = page };
                    Companion(Companions[life.Pointer]);
                    return;
                }
                if (what != "kungfu-rows") return;
                // box: the label of the internal skill's row; above that row the panel with the three rows.
                var panel = box.parent == null ? null : box.parent.parent;
                if (panel == null) return;
                Watched[panel.Pointer] = panel;
                KungFuRows(panel);
            }
            catch (Exception e) { Last = what + " failed: " + e.GetType().Name + ": " + e.Message; if (feature != null) Compat.Fail(feature, e); }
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

        internal static string Sizes() => "arrange watched " + Watched.Count + " drops " + Drops.Count + " attacks " + Attacks.Count + " attackrows " + AttackRows.Count + " companions " + Companions.Count;

        internal static void Tick()
        {
            if (Drops.Count > 0 && FDrop.Ok)
            {
                foreach (var kv in Drops)
                {
                    try
                    {
                        var p = kv.Value.Panel;
                        if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                        if (p.parent != null) FilterDrop(kv.Value);
                    }
                    catch (Exception e) { Gone.Add(kv.Key); DropLast = "watch failed: " + e.GetType().Name + ": " + e.Message; Compat.Fail(FDrop, e); }
                }
                foreach (var g in Gone) Drops.Remove(g);
                Gone.Clear();
            }
            if (Attacks.Count > 0 && FAttack.Ok)
            {
                foreach (var kv in Attacks)
                {
                    try
                    {
                        var p = kv.Value;
                        if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                        if (p.parent != null) AttackList(p);
                    }
                    catch (Exception e) { Gone.Add(kv.Key); AttackLast = "watch failed: " + e.GetType().Name + ": " + e.Message; Compat.Fail(FAttack, e); }
                }
                foreach (var g in Gone) Attacks.Remove(g);
                Gone.Clear();
            }
            if (Companions.Count > 0 && FCompanion.Ok)
            {
                foreach (var kv in Companions)
                {
                    try
                    {
                        var p = kv.Value.Life;
                        if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                        if (p.parent != null) Companion(kv.Value);
                    }
                    catch (Exception e) { Gone.Add(kv.Key); CompanionLast = "watch failed: " + e.GetType().Name + ": " + e.Message; Compat.Fail(FCompanion, e); }
                }
                foreach (var g in Gone) Companions.Remove(g);
                Gone.Clear();
            }
            if (Watched.Count == 0 || !FRows.Ok) return;
            foreach (var kv in Watched)
            {
                try
                {
                    var p = kv.Value;
                    if (p == null || p.isDisposed) { Gone.Add(kv.Key); continue; }
                    if (p.parent == null) continue;
                    KungFuRows(p);
                }
                catch (Exception e) { Gone.Add(kv.Key); Last = "watch failed: " + e.GetType().Name + ": " + e.Message; Compat.Fail(FRows, e); }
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
        // GitHub issue 40: the frame behind the panel has room for 612 px, the panel itself is 558 high and cuts
        // what goes beyond (it is a scroll pane: the whole column scrolls). Eight lines fit as they are (the third
        // box ends at 565), nine when the rows start 6 px higher and the slots stand 3 px apart (594). With more
        // than nine the column scrolls, and a line under it says so while there is more below.
        const int Roomy = 8, Most = 9;
        const float TightFirstY = 54f, TightLine = 39f;
        const float PanelHeight = 558f, TightHeight = 612f, ScrollHeight = 590f;
        const int HintSize = 16;
        const int CountSize = 18;        // "1/4" beside the plaque: the game's own count of used and given slots
        static readonly GComponent[] RowOf = new GComponent[3];
        static readonly int[] Lines = new int[3];
        static readonly int[] Slots = new int[3];
        static readonly int[] Used = new int[3];
        static readonly bool[] Folded = new bool[3];
        const int FoldSize = 18;

        /// <summary>
        /// The three rows of slots. Each row's box is as high as its slots (GitHub issue 23: the design shows two
        /// slots and hides the rest without a sign, so a third equipped art was out of sight; GitHub issue 40: a
        /// share of the room for each box showed 3 / 2 / 2 lines for a skill that gives 4 / 3 / 2). The lists do
        /// not scroll, the panel does: when the slots need more lines than fit, the column scrolls as the game
        /// made it. Beside each plaque stands the game's own count (an empty slot is drawn as two rings, so the
        /// boxes alone do not say how many slots a skill gives).
        /// </summary>
        static void KungFuRows(GComponent panel)
        {
            int rows = 0, moved = 0, want = 0;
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
                // GitHub issue 43: a click on a row folds it (the game's CostOpenClose): the list is hidden and the
                // game's count ("5/5", 32 px) shows in its place. A folded row is one line high.
                // The game hides the list through a page of the row's controller (a gear), which leaves its
                // visible flag as it was: a box out of the display list is hidden.
                Folded[i] = lo != null && (!lo.visible || lo.displayObject == null || lo.displayObject.parent == null);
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
                Lines[i] = Folded[i] ? 1 : Math.Max(1, Slots[i]);
                want += Lines[i];
            }
            if (rows == 0) return;
            // The tight measures only when they are needed; past nine lines the panel scrolls.
            bool tight = want > Roomy, over = want > Most;
            float line = tight ? TightLine : Line, first = tight ? TightFirstY : FirstY;
            moved += Size(panel, panel.width, over ? ScrollHeight : tight ? TightHeight : PanelHeight);
            moved += Hint(panel, over);
            float y = first, grown = first - FirstY;
            for (int i = 0; i < 3; i++)
            {
                var row = RowOf[i];
                if (row == null) continue;
                var tag = row.GetChild("n2");
                float more = (Lines[i] - 2) * line;
                var lo = row.GetChild("List");
                var gl = lo == null ? null : lo.TryCast<GList>();
                int gap = tight ? 3 : 5;
                if (gl != null && gl.lineGap != gap) { gl.lineGap = gap; moved++; }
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
                moved += Count(row, i);
                moved += Fold(row, i, more);
            }
            // The trunk ends at the last connector: two lifts lower, less the 24 px the connector went up in its row,
            // and lower by what the two rows above it grew.
            var trunk = panel.GetChild("n1");
            if (trunk != null) moved += Size(trunk, trunk.width, 305f + 2f * Lift - 24f + grown);
            if (moved > 0) { Done++; Last = "kungfu-rows: " + rows + " rows, lines " + Lines[0] + "/" + Lines[1] + "/" + Lines[2] + (over ? ", the panel scrolls" : tight ? ", tight" : "") + " (equipped " + Used[0] + "/" + Used[1] + "/" + Used[2] + ", slots " + Slots[0] + "/" + Slots[1] + "/" + Slots[2] + "), " + moved + " changes, the last: " + What; }
        }

        // The game keeps a count in each row ("1/4": slots in use and slots given) and never shows it. Ours stands
        // right of the plaque.
        static int Count(GComponent row, int i)
        {
            var ho = row.GetChild("title");
            var hint = ho == null ? null : ho.TryCast<GTextField>();
            string said = hint == null ? "" : (hint.text ?? "").Trim();
            if (said.Length == 0 || said.Length > 9) said = Used[i] + "/" + Slots[i];
            var co = row.GetChild("bs_count");
            var count = co == null ? null : co.TryCast<GTextField>();
            int n = 0;
            if (count == null)
            {
                count = new GTextField();
                count.name = "bs_count";
                count.touchable = false;
                count.singleLine = true;
                count.autoSize = AutoSizeType.None;
                var f = count.textFormat;
                f.size = CountSize;
                f.color = new UnityEngine.Color(0.72f, 0.72f, 0.72f, 1f);
                if (hint != null) f.font = hint.textFormat.font;
                count.textFormat = f;
                count.SetSize(290f, 26f);
                row.AddChild(count);                    // last child: no place the game counts on changes
                n++;
            }
            if (count.text != said) { count.text = said; n++; }
            n += XY(count, 128f, 9f);
            return n;
        }

        // A folded row: the game shows its count big in the middle of the box, and the count already stands beside
        // the plaque. In its place a grey line says how to open the row again (the click goes to the game's own
        // emptyclick, which is shown while the row is folded).
        static int Fold(GComponent row, int i, float more)
        {
            int n = 0;
            var to = row.GetChild("title");
            // (the game shows and hides it by its gear; our flag only takes it away while the row is folded)
            if (to != null && to.visible == Folded[i]) { to.visible = !Folded[i]; n++; }
            var fo = row.GetChild("bs_fold");
            var fold = fo == null ? null : fo.TryCast<GTextField>();
            if (fold == null)
            {
                if (!Folded[i]) return n;
                fold = new GTextField();
                fold.name = "bs_fold";
                fold.touchable = false;
                fold.singleLine = true;
                fold.autoSize = AutoSizeType.None;
                fold.align = AlignType.Center;
                fold.verticalAlign = VertAlignType.Middle;
                var f = fold.textFormat;
                f.size = FoldSize;
                f.color = new UnityEngine.Color(0.72f, 0.72f, 0.72f, 1f);
                var tf = to == null ? null : to.TryCast<GTextField>();
                if (tf != null) f.font = tf.textFormat.font;
                fold.textFormat = f;
                fold.text = "Folded: click to show";
                row.AddChild(fold);                     // last child: no place the game counts on changes
                n++;
            }
            if (fold.visible != Folded[i]) { fold.visible = Folded[i]; n++; }
            if (Folded[i]) n += Place(row, "bs_fold", 47f, 8f + Lift, 387f, 86f + more);
            return n;
        }

        // "Scroll for more" under the column, in the panel's parent (the panel's own children scroll), while the
        // column goes on below the panel's lower edge.
        static int Hint(GComponent panel, bool over)
        {
            var host = panel.parent;
            if (host == null) return 0;
            var ho = host.GetChild("bs_scroll");
            var hint = ho == null ? null : ho.TryCast<GTextField>();
            var pane = panel.scrollPane;
            bool more = over && pane != null && pane.posY + pane.viewHeight < pane.contentHeight - 2f;
            int n = 0;
            if (hint == null)
            {
                if (!more) return 0;
                hint = new GTextField();
                hint.name = "bs_scroll";
                hint.touchable = false;
                hint.singleLine = true;
                hint.autoSize = AutoSizeType.None;
                hint.align = AlignType.Center;
                var f = hint.textFormat;
                f.size = HintSize;
                f.color = new UnityEngine.Color(0.72f, 0.72f, 0.72f, 1f);
                for (int i = 0; i < 3; i++)
                {
                    var to = RowOf[i] == null ? null : RowOf[i].GetChild("title");
                    var t = to == null ? null : to.TryCast<GTextField>();
                    if (t != null) { f.font = t.textFormat.font; break; }
                }
                hint.textFormat = f;
                hint.SetSize(387f, 22f);
                hint.text = "Scroll for more";
                host.AddChild(hint);                    // last child: no place the game counts on changes
                n++;
            }
            if (hint.visible != more) { hint.visible = more; n++; }
            n += XY(hint, panel.x + 47f, panel.y + ScrollHeight);
            return n;
        }

        // ---- attack-list ----

        static readonly System.Collections.Generic.Dictionary<IntPtr, GComponent> Attacks = new System.Collections.Generic.Dictionary<IntPtr, GComponent>();
        sealed class Line_ { public string Key, Name, Flow; public bool Two; }
        static readonly System.Collections.Generic.Dictionary<IntPtr, Line_> AttackRows = new System.Collections.Generic.Dictionary<IntPtr, Line_>();
        public static int AttackDone { get; private set; }
        public static string AttackLast = "";

        // <StateBag/Label1Value> (324x355): heading n2 at 0,-1; List at 0,30, as high as its rows of 30; T1 to T5
        // under it, 32 px each. A row <StateBag/KFItem> (324x30): icon 0,0 30x30; title at 40,-3; T1 5 px behind it.
        const float NameX = 40f, NumberGap = 5f, RowLine = 30f, ValuePitch = 32f;
        const int LineTight = -4;        // the lines of a name on two lines: 26 px apart, as far as the rows of one line

        static void AttackList(GComponent panel)
        {
            var lo = panel.GetChild("List");
            var list = lo == null ? null : lo.TryCast<GComponent>();
            if (list == null) return;
            int rows = list.numChildren, moved = 0, two = 0;
            float y = 0f;
            for (int i = 0; i < rows; i++)
            {
                var row = list.GetChildAt(i).TryCast<GComponent>();
                if (row == null) continue;
                var to = row.GetChild("title");
                var title = to == null ? null : to.TryCast<GTextField>();
                var no = row.GetChild("T1");
                var number = no == null ? null : no.TryCast<GTextField>();
                if (title == null || title._textField == null) { y += row.height; continue; }
                if (!AttackRows.TryGetValue(row.Pointer, out var st)) AttackRows[row.Pointer] = st = new Line_();
                // the name as the game wrote it: what stands in the box, unless that is our own name with its number
                string shown = title.text ?? "", power = number == null ? "" : number.text ?? "";
                string name = st.Flow != null && shown == st.Flow ? st.Name : shown;
                string key = name + "\u0001" + power;
                if (st.Key != key)
                {
                    // a new name or number: the widths of the two on one line decide
                    if (title.autoSize != AutoSizeType.Both) title.autoSize = AutoSizeType.Both;
                    if (!title.singleLine) title.singleLine = true;
                    if (shown != name) title.text = name;
                    float numberW = number == null || number._textField == null || power.Length == 0 ? 0f : number._textField.textWidth + 4f;
                    st.Two = power.Length > 0 && NameX + title._textField.textWidth + 4f + NumberGap + numberW > row.width + 0.5f;
                    st.Key = key; st.Name = name; st.Flow = null;
                    if (st.Two)
                    {
                        // On two lines the number is part of the text, so that it stands behind the name's last
                        // word as it does on one line. When it does not fit there it takes a line of its own, whole:
                        // the engine would break "65 (No Weapon)" in its middle (a no-break space does not hold).
                        if (!title.UBBEnabled) title.UBBEnabled = true;
                        title.singleLine = false;
                        title.autoSize = AutoSizeType.Height;
                        var fmt = title.textFormat;
                        if (fmt.lineSpacing != LineTight) { fmt.lineSpacing = LineTight; title.textFormat = fmt; }
                        float w0 = (float)Math.Floor(row.width - NameX);
                        if (Math.Abs(title.width - w0) > 0.5f) title.SetSize(w0, title.height);
                        float alone = title._textField.textHeight;
                        string behind = name + " " + power;
                        title.text = behind;
                        if (title._textField.textHeight <= alone + 1f) st.Flow = behind;
                        else
                        {
                            // A name that fills one line: its last word goes down to the number ("Crimson Refined
                            // Divine" / "Palm 292"), so the number is not alone under the name.
                            st.Flow = name + "\n" + power;
                            int cut = name.LastIndexOf(' ');
                            if (cut > 0 && alone < 40f)
                            {
                                string down = name.Substring(0, cut) + "\n" + name.Substring(cut + 1) + " " + power;
                                title.text = down;
                                if (title._textField.textHeight <= 2f * alone + 1f) st.Flow = down;
                            }
                        }
                    }
                    if (AttackRows.Count > 64) { AttackRows.Clear(); AttackRows[row.Pointer] = st; }
                }
                float rowH = RowLine;
                if (st.Two)
                {
                    two++;
                    if (title.singleLine) title.singleLine = false;
                    if (title.autoSize != AutoSizeType.Height) title.autoSize = AutoSizeType.Height;
                    if (title.text != st.Flow) { title.text = st.Flow; moved++; }
                    float w = (float)Math.Floor(row.width - NameX);
                    if (Math.Abs(title.width - w) > 0.5f) { title.SetSize(w, title.height); moved++; }
                    rowH = Math.Max(RowLine, (float)Math.Ceiling(title._textField.textHeight) + 2f);
                    if (number != null && number.visible) { number.visible = false; moved++; }
                }
                else if (number != null)
                {
                    if (!number.visible) { number.visible = true; moved++; }
                    moved += XY(number, (float)Math.Round(NameX + title._textField.textWidth + 4f + NumberGap), number.y);
                }
                moved += Size(row, row.width, rowH);
                moved += XY(row, row.x, y);
                y += rowH;
            }
            if (rows == 0) return;
            moved += Size(list, list.width, y);
            // the five values follow the list; closer together when the box has no room for 32 px each
            float room = panel.height - list.y - y;
            float pitch = Math.Max(24f, Math.Min(ValuePitch, (float)Math.Floor(room / 5f)));
            for (int k = 1; k <= 5; k++)
            {
                var v = panel.GetChild("T" + k);
                if (v != null) moved += XY(v, v.x, list.y + y + (k - 1) * pitch);
            }
            if (moved > 0) { AttackDone++; AttackLast = "attack-list: " + rows + " rows, " + two + " on two lines, list " + y + " high, values " + pitch + " apart, " + moved + " changes, the last: " + What; }
        }

        // ---- companion ----

        sealed class Companion_ { public GComponent Life, Page; public GTextField Weapons; public string Whole = ""; public bool On; }
        static readonly System.Collections.Generic.Dictionary<IntPtr, Companion_> Companions = new System.Collections.Generic.Dictionary<IntPtr, Companion_>();
        public static int CompanionDone { get; private set; }
        public static string CompanionLast = "";

        // The Life panel <StateBag/Label4> (400x170): heading n2 in the left 61 px; the eight skills T0 to T7 in two
        // columns at x 144 and 276, rows at y 16 and every 36 (layout rules); the text Txt at 42,24 348x96.
        // The Arts panel <StateBag/Label3> (398x170) beside it: nine kinds T0 to T8 in three columns, rows at y 31, 73, 115.
        const int CompanionSize = 16;
        const float LifeX = 64f, LifeW = 328f, LifeTop = 6f, LifeLast = 134f;
        static readonly float[] ArtsRow = { 31f, 73f, 115f }, ArtsRowNear = { 12f, 44f, 76f };

        static bool Shown(GObject o) => o != null && o.visible && o.displayObject != null && o.displayObject.parent != null;

        static void Companion(Companion_ c)
        {
            var life = c.Life;
            var txo = life.GetChild("Txt");
            var txt = txo == null ? null : txo.TryCast<GComponent>();
            var to = txt == null ? null : txt.GetChild("title");
            var title = to == null ? null : to.TryCast<GTextField>();
            var ao = c.Page.GetChild("Pane_2");
            var arts = ao == null ? null : ao.TryCast<GComponent>();
            if (title == null) return;
            bool on = Shown(txt) && !string.IsNullOrEmpty(title.text);
            int moved = 0;
            if (on)
            {
                // The game writes both lines into the one box: the sects stay, the weapons go under the kinds of art.
                string now = title.text;
                int cut = now.IndexOf('\n');
                if (cut >= 0)
                {
                    c.Whole = now;
                    string sects = now.Substring(0, cut).Trim(), weapons = now.Substring(cut + 1).Trim();
                    if (arts != null)
                    {
                        if (c.Weapons == null || c.Weapons.isDisposed)
                        {
                            c.Weapons = new GTextField();
                            c.Weapons.name = "bs_weapons";
                            c.Weapons.touchable = false;
                            c.Weapons.singleLine = false;
                            c.Weapons.autoSize = AutoSizeType.Height;
                            var f = c.Weapons.textFormat;
                            var tf = title.textFormat;
                            f.size = CompanionSize; f.color = tf.color; f.font = tf.font;
                            c.Weapons.textFormat = f;
                            c.Weapons.SetSize(336f, 40f);
                            arts.AddChild(c.Weapons);               // last child: no place the game counts on changes
                        }
                        c.Weapons.text = weapons;
                        title.text = sects;
                    }
                    moved++;
                }
                if (title.singleLine) title.singleLine = false;
                if (title.autoSize != AutoSizeType.Height) title.autoSize = AutoSizeType.Height;
                moved += XY(txt, LifeX, LifeTop);
                if (Math.Abs(title.width - LifeW) > 0.5f) { title.SetSize(LifeW, title.height); moved++; }
                moved += XY(title, 0f, 0f);
                float high = title._textField == null ? 20f : (float)Math.Ceiling(title._textField.textHeight) + 4f;
                moved += Size(txt, LifeW, high);
                // four rows of skills between the sects and the panel's lower edge
                float top = LifeTop + high - 2f;
                float pitch = Math.Max(21f, Math.Min(36f, (float)Math.Floor((LifeLast - top) / 3f)));
                top = Math.Min(top, LifeLast - 3f * pitch);
                for (int i = 0; i < 8; i++)
                {
                    var t = life.GetChild("T" + i);
                    if (t != null) moved += XY(t, i < 4 ? LifeX : 232f, (float)Math.Round(top + (i % 4) * pitch));
                }
            }
            else if (c.On)
            {
                for (int i = 0; i < 8; i++)
                {
                    var t = life.GetChild("T" + i);
                    if (t != null) moved += XY(t, i < 4 ? 144f : 276f, 16f + (i % 4) * 36f);
                }
            }
            if (arts != null && (on || c.On))
            {
                bool near = on && c.Weapons != null && !c.Weapons.isDisposed && !string.IsNullOrEmpty(c.Weapons.text);
                for (int i = 0; i < 9; i++)
                {
                    var t = arts.GetChild("T" + i);
                    if (t != null) moved += XY(t, t.x, (near ? ArtsRowNear : ArtsRow)[i / 3]);
                }
                if (c.Weapons != null && !c.Weapons.isDisposed)
                {
                    if (c.Weapons.visible != near) { c.Weapons.visible = near; moved++; }
                    if (near)
                    {
                        float h = c.Weapons._textField == null ? 20f : (float)Math.Ceiling(c.Weapons._textField.textHeight) + 4f;
                        // one line stands in the middle of the room under the rows, two fill it
                        moved += XY(c.Weapons, 52f, (float)Math.Round(110f + Math.Max(0f, (48f - h) / 2f)));
                    }
                }
            }
            c.On = on;
            if (moved > 0) { CompanionDone++; CompanionLast = "companion: " + (on ? "on" : "off") + ", " + moved + " changes, the last: " + What; }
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
