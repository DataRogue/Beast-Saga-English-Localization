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
    ///   - two or more requirements ("Perception 128, Fist Technique 60") get a row of their own under "Owned";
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
        const float RowStep = 36f;        // one more row under "Owned"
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
            public string[] Between;      // rows the game may show between the head and the effect list ...
            public float Pull;            // ... and how far the list moves up while none of them shows
        }
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>(StringComparer.Ordinal)
        {
            ["DetailItemBase"] = new Kind
            {
                Lower = new[] { "n30", "Txt", "List", "text_1", "ListShanhai", "ListLetter", "Txt_2", "Txt_3", "n47", "ListTu1", "n50", "ListTu2" },
                Foot = new[] { "CostValue", "Learned" }, FootFree = 704f, FootButtons = 660f,
                Between = new[] { "Txt_2", "Txt_3", "text_1" }, Pull = 26f,
            },
            ["DetailWeaponBase"] = new Kind
            {
                Lower = new[] { "n30", "Txt", "List" },
                Foot = new[] { "CostValue" }, FootFree = 704f, FootButtons = 660f,
            },
            ["DetailKFBase"] = new Kind
            {
                Lower = new[] { "n11", "Txt", "List", "ListShanhaidefault", "ListShanhai" }, Sep = "n11",
                Foot = new string[0], FootFree = 896f, FootButtons = 820f,
                Between = new[] { "Txt_3" }, Pull = 30f,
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
            public bool Own;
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
                if (pi == null || !Kinds.TryGetValue(pi.name ?? "", out var kind)) return;
                if (!Known.TryGetValue(p.Pointer, out var st))
                {
                    if (Known.Count > 64) Prune();
                    st = new State { Base = p, Kind = kind };
                    Snapshot(st);
                    Known[p.Pointer] = st;
                }
                if (n == "Condition")
                {
                    st.Own = value != null && value.IndexOf(", ", StringComparison.Ordinal) >= 0;
                    PlaceCondition(st, box, st.Own);       // now, so that the size groups measure the box as it will stand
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

        static void PlaceCondition(State st, GTextField box, bool own)
        {
            if (!st.Was.TryGetValue("Condition", out var m)) return;
            if (own && st.Was.TryGetValue("Num", out var num))
            {
                float right = m.x + m.w;                       // the row's right end as the game made it
                Size(box, right - num.x, m.h);
                XY(box, num.x, m.y + RowStep);
                if (box.align != AlignType.Left) box.align = AlignType.Left;
            }
            else
            {
                Size(box, m.w, m.h);
                XY(box, m.x, m.y);
                if (box.align != st.CondAlign) box.align = st.CondAlign;
            }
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
            var cond = b.GetChild("Condition");
            bool own = st.Own && Shown(cond);
            var ct = cond == null ? null : cond.TryCast<GTextField>();
            if (ct != null) PlaceCondition(st, ct, own);
            float dy = own ? RowStep : 0f;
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
            if (!(Shown(list) && Shown(txt) && sep != null && st.Was.TryGetValue("List", out var ml)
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
            var gl = list.TryCast<GList>();
            if (gl != null && gl.lineGap > RowGap) gl.lineGap = RowGap;
            float need = Content(list);
            float pull = 0f;
            if (!own && st.Kind.Between != null)
            {
                pull = st.Kind.Pull;
                foreach (var n in st.Kind.Between) if (Shown(b.GetChild(n))) { pull = 0f; break; }
            }
            float shift = need + 4f - ml.h;                         // the list as high as its rows, fewer or more than five
            float top = mt.y + dy - pull + shift;
            float foot = panel != null && Shown(panel.GetChild("BtnPanel")) ? st.Kind.FootButtons : st.Kind.FootFree;
            float desc = tt == null ? 0f : Math.Max(tt.height, tt._textField.textHeight) + 6f;
            XY(list, ml.x, ml.y + dy - pull);
            Size(list, ml.w, Math.Max(1f, ml.h + shift));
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
                }
            }
            Veil(panel, grow);
            Last = $"list {need:0} of {ml.h:0}, description {desc:0} in {room:0} at size {size}, own row {own}, pulled up {pull:0}, grown by {grow:0}, top at {st.Top:0}, scale {st.K:0.00}, moved {st.Nudge:0}";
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
        }
    }

    public class DetailPanelTick : MonoBehaviour
    {
        public DetailPanelTick(IntPtr ptr) : base(ptr) { }
        void LateUpdate() { DetailPanel.Flush(); }
    }
}
