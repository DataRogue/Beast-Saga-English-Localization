using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FairyGUI;

namespace BeastSagaEN
{
    /// <summary>
    /// Layout rules as data, one per text box, matched on the end of its UI path
    /// (the same path the logs print). Every value is absolute, so applying a rule
    /// twice changes nothing. layout.json:
    ///   { "rules": [ { "path": "&lt;Options/LanguagePanel&gt; > n6", "x": -70, "note": "why" } ] }
    /// Fields: x, y, width, height, fontSize, autoSize (None|Both|Height|Shrink|Ellipsis),
    /// singleLine, align (left|center|right), valign (top|middle|bottom), inset (a margin left and right inside the parent, for a
    /// title box that was made as wide as its button and so runs over the button's frame).
    /// insetLeft (a margin at the left only, where a badge lies over the start of the box).
    /// "group": boxes whose rules carry the same word share one text size, wherever they sit (SizeMatch).
    /// A rule can also change the wording in its box: "text" replaces what would be shown, and with
    /// "whenText" only when that is exactly the text on its way in (one Chinese word, two English ones).
    /// "find" and "put" change one piece inside whatever text comes (a separator the game glues in itself).
    /// "words": { "River": "Jianghu", ... } replaces each of these whole texts by its own word (a set of badges);
    /// like "text", such a rule may sit beside a layout rule for the same box. "tips" gives, for the same texts,
    /// the whole name that is shown in a small box while the mouse is on the badge (Tip.cs).
    /// "parentHeight": the height of the panel the box lies in (a scroll area around one text).
    /// "listHeight": the list the box's item lies in may grow to this height when its items need more
    /// than the height it was made with (the quest tracker, whose English steps are longer).
    /// "breakOver": a name longer than this many letters is broken into two lines at the space nearest its
    /// middle, never before a number that ends it ("Tools" / "Sharpened 1"). The game's own line ends leave such
    /// a number alone on the second line.
    /// "wrapOver": a one-line box that is as wide as its text (a tooltip) is broken into lines of about equal
    /// length once its text is wider than this, and the component around it becomes as high as the lines.
    /// "parent": { x, y, width, height, scale } for the component the box lies in (a wider button, a larger badge).
    /// "follower": the box beside this one (by name) is put where this text ends, "gap" px behind it. The design
    /// gives a label and its number two fixed places, which fits two or three characters and no English word.
    /// "listFit": the list that holds this box's row is made as wide as the longest text of its rows needs (the
    /// box's x, the text, and this many px behind it), never narrower than it was. The rows and their back panels
    /// follow the list. For a list of names the design sized for three characters (the targets of a skill).
    /// "arrange": a named arrangement of the panel around the box, for what no field here says (Arrange.cs).
    /// "baseline": this text stands on the baseline of the text box beside it (by name); "baselineAt": on a line at
    /// this height in its parent. The game places boxes by their upper edge or their middle, so a small text beside
    /// a large one stands higher than it; one Chinese label size per row never showed that.
    /// "also": [ { name, x, y, width, height, scale } ] for boxes beside the text (the ring around a badge's word).
    /// A "*" in a path stands for the rest of one name: "&lt;RoleInfo/Label1&gt; > T*" is one rule for T0 to T5.
    /// "endBefore": names of boxes beside this one; while one of them shows, the box (which needs a "width")
    /// ends left of it (round tags that lie over the right end of a name).
    /// </summary>
    internal static class Layout
    {
        /// <summary>A rule fits a box whose path ends with the rule's path. One "*" in the rule stands for the
        /// rest of one name ("&lt;RoleInfo/Label1&gt; > T*" fits T0 to T5, never a box deeper down).</summary>
        static bool Fits(string path, string rule)
        {
            int star = rule.IndexOf('*');
            if (star < 0) return path.EndsWith(rule, StringComparison.Ordinal);
            string head = rule.Substring(0, star), tail = rule.Substring(star + 1);
            if (path.Length < head.Length + tail.Length || !path.EndsWith(tail, StringComparison.Ordinal)) return false;
            string front = path.Substring(0, path.Length - tail.Length);
            int at = front.LastIndexOf(head, StringComparison.Ordinal);
            if (at < 0) return false;
            string mid = front.Substring(at + head.Length);
            return mid.IndexOf('>') < 0 && mid.IndexOf('<') < 0 && mid.IndexOf(' ') < 0;
        }

