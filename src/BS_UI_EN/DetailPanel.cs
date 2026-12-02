using System;
using System.Collections.Generic;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// The detail panel of an item or a manual (Common/DetailItemPanel around Common/DetailItemBase), that of a
    /// piece of equipment (DetailWeaponPanel around DetailWeaponBase) and that of a martial art (DetailKFPanel
    /// around DetailKFBase), as shops, pack, storehouse, crafting, battle and the character pages show them,
    /// were drawn for Chinese: five effect rows, four lines of description, and one row that
    /// holds both "Owned" and "Required". English needs more of each, and the panel that shows while the mouse
    /// rests on a row cannot be scrolled, so the rest was cut. Here the panel follows what it holds:
    ///   - the head rows (Owned, Required, Ability Bonus, Damage Type, the slots, Cooldown ...) stand in one
    ///     text size, each fact in a place that holds its longest text, one row under the other; a row whose
    ///     boxes do not show takes no room (the owner, 2026-11-30: "Let's avoid using auto-sizing text and
    ///     instead try to find a consistent size and layout that reads well");
    ///   - the effect list is as high as its rows;
    ///   - the description gets the room it needs: first the room a short effect list leaves empty, then the
    ///     panel grows by what is missing (at most MostGrow, and never past an edge of the screen), with its
    ///     frame, its Value line and its buttons;
    ///   - a description that still does not fit (the game's longest) is written in smaller letters, down to 20.
    /// A panel whose text fits looks as the game made it. Every place is worked out from the places the game made
    /// (kept at first sight), so the same panel goes back to its own shape for the next thing it shows.
    /// </summary>
    internal static class DetailPanel
    {
        const float HeadStep = 32f;       // from one head row to the next (22 px text)
        const int HeadSize = 22;          // the text size of the head rows (layout rules give it to the boxes)
        const float HeadGap = 10f;        // between the last head row and what follows
        const float MostGrow = 300f;      // the panel never grows by more than this
        const float Margin = 10f;         // kept free between the grown panel and the edge of the screen
        const float HeadRoom = 96f;       // first the panel stays below the row of icons at the top of the screen
        const int MidText = 23;           // a description that does not fit goes down to this size first (the game made it 26; a rule makes it 22 since 2026-11-30)
        const int SmallestText = 20;      // ... and to this one when the panel already reaches from edge to edge
        const int RowGap = 2;             // between two effect rows (the game: 5, drawn for rows of 28 px text; they are 24 now)
        const float MostShrink = 0.45f;   // a free panel is never shorter than this part of what the game drew
        const int Frames = 120;           // how long a panel is looked at again while it still moves or grows in (a transition)

        sealed class Kind
        {
            public string[] Lower;        // what lies under the "Owned" row and moves down with a row added there
            public string Sep = "n30";    // the line between the effect list and the description
            public string[] Foot;         // what lies under the description and moves down as the panel grows
            public float FootFree;        // where the description may end while no buttons show (the Value line is below)
            public float FootButtons;     // ... and while the buttons show
            public Row[] Head;            // the rows of facts between the name and the effect list, in my order
            public float HeadY;           // where the first of them stands
            public int OtherRows = 1;     // how many head rows the game drew room for above what is not the effect list
        }
        // One box of a head row: where it starts, or the box it follows; DY for a thing that is not a text line.
        sealed class Cell
        {
            public string Name, After; public float X, Gap = 8f, DY;
            public Cell(string name, float x) { Name = name; X = x; }
            public Cell(string name, string after, float gap = 8f, float dy = 0f) { Name = name; After = after; Gap = gap; DY = dy; }
        }
        sealed class Row
        {
            public Cell[] Cells; public int Span = 1;
            public Row(params Cell[] cells) { Cells = cells; }
        }
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>(StringComparer.Ordinal)
        {
            ["DetailItemBase"] = new Kind
            {
                Lower = new[] { "n30", "Txt", "List", "text_1", "ListShanhai", "ListLetter", "n47", "ListTu1", "n50", "ListTu2" },
                Foot = new[] { "CostValue", "Learned" }, FootFree = 704f, FootButtons = 660f,
                HeadY = 158f, OtherRows = 1,
                Head = new[]
                {
                    new Row(new Cell("Num", 45f), new Cell("Cost2", 268f)),        // Owned: 0 | the slot a manual's art uses
                    new Row(new Cell("Condition", 45f)),                            // Required: Perception 18, Fist Technique 10
                    new Row(new Cell("Txt_3", 45f)),                                // Ability Bonus: Perception B, Physique C
                    new Row(new Cell("Txt_2", 45f)),                                // Damage Type: External (Single)
                    new Row(new Cell("Cost", 45f)) { Span = 2 },                    // the slots an internal skill provides
                },
            },
            ["DetailWeaponBase"] = new Kind
            {
                Lower = new[] { "n30", "Txt", "List" },
                Foot = new[] { "CostValue" }, FootFree = 704f, FootButtons = 660f,
                HeadY = 166f, OtherRows = 1,
                Head = new[]
                {
                    new Row(new Cell("Txt_gongjibeilv", 45f)),                      // Attack Multiplier: 1.25
                    new Row(new Cell("Txt_2", 45f)),                                // the martial arts it is for
                },
            },
            ["DetailKFBase"] = new Kind
            {
                Lower = new[] { "n11", "Txt", "List", "ListShanhaidefault", "ListShanhai" }, Sep = "n11",
                Foot = new string[0], FootFree = 896f, FootButtons = 820f,
                HeadY = 146f, OtherRows = 2,
                Head = new[]
                {
                    new Row(new Cell("n40", 40f), new Cell("Cost2", "n40", 10f), new Cell("Txt_cool", 345f)),               // Uses: slot | Cooldown: 3
                    new Row(new Cell("n39", 40f), new Cell("Cost", "n39", 10f)) { Span = 2 },                                // Provides: three slots on two rows
                    new Row(new Cell("Txt_2", 40f), new Cell("n28", 345f), new Cell("Preview", "n28", 6f, -6f)),            // Damage Type | Attack Range: Preview
                    new Row(new Cell("Txt_five", 40f)),                             // Five Elements: Water
                    new Row(new Cell("Txt_3", 40f)),                                // Ability Bonus: Strength C, Physique D
                },
            },
        };
        // The text boxes whose values tell that a panel shows something new (the cheap first test).
        static readonly HashSet<string> Tells = new HashSet<string>(StringComparer.Ordinal) { "Name", "Condition", "Num", "CostValue", "Txt_gongjibeilv", "KFN", "Txt_3", "Txt_five" };

        sealed class Made { public float x, y, w, h; }
        sealed class State
        {
            public GComponent Base;
            public Kind Kind;
            public readonly Dictionary<string, Made> Was = new Dictionary<string, Made>(StringComparer.Ordinal);
            public readonly Dictionary<string, Made> Left = new Dictionary<string, Made>(StringComparer.Ordinal);   // where my last pass left what lies under the "Owned" row
            public string Page;        // which of those boxes showed at the last pass: the panel's page (an item, a letter, a recipe ...)
            public AlignType CondAlign;
            public int DescSize;       // the size the game gave the description
            public int Passes;
            public int Budget;         // frames left in which a pass may ask for another one
            public float Off, LeftY;       // how far I moved the panel from where the game put it, and where that left it
            public float Nudge;            // the part of it that keeps the panel on the screen
            public float Top, K, PrevTop, PrevK;   // where the inside stood on the screen at the last pass, and its scale
        }

        static readonly Dictionary<IntPtr, State> Known = new Dictionary<IntPtr, State>();
        static readonly List<State> Due = new List<State>();
        static readonly List<KeyValuePair<GObject, GComponent>> Veiled = new List<KeyValuePair<GObject, GComponent>>();
        static readonly HashSet<string> Said = new HashSet<string>();
        static bool _on;
        public static int Grown { get; private set; }
        public static string Last { get; private set; } = "";

        internal static void Begin(Plugin plugin)
        {
            if (typeof(GObject).GetProperty("packageItem") == null) throw new MissingMemberException("GObject.packageItem");
            if (typeof(GComponent).GetMethod("GetChild", new[] { typeof(string) }) == null) throw new MissingMemberException("GComponent.GetChild");
            if (typeof(GTextField).GetProperty("align") == null) throw new MissingMemberException("GTextField.align");
            plugin.AddComponent<DetailPanelTick>();
            _on = true;
        }

        /// <summary>A value went into one of the panel's own text boxes: the panel shows something new.</summary>
        public static void Var(GTextField box, string name, string value)
        {
            if (!_on || box == null) return;
            try
            {
                var n = box.name;
                if (n == null || !Tells.Contains(n)) return;
                var p = box.parent;
                if (p == null) return;
                var pi = p.packageItem;
                if (pi != null && pi.name == "DetailKFSimpleBase") { if (Shanhai.F.Ok) Shanhai.TipVar(p); return; }      // the small panel of a fight
                if (pi == null || !Kinds.TryGetValue(pi.name ?? "", out var kind)) return;
                if (!Known.TryGetValue(p.Pointer, out var st))
                {
                    if (Known.Count > 64) Prune();
                    st = new State { Base = p, Kind = kind };
                    Snapshot(st);
                    Known[p.Pointer] = st;
                }
                if (st.Passes == 0) Due.Add(st);
                st.Passes = 3;                              // the list's rows and the text heights settle over the next frames
                st.Budget = Frames;
            }
            catch (Exception e) { Once(e); }
        }

        static void Snapshot(State st)
        {
            var b = st.Base;
            foreach (var n in st.Kind.Lower) Keep(st, n, b.GetChild(n));
            foreach (var n in st.Kind.Foot) Keep(st, n, b.GetChild(n));
            Keep(st, "Num", b.GetChild("Num"));
            var cond = b.GetChild("Condition");
            Keep(st, "Condition", cond);
            var ct = cond == null ? null : cond.TryCast<GTextField>();
            if (ct != null) st.CondAlign = ct.align;
            Keep(st, ".", b);
            var panel = b.parent;
            if (panel != null && panel.packageItem != null && (panel.packageItem.name ?? "").EndsWith("Panel", StringComparison.Ordinal) && panel.GetChild("BGroundaotu") != null)
            {
                Keep(st, "^", panel);
                Keep(st, "^BGroundaotu", panel.GetChild("BGroundaotu"));
                Keep(st, "^BtnPanel", panel.GetChild("BtnPanel"));
            }
        }

        static void Keep(State st, string key, GObject o)
        {
            if (o != null) st.Was[key] = new Made { x = o.x, y = o.y, w = o.width, h = o.height };
        }

        static bool Shown(GObject o)
        {
            // A box hidden by the game (by itself, by a group or by a page of its panel) is not in the display list.
            return o != null && o.visible && o.displayObject != null && o.displayObject.parent != null;
        }

        // A box that the game places per page of its panel (a gear) remembers a place it is moved to as that
        // page's place, and would come back to mine, not the game's, when the page shows again (an item after a
        // letter: each time 46 px higher). So my moves are kept out of that memory.
        static void XY(GObject o, float x, float y)
        {
            if (Math.Abs(o.x - x) <= 0.5f && Math.Abs(o.y - y) <= 0.5f) return;
            bool was = o._gearLocked;
            o._gearLocked = true;
            try { o.SetXY(x, y); } finally { o._gearLocked = was; }
        }

        static void Size(GObject o, float w, float h)
        {
            if (Math.Abs(o.width - w) <= 0.5f && Math.Abs(o.height - h) <= 0.5f) return;
            bool was = o._gearLocked;
            o._gearLocked = true;
            try { o.SetSize(w, h); } finally { o._gearLocked = was; }
        }

        /// <summary>Puts the head rows one under the other, each box at its place in its row, and says how many
        /// rows there are. The boxes get their size (one for all) from layout rules; here they only get a place.</summary>
        static int Head(State st)
        {
            var k = st.Kind;
            if (k.Head == null) return 0;
            var b = st.Base;
            int rows = 0;
            foreach (var row in k.Head)
            {
                bool any = false;
                foreach (var c in row.Cells) if (Shown(b.GetChild(c.Name))) { any = true; break; }
                if (!any) continue;
                float y = k.HeadY + rows * HeadStep;
                foreach (var c in row.Cells)
                {
                    var o = b.GetChild(c.Name);
                    if (!Shown(o)) continue;
                    float x = c.X;
                    if (c.After != null)
                    {
                        var before = b.GetChild(c.After);
                        if (before == null || !Shown(before)) continue;
                        x = before.x + WidthOf(before) + c.Gap;
                    }
                    XY(o, x, y + c.DY);
                    // the slot boxes are drawn at 0.9 in the item panel: their text is to be as large as the rows'
                    if (o.TryCast<GTextField>() == null && (Math.Abs(o.scaleX - 1f) > 0.001f || Math.Abs(o.scaleY - 1f) > 0.001f)) o.SetScale(1f, 1f);
                    if (c.Name == "Cost") Slots(o);
                    if (c.Name == "Preview")
                    {
                        // a button's word: the game writes its size (26) after the layout rules have run
                        var pc = o.TryCast<GComponent>();
                        var pt = pc == null ? null : pc.GetChild("title");
                        var ptf = pt == null ? null : pt.TryCast<GTextField>();
                        if (ptf != null) SetSizeOf(ptf, HeadSize);
                    }
                }
                rows += row.Span;
            }
            return rows;
        }

        // A label whose size a rule changed after its text was written keeps the box of the old size until
        // its text changes: the width of the letters is what counts.
        static float WidthOf(GObject o)
        {
            var t = o.TryCast<GTextField>();
            var tf = t == null ? null : t._textField;
            return tf == null ? o.width : Math.Min(o.width, tf.textWidth + 4f);
        }

        /// <summary>The three slots an internal skill provides (Common/CostGive): the first two in a row, the third
        /// under the second, each after its mark, by the widths the texts have (the boxes turn about their
        /// middle, so a place given before the number is written does not hold).</summary>
        static void Slots(GObject cost)
        {
            var c = cost.TryCast<GComponent>();
            if (c == null) return;
            GObject t1 = c.GetChild("Cost1"), t2 = c.GetChild("Cost2"), t3 = c.GetChild("Cost3"), m2 = c.GetChild("n7"), m3 = c.GetChild("n8");
            if (t1 == null || t2 == null || t3 == null) return;
            XY(t1, 22f, 0f);
            float x2 = 22f + WidthOf(t1) + 16f;
            if (m2 != null) XY(m2, x2, 6f);
            XY(t2, x2 + 21f, 0f);
            if (m3 != null) XY(m3, x2, HeadStep + 6f);
            XY(t3, x2 + 21f, HeadStep);
        }

        static float Content(GObject list)
        {
            var c = list.TryCast<GComponent>();
            if (c == null) return 0f;
            float max = 0f;
            int n = c.numChildren;
            for (int i = 0; i < n; i++)
            {
                var k = c.GetChildAt(i);
                if (k == null || !k.visible) continue;
                max = Math.Max(max, k.y + k.height);
            }
            return max;
        }

        /// <summary>Takes back what I moved the panel by, unless the game has put it somewhere else since.</summary>
        static void Home(State st, GComponent panel)
        {
            if (st.Off != 0f && Math.Abs(panel.y - st.LeftY) < 0.5f) panel.SetXY(panel.x, panel.y - st.Off);
            st.Off = 0f;
        }

        static void Shift(State st, GComponent panel, float by)
        {
            if (Math.Abs(by) < 0.01f) return;
            panel.SetXY(panel.x, panel.y + by);
            st.Off += by;
            st.LeftY = panel.y;
        }

        /// <summary>Where the upper edge of the panel's inside stands on the screen, and how many screen units one
        /// of its own is.</summary>
        static bool Measure(State st, out float top, out float k)
        {
            top = 0f; k = 0f;
            try
            {
                var root = GRoot.inst;
                var b = st.Base;
                if (b.height <= 1f) return false;
                var a = b.LocalToRoot(new Vector2(0f, 0f), root);
                var c = b.LocalToRoot(new Vector2(0f, b.height), root);
                top = a.y; k = (c.y - a.y) / b.height;
                return k > 0.01f;
            }
            catch { return false; }
        }

        /// <summary>Keeps a grown panel on the screen: its lower edge above the screen's, as long as its upper edge
        /// stays below <paramref name="headRoom"/> (or where the game put it, if that is higher). The panel is
        /// moved up by what hangs over, and goes back when it shows something short again.
        /// Returns by how much the panel is too high for that room, in its own measure. Measured on the panel's
        /// inside, in screen measure, because panels are shown at several scales.</summary>
        static float Place(State st, GComponent panel, float headRoom, bool grown)
        {
            try
            {
                st.Nudge = 0f;
                if (!grown) return 0f;
                Front(panel);
                if (!Measure(st, out float top, out float k)) { st.K = k; return 0f; }
                st.Top = top; st.K = k;
                float bottom = top + st.Base.height * k;
                float lo = Math.Min(headRoom, top), hi = Math.Min(GRoot.inst.height, Floor(panel)) - Margin;
                float move = 0f, over = 0f;
                if (bottom > hi)
                {
                    move = Math.Max(hi - bottom, lo - top);          // up, but not past the room at the top
                    over = Math.Max(0f, bottom + move - hi);
                }
                if (Math.Abs(move) > 0.5f)
                {
                    float per = panel.scaleY > 0.01f ? k / panel.scaleY : k;      // screen units per unit of the panel's place
                    st.Nudge = move / per;
                    Shift(st, panel, st.Nudge);
                }
                return over / k;
            }
            catch (Exception e) { Once(e); return 0f; }
        }

        /// <summary>On the martial arts page the panel beside the mouse lies under the filter tabs and under the row
        /// of equipped arts; the room between them holds the game's own panel, not a grown one (the last lines of
        /// the longest description lay behind the row). A grown panel is drawn in front of both.</summary>
        static void Front(GComponent panel)
        {
            try
            {
                if (!(panel.name ?? "").EndsWith("Roll", StringComparison.Ordinal)) return;
                var par = panel.parent;
                if (par == null) return;
                var bar = par.GetChild("KFItem");
                if (bar == null) return;
                int a = par.GetChildIndex(panel), b = par.GetChildIndex(bar);
                if (a >= 0 && b > a) par.SetChildIndex(panel, b);
            }
            catch (Exception e) { Once(e); }
        }

        /// <summary>The height on the screen a grown panel must end above: in a shop the row of buttons under the
        /// two lists (Trade, Back), which the panel beside the mouse would lie on; elsewhere nothing but the
        /// edge of the screen.</summary>
        static float Floor(GComponent panel)
        {
            try
            {
                for (var p = panel.parent; p != null; p = p.parent)
                {
                    var pi = p.packageItem;
                    if (pi == null || pi.owner == null || pi.owner.name != "Shop") continue;
                    var c = p.TryCast<GComponent>();
                    var btn = c == null ? null : c.GetChild("Btn1");
                    if (btn == null && c != null)
                    {
                        // the panel beside the mouse hangs in the shop's outer component, the buttons in its main panel
                        var mo = c.GetChild("MainPanel");
                        var main = mo == null ? null : mo.TryCast<GComponent>();
                        btn = main == null ? null : main.GetChild("Btn1");
                    }
                    if (btn == null) continue;
                    return btn.LocalToRoot(new Vector2(0f, 0f), GRoot.inst).y;
                }
            }
            catch (Exception e) { Once(e); }
            return float.MaxValue;
        }

        /// <summary>Give the description the room down to the foot and grow the panel by <paramref name="want"/>, or by
        /// as much of it as keeps the panel on the screen. Returns the growth that stands.</summary>
        static float Fit(State st, GComponent panel, GObject txt, Made mt, float top, float foot, float want, float headRoom)
        {
            float grow = want;
            Size(txt, mt.w, Math.Max(40f, foot + grow - top));
            Foot_(st, panel, grow);
            if (panel == null) return grow;
            float o = Place(st, panel, headRoom, grow > 0.5f);
            if (o <= 0.5f || grow <= 0.5f) return grow;
            grow = Math.Max(0f, grow - o);
            Size(txt, mt.w, Math.Max(40f, foot + grow - top));
            Foot_(st, panel, grow);
            Place(st, panel, headRoom, grow > 0.5f);
            return grow;
        }

        static float Shrink(GTextField tt, ref int size, int least, float room, float desc)
        {
            while (desc > room + 0.5f && size > least)
            {
                SetSizeOf(tt, --size);
                desc = tt._textField.textHeight + 6f;
            }
            return desc;
        }

        static void SetSizeOf(GTextField t, int size)
        {
            var fmt = t.textFormat;
            if (fmt.size == size) return;
            Layout.HoldAt(t, size);
            fmt.size = size;
            t.textFormat = fmt;
        }

        /// <summary>The panel has pages (an item with effects, a letter or book page, a recipe, a Shanhai record)
        /// and the game puts the line and the description elsewhere on some of them (below a letter's list, which is higher
        /// than an effect list). So "where the game made it" is asked again whenever the page changes: a
        /// box the game has moved or sized since my last pass is taken as it stands now; one that still stands
        /// as I left it was not touched by the game, so its known place holds.</summary>
        static void Page(State st)
        {
            var b = st.Base;
            var sb = new System.Text.StringBuilder();
            foreach (var n in st.Kind.Lower) sb.Append(Shown(b.GetChild(n)) ? '1' : '0');
            var page = sb.ToString();
            if (page == st.Page) return;
            st.Page = page;
            foreach (var n in st.Kind.Lower)
            {
                var o = b.GetChild(n);
                if (o == null) continue;
                st.Left.TryGetValue(n, out var l);
                st.Was.TryGetValue(n, out var w);
                var m = new Made { x = o.x, y = o.y, w = o.width, h = o.height };
                if (l != null && w != null)
                {
                    if (Math.Abs(o.x - l.x) < 0.5f && Math.Abs(o.y - l.y) < 0.5f) { m.x = w.x; m.y = w.y; }
                    if (Math.Abs(o.width - l.w) < 0.5f && Math.Abs(o.height - l.h) < 0.5f) { m.w = w.w; m.h = w.h; }
                }
                st.Was[n] = m;
            }
        }

        static void Leave(State st)
        {
            var b = st.Base;
            foreach (var n in st.Kind.Lower)
            {
                var o = b.GetChild(n);
                if (o != null) st.Left[n] = new Made { x = o.x, y = o.y, w = o.width, h = o.height };
            }
        }

        static void Relayout(State st)
        {
            var b = st.Base;
            Page(st);
            int rows = Head(st);
            float dy = st.Kind.Head == null ? 0f : (rows - st.Kind.OtherRows) * HeadStep;
            foreach (var n in st.Kind.Lower)
            {
                var o = b.GetChild(n);
                if (o != null && st.Was.TryGetValue(n, out var m)) XY(o, m.x, m.y + dy);
            }
            var panel = st.Was.ContainsKey("^") ? b.parent : null;
            var list = b.GetChild("List");
            var txt = b.GetChild("Txt");
            var sep = b.GetChild(st.Kind.Sep);
            GTextField tt = null;
            if (txt != null)
            {
                var tc = txt.TryCast<GComponent>();
                var title = tc == null ? null : tc.GetChild("title");
                tt = title == null ? null : title.TryCast<GTextField>();
                if (tt != null)
                {
                    if (st.DescSize == 0) st.DescSize = Layout.FontSizeOf(tt) ?? tt.textFormat.size;      // a rule may make the description smaller than the game did
                    SetSizeOf(tt, st.DescSize);
                }
            }
            // An art with element lines shows two other lists in the place of the effect list (see Shanhai.cs).
            GObject shd = b.GetChild("ListShanhaidefault"), sh = b.GetChild("ListShanhai");
            bool shan = Shanhai.F.Ok && st.Kind.Head != null && shd != null && sh != null && !Shown(list) && (Shown(shd) || Shown(sh))
                && st.Was.ContainsKey("ListShanhaidefault") && st.Was.ContainsKey("ListShanhai");
            if (!((Shown(list) || shan) && Shown(txt) && sep != null && st.Was.TryGetValue("List", out var ml)
                && st.Was.TryGetValue("Txt", out var mt) && st.Was.TryGetValue(st.Kind.Sep, out var ms)))
            {
                Foot_(st, panel, dy);          // another kind of panel (a recipe, a letter): only the row moves it
                if (panel != null) Place(st, panel, HeadRoom, dy > 0.5f);
                return;
            }
            // Since the text is smaller than the game's (2026-11-30) the blocks follow each other instead of
            // standing where the game drew room for five large rows: the rows of the list closer, no empty row
            // above the list, the line right under its last row, the description under the line, and a panel
            // that is free to (a pinned one, the one in a shop) as high as what it holds.
            // the effect list starts right under the last head row, wherever the game drew it
            float pull = st.Kind.Head == null ? 0f : ml.y + dy - (st.Kind.HeadY + rows * HeadStep + HeadGap);
            float need;
            if (shan)
            {
                // the plain rows, then the element rows, each list as high as its rows
                Shanhai.Changed = false;
                float y0 = ml.y + dy - pull, y = y0;
                var md = st.Was["ListShanhaidefault"]; var mh = st.Was["ListShanhai"];
                if (Shown(shd))
                {
                    float h = Shanhai.Plain(shd);
                    XY(shd, md.x, y); Size(shd, md.w, h + 2f);
                    y += h + 6f;
                }
                if (Shown(sh))
                {
                    float h = Shanhai.Rows(sh);
                    XY(sh, mh.x, y); Size(sh, mh.w, h + 2f);
                    y += h + 2f;
                }
                need = y - y0;
                if (Shanhai.Changed && st.Budget > 0 && st.Passes < 3) st.Passes = 3;      // the lines break anew in their new width: look again
            }
            else
            {
                var gl = list.TryCast<GList>();
                if (gl != null && gl.lineGap > RowGap) gl.lineGap = RowGap;
                need = Content(list);
            }
            float shift = need + 4f - ml.h;                         // the list as high as its rows, fewer or more than five
            float top = mt.y + dy - pull + shift;
            float foot = panel != null && Shown(panel.GetChild("BtnPanel")) ? st.Kind.FootButtons : st.Kind.FootFree;
            float desc = tt == null ? 0f : Math.Max(tt.height, tt._textField.textHeight) + 6f;
            if (!shan)
            {
                XY(list, ml.x, ml.y + dy - pull);
                Size(list, ml.w, Math.Max(1f, ml.h + shift));
            }
            XY(sep, ms.x, ms.y + dy - pull + shift);
            XY(txt, mt.x, top);
            float least = Free(st, panel) && st.Was.TryGetValue(".", out var mb0) ? -(1f - MostShrink) * mb0.h : 0f;
            float grow = Fit(st, panel, txt, mt, top, foot, Math.Min(Math.Max(least, top + desc - foot), MostGrow), HeadRoom);
            // Still too long for the room there is (the game's longest descriptions): somewhat smaller letters first,
            // then the panel may reach up to the edge of the screen, then the smallest letters.
            float room = foot + grow - top;
            int size = st.DescSize;
            if (tt != null && desc > room + 0.5f)
            {
                desc = Shrink(tt, ref size, Math.Min(MidText, size), room, desc);
                if (desc > room + 0.5f)
                {
                    grow = Fit(st, panel, txt, mt, top, foot, Math.Min(Math.Max(least, top + desc - foot), MostGrow), Margin);
                    room = foot + grow - top;
                    desc = Shrink(tt, ref size, Math.Min(SmallestText, size), room, desc);
                    if (desc > room + 0.5f)
                    {
                        // Even so it does not fit and its end is reached with the wheel: then the panel need not
                        // lie under the row of icons, which hid the two badges of its head.
                        grow = Fit(st, panel, txt, mt, top, foot, Math.Min(Math.Max(least, top + desc - foot), MostGrow), HeadRoom);
                        room = foot + grow - top;
                    }
                }
            }
            Veil(panel, grow);
            Last = (shan ? "element rows, " : "") + $"list {need:0} of {ml.h:0}, description {desc:0} in {room:0} at size {size}, head rows {rows}, pulled up {pull:0}, grown by {grow:0}, top at {st.Top:0}, scale {st.K:0.00}, moved {st.Nudge:0}";
        }

        /// <summary>May this panel be shorter than the game drew it? A pinned one (DetailItem, DetailKF) and the
        /// one beside the mouse in a shop float over the screen. The one beside the mouse on the character pages
        /// (DetailItemRoll, DetailKFRoll, DetailFixItem; shown at 0.65 to 0.8) lies in a frame drawn for it,
        /// which would show below a shorter panel.</summary>
        static bool Free(State st, GComponent panel)
        {
            if (panel == null) return false;
            try
            {
                var n = panel.name ?? "";
                if (!n.EndsWith("Roll", StringComparison.Ordinal) && n != "DetailFixItem") return true;
                for (var p = panel.parent; p != null; p = p.parent)
                {
                    var pi = p.packageItem;
                    if (pi != null && pi.owner != null && pi.owner.name == "Shop") return true;
                }
            }
            catch (Exception e) { Once(e); }
            return false;
        }

        /// <summary>The martial arts page draws the frame of the panel beside the mouse (n48) right behind the
        /// pinned panel. The game's pinned panel covers it but for a strip at the right; a shorter one would show
        /// its upper and lower edge as a second frame. So the frame is hidden while a shorter pinned panel shows.</summary>
        static void Veil(GComponent panel, float grow)
        {
            if (panel == null || grow > -0.5f || panel.name != "DetailKF") return;
            try
            {
                var page = panel.parent;
                var mo = page == null ? null : page.GetChild("MainPanel");
                var main = mo == null ? null : mo.TryCast<GComponent>();
                var frame = main == null ? null : main.GetChild("n48");
                if (frame == null || !frame.visible) return;
                frame.visible = false;
                Veiled.Add(new KeyValuePair<GObject, GComponent>(frame, panel));
            }
            catch (Exception e) { Once(e); }
        }

        static void Unveil()
        {
            for (int i = Veiled.Count - 1; i >= 0; i--)
            {
                var f = Veiled[i].Key; var p = Veiled[i].Value;
                bool gone;
                try { gone = p == null || p.isDisposed || !Shown(p); } catch { gone = true; }
                if (!gone) continue;
                try { if (f != null && !f.isDisposed) f.visible = true; } catch { }
                Veiled.RemoveAt(i);
            }
        }

        /// <summary>The foot of the panel (Value, Learned, the buttons) and its frame, lower by what the panel grew.</summary>
        static void Foot_(State st, GComponent panel, float grow)
        {
            var b = st.Base;
            foreach (var n in st.Kind.Foot)
            {
                var o = b.GetChild(n);
                if (o != null && st.Was.TryGetValue(n, out var m)) XY(o, m.x, m.y + grow);
            }
            if (!st.Was.TryGetValue(".", out var mb)) return;
            Size(b, mb.w, mb.h + grow);
            if (panel == null) return;
            // A change of size moves a box that is held by its middle (the inside, the frame and the panel itself
            // are): each is put back, so that the panel grows downwards from where the game placed it.
            XY(b, mb.x, mb.y);
            var mp = st.Was["^"];
            var bg = panel.GetChild("BGroundaotu");
            if (bg != null && st.Was.TryGetValue("^BGroundaotu", out var mg)) { Size(bg, mg.w, mg.h + grow); XY(bg, mg.x, mg.y); }
            Home(st, panel);
            if (Math.Abs(panel.height - (mp.h + grow)) > 0.5f)
            {
                float px = panel.x, py = panel.y;
                panel.SetSize(mp.w, mp.h + grow);
                XY(panel, px, py);
                XY(b, mb.x, mb.y);
                if (bg != null && st.Was.TryGetValue("^BGroundaotu", out var mg2)) XY(bg, mg2.x, mg2.y);
                if (grow > 0.5f) Grown++;
            }
            // A panel shown smaller than drawn (the one beside the mouse, at 0.7 or 0.8, and every panel while it
            // grows in) is scaled about its middle, so its upper edge on the screen moves with its height: the
            // panel is lifted by that much, and the edge stays where the game put it.
            float sc = panel.scaleY, pv = panel.pivotY;
            if (Math.Abs(grow) > 0.5f && pv > 0.001f)
                Shift(st, panel, panel.pivotAsAnchor ? pv * grow * sc : -pv * grow * (1f - sc));
            var btn = panel.GetChild("BtnPanel");
            if (btn != null && st.Was.TryGetValue("^BtnPanel", out var mk)) XY(btn, mk.x, mk.y + grow);
        }

        internal static void Flush()
        {
            if (!_on) return;
            if (Shanhai.F.Ok) { try { Shanhai.Flush(); } catch (Exception e) { Compat.Fail(Shanhai.F, e); } }
            if (Veiled.Count > 0) Unveil();
            if (Due.Count == 0) return;
            for (int i = Due.Count - 1; i >= 0; i--)
            {
                var st = Due[i];
                try
                {
                    if (st.Base == null || st.Base.isDisposed) st.Passes = 0;
                    else
                    {
                        Relayout(st);
                        Leave(st);
                        st.Passes--;
                        // While the panel still moves or grows in, what was measured is not yet where it will stand.
                        if (st.Budget-- > 0 && (Math.Abs(st.Top - st.PrevTop) > 0.5f || Math.Abs(st.K - st.PrevK) > 0.002f) && st.Passes < 2) st.Passes = 2;
                        st.PrevTop = st.Top; st.PrevK = st.K;
                    }
                }
                catch (Exception e) { st.Passes = 0; Once(e); }
                if (st.Passes <= 0) Due.RemoveAt(i);
            }
        }

        static void Prune()
        {
            var dead = new List<IntPtr>();
            foreach (var kv in Known)
            {
                bool gone;
                try { gone = kv.Value.Base == null || kv.Value.Base.isDisposed; } catch { gone = true; }
                if (gone) dead.Add(kv.Key);
            }
            foreach (var k in dead) Known.Remove(k);
        }

        static void Once(Exception e)
        {
            var root = e.InnerException ?? e;
            if (Said.Add(root.GetType().Name + root.Message)) Plugin.L.LogWarning("detail-panel: " + root.GetType().Name + ": " + root.Message);
            Compat.Fail("detail-panel", e);
        }
    }

    public class DetailPanelTick : MonoBehaviour
    {
        public DetailPanelTick(IntPtr ptr) : base(ptr) { }
        static readonly Feature F = Compat.Get("detail-panel");
        void LateUpdate() { if (!F.Ok) return; long t = Perf.Start(); try { DetailPanel.Flush(); } catch (Exception e) { Compat.Fail(F, e); } Perf.Stop(Perf.Detail, t); }
    }
}