        public sealed class Rule
        {
            public string path { get; set; }
            public float? x { get; set; }
            public float? y { get; set; }
            public float? width { get; set; }
            public float? height { get; set; }
            public float? inset { get; set; }       // x = inset, width = the parent's width less twice the inset
            public float? insetLeft { get; set; }   // x = insetLeft, the right edge stays at the parent's (a badge lies over the left end)
            public int? fontSize { get; set; }
            public string autoSize { get; set; }
            public bool? singleLine { get; set; }
            public string align { get; set; }
            public string valign { get; set; }      // top | middle | bottom: where the lines stand in a box higher than they are
            public string whenText { get; set; }
            public string text { get; set; }
            public string find { get; set; }        // a piece of the text on its way in ...
            public string put { get; set; }         // ... and what stands there instead
            public Dictionary<string, string> words { get; set; }   // whole texts on their way in and what stands there instead (a set of badges)
            public Dictionary<string, string> tips { get; set; }    // for the same texts: the whole name, shown while the mouse is on the box
            public Dictionary<string, string> icons { get; set; }   // for the same texts: a picture of art/badges shown instead of the word
            public float? iconSize { get; set; }                    // the picture's side, in the measure of the component the box lies in
            public float? parentHeight { get; set; } // the height of the panel the box lies in (a scroll area that shows too few lines)
            public float? listHeight { get; set; }  // the list around the box's item grows with its items, up to this height
            public int? listGap { get; set; }       // the room between two rows of that list
            public int? listColumnGap { get; set; } // the room between two items side by side in that list (a row of tags)
            public float? listScale { get; set; }   // that list drawn larger or smaller (its frames and its text together)
            public float? listX { get; set; }       // ... and where it then stands
            public float? listY { get; set; }
            public int? letterSpacing { get; set; } // the room between two letters (the game spaces some labels out for one Chinese word)
            public string[] endBefore { get; set; } // while one of these boxes beside it shows, the box ends left of it
            public string group { get; set; }       // boxes whose rules carry the same word share one text size (SizeMatch)
            public int? breakOver { get; set; }     // a name longer than this is broken in two near its middle
            public float? wrapOver { get; set; }    // a one-line tooltip wider than this is broken into lines
            public Edit parent { get; set; }        // the component the box lies in: its place, size or scale
            public Edit[] also { get; set; }        // boxes beside the text (by "name"): a ring drawn for one character
            public string follower { get; set; }    // the box beside this one that starts where this text ends (a number after its label)
            public float? gap { get; set; }         // ... and how far behind it (6 when not given)
            public float? listFit { get; set; }     // the list this row lies in becomes as wide as its longest text needs, plus this many px
            public string arrange { get; set; }     // a named arrangement of the panel around the box (Arrange.cs)
            public string baseline { get; set; }    // the text box beside this one (by name) whose baseline this text stands on
            public float? baselineAt { get; set; }  // ... or the height in the parent at which its baseline stands
            public string note { get; set; }
        }

        /// <summary>A place, a size or a scale for the component a text box lies in: a button made wider for an
        /// English word, a round badge drawn for one character made larger.</summary>
        public sealed class Edit
        {
            public float? x { get; set; }
            public float? y { get; set; }
            public float? width { get; set; }
            public float? height { get; set; }
            public float? scale { get; set; }
            public string name { get; set; }        // in "also": the box beside the text that is meant
        }

        static void Place(GObject o, Edit e)
        {
            if (e.scale.HasValue && (Math.Abs(o.scaleX - e.scale.Value) > 0.001f || Math.Abs(o.scaleY - e.scale.Value) > 0.001f)) o.SetScale(e.scale.Value, e.scale.Value);
            if (e.width.HasValue || e.height.HasValue)
            {
                float w = e.width ?? o.width, h = e.height ?? o.height;
                if (Math.Abs(w - o.width) > 0.5f || Math.Abs(h - o.height) > 0.5f) o.SetSize(w, h);
            }
            if (e.x.HasValue || e.y.HasValue)
            {
                float x = e.x ?? o.x, y = e.y ?? o.y;
                if (Math.Abs(x - o.x) > 0.5f || Math.Abs(y - o.y) > 0.5f) o.SetXY(x, y);
            }
        }

        sealed class RuleFile { public List<Rule> rules { get; set; } }

        // rules by the name of the text box itself, the cheap first test
        static readonly Dictionary<string, List<Rule>> ByName = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);
        static readonly Dictionary<string, List<Rule>> Grouped = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);
        static readonly Dictionary<string, List<Rule>> Ending = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);
        public static int Count { get; private set; }
        static int Rewordings;
        // rules whose last name holds a "*" (T* for T0 to T5): merged into a box name's list the first time the name is asked for
        static readonly List<KeyValuePair<string, Rule>> Wild = new List<KeyValuePair<string, Rule>>();
        static readonly Dictionary<Rule, int> Order = new Dictionary<Rule, int>();
        static readonly Dictionary<string, List<Rule>> Named = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);

        static bool RulesFor(string name, out List<Rule> list)
        {
            if (Wild.Count == 0) return ByName.TryGetValue(name, out list);
            if (Named.TryGetValue(name, out list)) return list != null;
            ByName.TryGetValue(name, out var own);
            List<Rule> all = null;
            foreach (var w in Wild)
            {
                int star = w.Key.IndexOf('*');
                string head = w.Key.Substring(0, star), tail = w.Key.Substring(star + 1);
                if (name.Length < head.Length + tail.Length || !name.StartsWith(head, StringComparison.Ordinal) || !name.EndsWith(tail, StringComparison.Ordinal)) continue;
                if (all == null) all = own == null ? new List<Rule>() : new List<Rule>(own);
                all.Add(w.Value);
            }
            if (all != null) all.Sort((a, b) => Order[a].CompareTo(Order[b]));      // the first rule in the file that fits wins
            Named[name] = list = all ?? own;
            return list != null;
        }

        public static void Load(string file)
        {
            if (!File.Exists(file)) throw new FileNotFoundException("no layout.json", file);
            var opts = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var parsed = JsonSerializer.Deserialize<RuleFile>(File.ReadAllText(file), opts);
            if (parsed == null || parsed.rules == null) return;
            foreach (var r in parsed.rules)
            {
                if (string.IsNullOrWhiteSpace(r.path)) continue;
                int cut = r.path.LastIndexOf(" > ", StringComparison.Ordinal);
                var last = cut < 0 ? r.path : r.path.Substring(cut + 3);
                int lt = last.IndexOf('<');
                var name = lt < 0 ? last : last.Substring(0, lt);
                Order[r] = Count;
                if (name.IndexOf('*') >= 0) Wild.Add(new KeyValuePair<string, Rule>(name, r));
                else
                {
                    if (!ByName.TryGetValue(name, out var list)) ByName[name] = list = new List<Rule>();
                    list.Add(r);
                }
                if (!string.IsNullOrEmpty(r.group))
                {
                    if (!Grouped.TryGetValue(name, out var gl)) Grouped[name] = gl = new List<Rule>();
                    gl.Add(r);
                }
                if (r.endBefore != null && r.endBefore.Length > 0)
                {
                    if (!Ending.TryGetValue(name, out var el)) Ending[name] = el = new List<Rule>();
                    el.Add(r);
                }
                Count++;
                if (r.text != null || r.find != null || r.words != null || r.breakOver.HasValue) Rewordings++;
            }
            Compat.Note($"layout rules: {Count}");
        }

        // Boxes with "endBefore": the game shows or hides the boxes beside them after it has set the text,
        // so they are measured once more at the end of the frame.
        static readonly Dictionary<IntPtr, KeyValuePair<GTextField, Rule>> Later = new Dictionary<IntPtr, KeyValuePair<GTextField, Rule>>();
        public static int Ended { get; private set; }

        internal static void Begin(Plugin plugin)
        {
            if (typeof(GObject).GetProperty("displayObject") == null) throw new MissingMemberException("GObject.displayObject");
            plugin.AddComponent<LayoutTick>();
        }

        // Lists with "listHeight": the game fills their items piece by piece and adds and removes items at
        // any time, so the few lists that have the rule are measured at the end of every frame.
        sealed class Grown { public GList list; public GComponent panel; public float made; public float most; }
        static readonly Dictionary<IntPtr, Grown> Growing = new Dictionary<IntPtr, Grown>();
        static readonly List<IntPtr> Gone = new List<IntPtr>();

        // The game sets an item's text before it puts the item into its list, so the list is looked for at
        // the end of the frame, and for a few frames more.
        sealed class Asked { public GTextField box; public Rule r; public int tries; }
        static readonly Dictionary<IntPtr, Asked> Asking = new Dictionary<IntPtr, Asked>();

        static void FindLists()
        {
            foreach (var kv in Asking)
            {
                var a = kv.Value;
                try
                {
                    if (a.box == null || a.box.isDisposed || ++a.tries > 60) { Gone.Add(kv.Key); continue; }
                    var item = a.box.parent;
                    if (item == null || item.parent == null) continue;
                    var list = item.parent.TryCast<GList>();
                    if (list != null && a.r.listHeight.HasValue && !Growing.ContainsKey(list.Pointer))
                    {
                        var panel = list.parent;
                        bool same = panel != null && Math.Abs(panel.height - list.height) < 1f;
                        Growing[list.Pointer] = new Grown { list = list, panel = same ? panel : null, made = list.height, most = a.r.listHeight.Value };
                    }
                    if (list != null)
                    {
                        if (a.r.listGap.HasValue && list.lineGap != a.r.listGap.Value) list.lineGap = a.r.listGap.Value;
                        if (a.r.listColumnGap.HasValue && list.columnGap != a.r.listColumnGap.Value) list.columnGap = a.r.listColumnGap.Value;
                        if (a.r.listScale.HasValue && Math.Abs(list.scaleX - a.r.listScale.Value) > 0.001f) list.SetScale(a.r.listScale.Value, a.r.listScale.Value);
                        if (a.r.listX.HasValue || a.r.listY.HasValue)
                        {
                            float lx = a.r.listX ?? list.x, ly = a.r.listY ?? list.y;
                            if (Math.Abs(lx - list.x) > 0.5f || Math.Abs(ly - list.y) > 0.5f) list.SetXY(lx, ly);
                        }
                    }
                    Gone.Add(kv.Key);
                }
                catch (Exception) { Gone.Add(kv.Key); }
            }
            if (Gone.Count > 0) { foreach (var k in Gone) Asking.Remove(k); Gone.Clear(); }
        }

        static void Grow()
        {
            foreach (var kv in Growing)
            {
                var g = kv.Value;
                try
                {
                    if (g.list == null || g.list.isDisposed) { Gone.Add(kv.Key); continue; }
                    int n = g.list.numChildren;
                    float need = 0;
                    for (int i = 0; i < n; i++) need += g.list.GetChildAt(i).height;
                    if (n > 1) need += (n - 1) * g.list.lineGap;
                    float want = Math.Min(g.most, Math.Max(g.made, (float)Math.Ceiling(need)));
                    if (Math.Abs(g.list.height - want) > 0.5f)
                    {
                        g.list.SetSize(g.list.width, want);
                        if (g.panel != null && !g.panel.isDisposed) g.panel.SetSize(g.panel.width, want);
                    }
                }
                catch (Exception) { Gone.Add(kv.Key); }
            }
            if (Gone.Count > 0) { foreach (var k in Gone) Growing.Remove(k); Gone.Clear(); }
        }

        // Boxes with "wrapOver": the game sizes and places the component around the text after it has set the
        // text, so the component's height is set at the end of the frame, and for a few frames more.
        sealed class Wrap { public GTextField box; public float made; public bool on; public int frames; }
        static readonly Dictionary<IntPtr, Wrap> Wraps = new Dictionary<IntPtr, Wrap>();
        public static int Wrapped { get; private set; }

        static void WrapOver(GTextField box, float most)
        {
            var p = box.parent;
            if (p == null) return;
            if (!Wraps.TryGetValue(box.Pointer, out var w))
            {
                if (Wraps.Count > 32) Wraps.Clear();
                Wraps[box.Pointer] = w = new Wrap { box = box, made = p.height };
            }
            // As the game made it first: one line, as wide as its text. That is the measure.
            if (!box.singleLine) box.singleLine = true;
            if (box.autoSize != AutoSizeType.Both) box.autoSize = AutoSizeType.Both;
            float one = box._textField.textWidth;
            w.on = one > most;
            if (w.on)
            {
                int lines = (int)Math.Ceiling(one / most);
                float width = Math.Min(most, one / lines + 48f);      // lines of about the same length
                box.singleLine = false;
                box.autoSize = AutoSizeType.Height;
                box.SetSize(width, box.height);
                float h = box._textField.textHeight;                  // builds the lines, the box takes their height
                Wrapped++;
            }
            w.frames = 4;
        }

        static void SizeWraps()
        {
            foreach (var kv in Wraps)
            {
                var w = kv.Value;
                if (w.frames <= 0) continue;
                w.frames--;
                try
                {
                    if (w.box == null || w.box.isDisposed) { Gone.Add(kv.Key); continue; }
                    var p = w.box.parent;
                    if (p == null) continue;
                    float width = w.on ? w.box.x * 2f + w.box.width : p.width;
                    float height = w.on ? w.box.y * 2f + w.box.height : w.made;
                    if (Math.Abs(p.width - width) > 0.5f || Math.Abs(p.height - height) > 0.5f) p.SetSize(width, height);
                }
                catch (Exception) { Gone.Add(kv.Key); }
            }
            if (Gone.Count > 0) { foreach (var k in Gone) Wraps.Remove(k); Gone.Clear(); }
        }

        sealed class Trail { public GTextField Box; public Rule R; public int Left; }
        static readonly Dictionary<IntPtr, Trail> Trails = new Dictionary<IntPtr, Trail>();
        // Boxes to look at again when a value goes in. The entry holds the box: a place in memory is only that box's
        // while something holds it, and a key with nothing behind it went to another box once this one was freed
        // (its rule then moved a box it was never meant for). Disposed boxes are dropped as the map grows.
        static readonly Dictionary<IntPtr, KeyValuePair<GTextField, Rule>> Trailed = new Dictionary<IntPtr, KeyValuePair<GTextField, Rule>>();
        static int _trailedMost = 256, _holdingMost = 256;

        static bool Dead(GObject o)
        {
            try { return o == null || o.isDisposed; } catch { return true; }
        }

        /// <summary>Drops the entries whose object the game disposed of, once the map has doubled since the last look.</summary>
        static void DropDead<T>(Dictionary<IntPtr, T> map, Func<T, GObject> of, ref int most)
        {
            if (map.Count < most) return;
            var dead = new List<IntPtr>();
            foreach (var kv in map) if (Dead(of(kv.Value))) dead.Add(kv.Key);
            foreach (var k in dead) map.Remove(k);
            most = Math.Max(256, map.Count * 2);
        }

        /// <summary>Where the baseline of the first line stands, counted from the box's upper edge.</summary>
        internal static bool Baseline(GTextField box, out float y)
        {
            y = 0f;
            var tf = box == null ? null : box._textField;
            if (tf == null) return false;
            float w = tf.textWidth;                               // builds the lines if they are stale
            var lines = tf.lines;
            if (lines == null || lines.Count == 0) return false;
            var line = lines[0];
            y = line.y + line.baseline;      // line.y already holds the shift of a text that stands in the middle of its box (seen in the game: with _yOffset added, such a text came out 6 px too high)
            return true;
        }

        /// <summary>Rules that depend on how wide or high a text came out: a "follower" behind the end of its label,
        /// a text on the "baseline" of its row. The size can still change for a few frames (a shared text size),
        /// so each box is looked at four times.</summary>
        static void Follow()
        {
            List<IntPtr> done = null;
            foreach (var kv in Trails)
            {
                var t = kv.Value;
                try
                {
                    var box = t.Box;
                    if (box == null || box.isDisposed || box.parent == null) t.Left = 0;
                    else
                    {
                        if (t.R.baseline != null || t.R.baselineAt.HasValue)
                        {
                            bool ok = true;
                            float want = t.R.baselineAt ?? 0f;
                            if (!t.R.baselineAt.HasValue)
                            {
                                var o = box.parent.GetChild(t.R.baseline);
                                var other = o == null ? null : o.TryCast<GTextField>();
                                float theirs = 0f;
                                ok = other != null && Baseline(other, out theirs);
                                if (ok) want = other.y + theirs;
                            }
                            if (ok && Baseline(box, out var own))
                            {
                                float y = (float)Math.Round(want - own);
                                if (Math.Abs(box.y - y) > 0.5f) { box.SetXY(box.x, y); Based++; }
                            }
                        }
                        var k = t.R.follower == null ? null : box.parent.GetChild(t.R.follower);
                        if (k != null)
                        {
                            float x = (float)Math.Round(box.x + Math.Min(box.textWidth, box.width) + (t.R.gap ?? 6f));
                            if (Math.Abs(k.x - x) > 0.5f) k.SetXY(x, k.y);
                        }
                        if (t.R.listFit.HasValue) FitList(box, t.R.listFit.Value);
                        if (t.R.arrange != null) Arrange.Run(t.R.arrange, box);
                    }
                }
                catch (Exception) { t.Left = 0; }
                if (--t.Left <= 0) (done ?? (done = new List<IntPtr>())).Add(kv.Key);
            }
            if (done != null) foreach (var d in done) Trails.Remove(d);
        }
        public static int Based { get; private set; }

        /// <summary>The width each fitted list had before it was first fitted, so that it never gets narrower than the design.</summary>
        static readonly Dictionary<IntPtr, KeyValuePair<GList, float>> ListBase = new Dictionary<IntPtr, KeyValuePair<GList, float>>();
        static int _listBaseMost = 64;
        public static int Fitted { get; private set; }
        public static string FitLast = "";

        /// <summary>"listFit": the list around this box's row as wide as the longest text of its rows.</summary>
        static void FitList(GTextField box, float pad)
        {
            var row = box.parent;
            var list = row == null || row.parent == null ? null : row.parent.TryCast<GList>();
            if (list == null) return;
            float least;
            if (ListBase.TryGetValue(list.Pointer, out var lb)) least = lb.Value;
            else
            {
                DropDead(ListBase, x => x.Key, ref _listBaseMost);
                ListBase[list.Pointer] = new KeyValuePair<GList, float>(list, least = list.width);
            }
            float need = least;
            int n = list.numChildren;
            for (int i = 0; i < n; i++)
            {
                var c = list.GetChildAt(i);
                var comp = c == null ? null : c.TryCast<GComponent>();
                var o = comp == null ? null : comp.GetChild(box.name);
                var tf = o == null ? null : o.TryCast<GTextField>();
                if (tf == null || string.IsNullOrEmpty(tf.text)) continue;
                need = Math.Max(need, (float)Math.Ceiling(tf.x + tf.textWidth + pad));
            }
            if (Math.Abs(list.width - need) > 0.5f)
            {
                float w0 = list.width, x0 = list.x;
                list.SetSize(need, list.height);
                // A list tied to the right edge of its panel (a relation, or a pivot used as anchor) grows to the left,
                // over what its rows point at (the target list in battle moved 264 px onto the fighters): the left edge stays.
                float keep = list.pivotAsAnchor ? x0 + (need - w0) * list.pivotX : x0;
                if (Math.Abs(list.x - keep) > 0.5f) list.x = keep;
                Fitted++;
                FitLast = $"width {w0:0}->{need:0}, x {x0:0}->{list.x:0}, pivot {list.pivotX:0.##} anchor {list.pivotAsAnchor}, align {list.align}";
            }
            for (int i = 0; i < n; i++)
            {
                var c = list.GetChildAt(i);
                if (c != null && Math.Abs(c.width - need) > 0.5f) c.SetSize(need, c.height);
            }
        }

        internal static void Flush()
        {
            if (Wraps.Count > 0) SizeWraps();
            if (Trails.Count > 0) Follow();
            if (Asking.Count > 0) FindLists();
            if (Growing.Count > 0) Grow();
            Arrange.Tick();
            if (Later.Count == 0) return;
            var items = new List<KeyValuePair<GTextField, Rule>>(Later.Values);
            Later.Clear();
            foreach (var it in items)
            {
                try { if (it.Key != null && it.Key.parent != null) EndBefore(it.Key, it.Value); }
                catch (Exception) { }
            }
        }

        /// <summary>A value went into a text that is filled piece by piece (the game does not set the whole
        /// text again then): a box with "endBefore" is measured once more at the end of the frame.</summary>
        public static void Revisit(GTextField box)
        {
            if (Trailed.Count > 0 && Trailed.TryGetValue(box.Pointer, out var tr)) Trails[box.Pointer] = new Trail { Box = box, R = tr.Value, Left = 4 };
            if (Ending.Count == 0 || !Ending.TryGetValue(box.name ?? "", out var list)) return;
            var path = Hooks.PathOf(box);
            foreach (var r in list)
                if (Fits(path, r.path)) { Later[box.Pointer] = new KeyValuePair<GTextField, Rule>(box, r); return; }
        }

        static void EndBefore(GTextField box, Rule r)
        {
            var parent = box.parent;
            if (parent == null || !r.width.HasValue) return;
            float limit = float.MaxValue;
            foreach (var n in r.endBefore)
            {
                var k = parent.GetChild(n);
                // A box hidden by the game (by itself or by a page of its panel) is not in the panel's display list.
                if (k == null || !k.visible || k.displayObject == null || k.displayObject.parent == null) continue;
                if (k.x > box.x) limit = Math.Min(limit, k.x - 6f);
            }
            float w = Math.Max(40f, Math.Min(r.width.Value, limit - box.x));
            if (Math.Abs(w - box.width) > 0.5f) { box.SetSize(w, box.height); Ended++; SizeMatch.Again(box); }
        }

        internal static string Sizes() => "layout trailed " + Trailed.Count + " holding " + Holding.Count + " trails " + Trails.Count + " asking " + Asking.Count + " growing " + Growing.Count + " wraps " + Wraps.Count + " listbase " + ListBase.Count + " named " + Named.Count;

        public static void Apply(GTextField box)
        {
            if (Count == 0) return;
            var name = box.name ?? "";
            if (!RulesFor(name, out var list)) return;
            var path = Hooks.PathOf(box);
            foreach (var r in list)
            {
                if (!Fits(path, r.path)) continue;
                ApplyRule(box, r);
                if (r.text == null && r.words == null) return;     // a rule that changes the wording may sit beside a layout rule
            }
        }

        /// <summary>The text size a rule gives this box, or null.</summary>
        public static int? FontSizeOf(GTextField box)
        {
            if (Count == 0 || box == null || !RulesFor(box.name ?? "", out var list)) return null;
            var path = Hooks.PathOf(box);
            foreach (var r in list)
                if (Fits(path, r.path))
                {
                    if (r.fontSize.HasValue) return (int)r.fontSize.Value;
                    if (r.text == null && r.words == null) return null;
                }
            return null;
        }

        /// <summary>The size group a rule puts this box in, or null.</summary>
        public static string GroupOf(GTextField box)
        {
            if (Grouped.Count == 0 || !Grouped.TryGetValue(box.name ?? "", out var list)) return null;
            var path = Hooks.PathOf(box);
            foreach (var r in list) if (Fits(path, r.path)) return r.group;
            return null;
        }

        /// <summary>The wording a rule wants in this box instead of <paramref name="shown"/>, if any.</summary>
        public static bool Reword(GTextField box, string shown, out string other)
        {
            other = null;
            if (Rewordings == 0) return false;
            if (!RulesFor(box.name ?? "", out var list)) return false;
            string path = null;
            foreach (var r in list)
            {
                if (r.find != null)
                {
                    if (shown == null || shown.IndexOf(r.find, StringComparison.Ordinal) < 0) continue;
                    if (path == null) path = Hooks.PathOf(box);
                    if (!Fits(path, r.path)) continue;
                    other = shown.Replace(r.find, r.put ?? "");
                    return true;
                }
                if (r.words != null)
                {
                    if (shown == null || !r.words.TryGetValue(shown, out var word))
                    {
                        // another text in a box that had a badge: its name no longer fits
                        if (r.tips != null && (Tip.Has(box) || Badge.Has(box)) && shown != null && !r.words.ContainsValue(shown))
                        {
                            if (path == null) path = Hooks.PathOf(box);
                            if (Fits(path, r.path)) { Tip.Mark(box, null); Badge.Clear(box); }
                        }
                        continue;
                    }
                    if (path == null) path = Hooks.PathOf(box);
                    if (!Fits(path, r.path)) continue;
                    other = word;
                    if (r.tips != null) Tip.Mark(box, r.tips.TryGetValue(shown, out var name) ? name : null);
                    if (r.icons == null || !r.icons.TryGetValue(shown, out var icon) || !Badge.Set(box, icon, r.iconSize ?? 0f)) Badge.Clear(box);
                    return true;
                }
                if (r.breakOver.HasValue)
                {
                    if (shown == null || shown.Length <= r.breakOver.Value || shown.IndexOf('\n') >= 0) continue;
                    int best = -1, bestLen = int.MaxValue;
                    for (int i = 1; i < shown.Length - 1; i++)
                    {
                        if (shown[i] != ' ') continue;
                        bool number = shown.Length - i <= 4;            // "... 2": the number stays with its word
                        for (int j = i + 1; number && j < shown.Length; j++) if (!char.IsDigit(shown[j])) number = false;
                        if (number) continue;
                        int len = Math.Max(i, shown.Length - i - 1);
                        if (len < bestLen) { bestLen = len; best = i; }
                    }
                    if (best < 0) continue;
                    if (path == null) path = Hooks.PathOf(box);
                    if (!Fits(path, r.path)) continue;
                    other = shown.Substring(0, best) + "\n" + shown.Substring(best + 1);
                    return true;
                }
                if (r.text == null || (r.whenText != null && !string.Equals(r.whenText, shown, StringComparison.Ordinal))) continue;
                if (path == null) path = Hooks.PathOf(box);
                if (!Fits(path, r.path)) continue;
                other = r.text;
                return true;
            }
            return false;
        }

        // The game writes a text size again whenever a button is pressed, chosen or under the mouse (a tab that is
        // chosen has 42 px, the others 32), and once more when a placed button gets its own title size. While its
        // box shrank to fit, none of that showed. A box with a fixed size from a rule keeps that size.
        sealed class Held { public string Id; public int Size; public GTextField Box; }
        static readonly Dictionary<IntPtr, Held> Holding = new Dictionary<IntPtr, Held>();

        static void Hold(GTextField box, int size)
        {
            if (box.autoSize == AutoSizeType.Shrink) { Holding.Remove(box.Pointer); return; }      // SizeMatch writes those
            Holding[box.Pointer] = new Held { Id = box.id, Size = size, Box = box };
            DropDead(Holding, x => x.Box, ref _holdingMost);
        }

        /// <summary>Called before a text format is written to a box: a held size stays.</summary>
        public static void KeepSize(GTextField box, TextFormat fmt)
        {
            if (Holding.Count == 0 || box == null || fmt == null || !Holding.TryGetValue(box.Pointer, out var h)) return;
            if (fmt.size == h.Size) return;
            if (!string.Equals(h.Id, box.id, StringComparison.Ordinal)) { Holding.Remove(box.Pointer); return; }     // another box at the same place in memory
            fmt.size = h.Size;
        }

        /// <summary>Code of ours that steps a size down on purpose (a description too long for the screen).</summary>
        public static void HoldAt(GTextField box, int size)
        {
            if (box != null && Holding.TryGetValue(box.Pointer, out var h)) h.Size = size;
        }

        static void ApplyRule(GTextField box, Rule r)
        {
            if (r.parent != null && box.parent != null) Place(box.parent, r.parent);     // first: "inset" measures the parent
            if (r.also != null && box.parent != null)
                foreach (var e in r.also)
                {
                    var k = e == null || e.name == null ? null : box.parent.GetChild(e.name);
                    if (k != null) Place(k, e);
                }
            if (r.autoSize != null && Enum.TryParse<AutoSizeType>(r.autoSize, true, out var a) && box.autoSize != a) box.autoSize = a;
            if (r.singleLine.HasValue && box.singleLine != r.singleLine.Value) box.singleLine = r.singleLine.Value;
            if (r.fontSize.HasValue || r.align != null || r.letterSpacing.HasValue)
            {
                var fmt = box.textFormat;
                bool dirty = false;
                if (r.fontSize.HasValue)
                {
                    int want = SizeMatch.Allowed(box, r.fontSize.Value);     // like boxes share one size, see SizeMatch
                    Hold(box, want);
                    if (fmt.size != want)
                    {
                        // The space between letters is a fixed number of pixels in the design: a smaller size takes less of it.
                        if (fmt.letterSpacing != 0 && want < fmt.size) fmt.letterSpacing = (int)Math.Round(fmt.letterSpacing * (double)want / fmt.size);
                        fmt.size = want; dirty = true;
                    }
                }
                if (r.letterSpacing.HasValue && fmt.letterSpacing != r.letterSpacing.Value) { fmt.letterSpacing = r.letterSpacing.Value; dirty = true; }
                if (r.align != null && Enum.TryParse<AlignType>(r.align, true, out var al) && fmt.align != al) { fmt.align = al; dirty = true; }
                if (dirty) box.textFormat = fmt;
            }
            if (r.valign != null && Enum.TryParse<VertAlignType>(r.valign, true, out var va) && box.verticalAlign != va) box.verticalAlign = va;
            if (r.inset.HasValue && box.parent != null)
            {
                float iw = Math.Max(1f, box.parent.width - 2f * r.inset.Value);
                if (Math.Abs(iw - box.width) > 0.5f) box.SetSize(iw, box.height);
                if (Math.Abs(r.inset.Value - box.x) > 0.5f) box.SetXY(r.inset.Value, box.y);
            }
            if (r.insetLeft.HasValue && box.parent != null)
            {
                // Measured against the parent, not set as a number: a list makes its item wider after the text
                // is set, and the box follows the item, so a fixed width would come out too wide.
                float iw = Math.Max(1f, box.parent.width - r.insetLeft.Value);
                if (Math.Abs(iw - box.width) > 0.5f) box.SetSize(iw, box.height);
                if (Math.Abs(r.insetLeft.Value - box.x) > 0.5f) box.SetXY(r.insetLeft.Value, box.y);
            }
            if (r.width.HasValue || r.height.HasValue)
            {
                bool ends = r.endBefore != null && r.endBefore.Length > 0;      // its width is set by EndBefore below
                float w = ends ? box.width : (r.width ?? box.width), h = r.height ?? box.height;
                if (Math.Abs(w - box.width) > 0.5f || Math.Abs(h - box.height) > 0.5f) box.SetSize(w, h);
            }
            if (r.x.HasValue || r.y.HasValue)
            {
                float x = r.x ?? box.x, y = r.y ?? box.y;
                if (Math.Abs(x - box.x) > 0.5f || Math.Abs(y - box.y) > 0.5f) box.SetXY(x, y);
            }
            if (r.parentHeight.HasValue && box.parent != null && Math.Abs(box.parent.height - r.parentHeight.Value) > 0.5f)
                box.parent.SetSize(box.parent.width, r.parentHeight.Value);
            if (r.listHeight.HasValue || r.listGap.HasValue || r.listColumnGap.HasValue || r.listScale.HasValue || r.listX.HasValue || r.listY.HasValue)
                Asking[box.Pointer] = new Asked { box = box, r = r };
            if (r.wrapOver.HasValue) WrapOver(box, r.wrapOver.Value);
            if (r.follower != null || r.baseline != null || r.baselineAt.HasValue || r.listFit.HasValue || r.arrange != null)
            {
                Trails[box.Pointer] = new Trail { Box = box, R = r, Left = 4 };
                Trailed[box.Pointer] = new KeyValuePair<GTextField, Rule>(box, r);
                DropDead(Trailed, x => x.Key, ref _trailedMost);
            }
            if (r.endBefore != null && r.endBefore.Length > 0)
            {
                EndBefore(box, r);
                Later[box.Pointer] = new KeyValuePair<GTextField, Rule>(box, r);
            }
        }
    }

    public class LayoutTick : UnityEngine.MonoBehaviour
    {
        public LayoutTick(IntPtr ptr) : base(ptr) { }
        static readonly Feature F = Compat.Get("layout-later");
        void LateUpdate()
        {
            long t = Perf.Start();
            if (F.Ok) { try { Layout.Flush(); } catch (Exception e) { Compat.Fail(F, e); } }
            Perf.Stop(Perf.Layout, t);
            t = Perf.Start();
            try { Overflow.Tick(); } catch (Exception) { }
            Perf.Stop(Perf.Overflow, t);
        }
    }
}
