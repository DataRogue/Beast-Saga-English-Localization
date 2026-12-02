using System;
using System.Collections.Generic;
using System.Text;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// One text size for like elements. The game lets many text boxes shrink their text to fit, each on
    /// its own. With Chinese that never showed; with English the tabs of one row or the cells of one list
    /// come out in different sizes. Here boxes that are made alike and sit in the same container share the
    /// smallest size any of them needs:
    ///   - made alike: shrinking boxes designed with the same width and height;
    ///   - same container: the component a box belongs to, and its siblings in the component that holds it
    ///     (the buttons of a tab row, the cells of a list, two labels side by side); a list inside the items
    ///     of a list (the columns of a skill tree) counts as one container;
    ///   - or tied by name: layout rules that carry the same "group" (the two tab columns of the shop).
    /// A word wider than its box would be cut in two by the game's line breaking; such a box goes down in
    /// size until the word is whole, and its group follows.
    /// A group keeps its size while any of it stays on screen, so a list does not change size at every
    /// scroll step; when all of it is written anew (the panel was opened again, another tab was chosen)
    /// the size is worked out afresh. The game itself also sets sizes (a button's title size where it is
    /// placed, a larger size on the selected tab): such a size is taken as that box's design and measured
    /// again, so the group still ends on one size that fits all.
    /// </summary>
    internal static class SizeMatch
    {
        sealed class Member
        {
            public GTextField Box;
            public int Design, Spacing;     // as the game (or a layout rule) set them
            public int SpacingAt;           // the text size Spacing was seen with
            public bool Seen;
            public int Written;             // the size this class last wrote, 0 = none yet
            public float Need;
            public string Text, Key;
            public Dictionary<string, string> Vars;   // the values last put into a text filled piece by piece
            public bool Touched;
        }
        sealed class Group { public float Need = float.MaxValue; public readonly List<Member> Members = new List<Member>(); public bool Touched; }

        static readonly Dictionary<IntPtr, Member> Known = new Dictionary<IntPtr, Member>();
        static readonly Dictionary<string, Group> Groups = new Dictionary<string, Group>(StringComparer.Ordinal);
        static readonly List<Member> Queue = new List<Member>();
        static readonly HashSet<IntPtr> Queued = new HashSet<IntPtr>();
        static readonly HashSet<string> Said = new HashSet<string>();
        static bool _on;
        static int _sweep, _prune;
        public const int Smallest = 9;

        internal static void Begin(Plugin plugin)
        {
            if (typeof(GTextField).GetProperty("_textField") == null) throw new MissingMemberException("GTextField._textField");
            if (typeof(TextField).GetProperty("_fontSizeScale") == null) throw new MissingMemberException("TextField._fontSizeScale");
            if (typeof(TextField).GetProperty("textWidth") == null) throw new MissingMemberException("TextField.textWidth");
            if (typeof(GObject).GetProperty("initWidth") == null) throw new MissingMemberException("GObject.initWidth");
            plugin.AddComponent<SizeMatchTick>();
            _on = true;
        }

        /// <summary>The size a layout rule may write: its own, or the smaller one the box's group settled on.</summary>
        public static int Allowed(GTextField box, int ruleSize)
        {
            if (!_on || !Known.TryGetValue(box.Pointer, out var m)) return ruleSize;
            m.Design = ruleSize;
            int size = ruleSize;
            if (m.Key != null && Groups.TryGetValue(m.Key, out var g) && g.Need < ruleSize) size = Math.Max(Smallest, (int)Math.Floor(g.Need + 0.01f));
            m.Written = size;
            return size;
        }

        /// <summary>A text was set on this box (called after its layout rule, if any, was applied).</summary>
        public static void Touch(GTextField box, string text)
        {
            if (!_on || box == null || box.autoSize != AutoSizeType.Shrink) return;
            var ptr = box.Pointer;
            if (!Known.TryGetValue(ptr, out var m))
            {
                if (string.IsNullOrEmpty(text)) return;
                Known[ptr] = m = new Member { Box = box };
            }
            else if (m.Text == text) return;                      // set again with the same words: nothing to do
            m.Text = text;
            if (Queued.Add(ptr)) Queue.Add(m);
        }

        /// <summary>A value went into a text the game fills piece by piece (SetVar). The whole text is not set again
        /// then, so the box is measured once more with the value in it ("Required: Perception 128, Fist Technique 60"
        /// shrank by itself beside a large "Owned: 0"). Boxes tied by a rule's "group" are measured together, so the
        /// group also grows back when the long value is gone.</summary>
        public static void Refill(GTextField box, string name, string value)
        {
            if (!_on || box == null || !Known.TryGetValue(box.Pointer, out var m)) return;
            if (m.Vars == null) m.Vars = new Dictionary<string, string>(StringComparer.Ordinal);
            name = name ?? "";
            if (m.Vars.TryGetValue(name, out var old) && old == value) return;
            m.Vars[name] = value;
            if (Queued.Add(box.Pointer)) Queue.Add(m);
            if (m.Key == null || !m.Key.StartsWith("group:", StringComparison.Ordinal) || !Groups.TryGetValue(m.Key, out var g)) return;
            foreach (var x in g.Members)
            {
                try { if (x != m && !Gone(x.Box) && Queued.Add(x.Box.Pointer)) Queue.Add(x); }
                catch { }
            }
        }

        /// <summary>The box's width changed after its text was measured (a rule's "endBefore" found the tags beside a
        /// name): measure it again, or a word that no longer fits is cut in two ("Demon-Subduin" / "g").</summary>
        public static void Again(GTextField box)
        {
            if (!_on || box == null || !Known.TryGetValue(box.Pointer, out var m)) return;
            if (Queued.Add(box.Pointer)) Queue.Add(m);
        }

        static string KeyOf(Member m)
        {
            var box = m.Box;
            var c = box.parent;
            if (c == null) return null;
            var named = Layout.GroupOf(box);
            if (named != null) return "group:" + named;                       // tied by a layout rule, wherever they sit
            GObject root = c;
            if (c.packageItem != null && c.parent != null) root = c.parent;   // a placed component: group with its siblings
            // Lists inside the items of a list: the outermost list near by is the container.
            GObject a = root;
            for (int i = 0; i < 6 && a != null; i++, a = a.parent)
                if (a.TryCast<GList>() != null) root = a;
            // As designed, not as it stands: a selected tab is wider than its neighbours and is still one of them.
            return root.Pointer.ToString("x") + "|" + (int)box.initWidth + "x" + (int)box.initHeight;
        }

        static bool Gone(GTextField b)
        {
            try { return b == null || b.isDisposed || b.displayObject == null; }
            catch { return true; }
        }

        static float Scale(TextField tf)
        {
            float w = tf.textWidth;                               // builds the lines if they are stale
            return tf._fontSizeScale;
        }

        /// <summary>True when a line ends inside a word (the word is wider than the box and the game cut it), or when
        /// the last line holds nothing but a number ("Tools Sharpened" / "2" beside a one-line "Tools Sharpened 1").</summary>
        static bool SplitsWord(TextField tf)
        {
            float w = tf.textWidth;                               // builds the lines if they are stale
            var lines = tf.lines;
            var s = tf.parsedText;
            if (lines == null || s == null) return false;
            int n = lines.Count;
            if (n == 2 && s.Length <= 30)                         // a label, not a paragraph: there a number may end up alone
            {
                var last = lines[n - 1];
                int from = last.charIndex, len = s.Length - from;
                if (from > 0 && len > 0 && len <= 3)
                {
                    bool digits = true;
                    for (int i = from; i < s.Length; i++) if (!char.IsDigit(s[i]) && !char.IsWhiteSpace(s[i])) { digits = false; break; }
                    if (digits) return true;
                }
            }
            for (int i = 0; i + 1 < n; i++)
            {
                var line = lines[i];
                int end = line.charIndex + line.charCount;
                if (end <= 0 || end >= s.Length) continue;
                char x = s[end - 1], y = s[end];
                if (x < 0x2E80 && y < 0x2E80 && char.IsLetterOrDigit(x) && char.IsLetterOrDigit(y)) return true;
            }
            return false;
        }

        static bool OnScreen(GTextField b)
        {
            try { return b.onStage; } catch { return false; }
        }

        internal static void Flush()
        {
            if (!_on) return;
            if (++_sweep >= 16) { _sweep = 0; Sweep(); }
            if (Queue.Count == 0) return;
            var touched = new List<Group>();
            foreach (var m in Queue)
            {
                try
                {
                    if (Gone(m.Box)) { Forget(m); continue; }
                    var key = KeyOf(m);
                    if (key == null) { m.Text = null; continue; }  // not placed yet: its next text brings it back
                    if (m.Key != key)
                    {
                        if (m.Key != null && Groups.TryGetValue(m.Key, out var old)) old.Members.Remove(m);
                        m.Key = key;
                        if (!Groups.TryGetValue(key, out var ng)) Groups[key] = ng = new Group();
                        ng.Members.Add(m);
                    }
                    var g = Groups[key];
                    // A size this class did not write is the game's own: that is the design to measure from.
                    var fmt = m.Box.textFormat;
                    // (A layout rule may have asked Allowed for a size before this first look: the size is then the
                    // rule's, the space between letters is still to be read.)
                    if (!m.Seen)
                    {
                        m.Seen = true;
                        m.Spacing = fmt.letterSpacing; m.SpacingAt = fmt.size;
                        if (m.Written == 0) m.Design = fmt.size;
                    }
                    else if (fmt.size != m.Written) m.Design = fmt.size;
                    Write(m, m.Design);
                    // What this text needs, measured at the designed size by the game's own text engine.
                    var tf = m.Box._textField;
                    float k = Scale(tf);
                    float need = m.Design * (k > 0f && k < 1f ? k : 1f);
                    if (k > 0f && k < 1f && m.Spacing != 0 && !string.IsNullOrEmpty(m.Text))
                    {
                        // The game's shrinking leaves the space between letters as it is; here it goes down with
                        // the size, so a larger size than its factor says may fit. Try sizes in between.
                        int lo = Math.Max(Smallest, (int)Math.Floor(need)), hi = m.Design;
                        while (hi - lo > 1)
                        {
                            int mid = (lo + hi) / 2;
                            Write(m, mid);
                            if (Scale(tf) >= 0.999f) lo = mid; else hi = mid;
                        }
                        need = lo;
                    }
                    if (!m.Box.singleLine && !string.IsNullOrEmpty(m.Text) && m.Text.Length > 3 && SplitsWord(tf))
                    {
                        int size = Math.Min(m.Design, Math.Max(Smallest, (int)Math.Floor(need + 0.01f)));
                        Write(m, size);
                        while (size > Smallest && SplitsWord(tf)) Write(m, --size);
                        need = size;
                    }
                    m.Need = string.IsNullOrEmpty(m.Text) ? float.MaxValue : need;
                    m.Touched = true;
                    if (!g.Touched) { g.Touched = true; touched.Add(g); }
                }
                catch (Exception e) { Once(e); }
            }
            Queue.Clear();
            Queued.Clear();
            foreach (var g in touched)
            {
                try
                {
                    g.Touched = false;
                    g.Members.RemoveAll(x => { if (Gone(x.Box)) { try { Known.Remove(x.Box.Pointer); } catch { } return true; } return false; });
                    // Written anew as a whole (nothing else of it is on screen): work the size out afresh.
                    bool others = false;
                    foreach (var x in g.Members) if (!x.Touched && OnScreen(x.Box)) { others = true; break; }
                    if (!others) g.Need = float.MaxValue;
                    foreach (var x in g.Members) if (x.Touched && x.Need < g.Need) g.Need = x.Need;
                    Settle(g);
                    foreach (var x in g.Members)
                    {
                        x.Touched = false;
                        Write(x, g.Need >= x.Design ? x.Design : Math.Max(Smallest, (int)Math.Floor(g.Need + 0.01f)));
                    }
                }
                catch (Exception e) { Once(e); }
            }
        }

        /// <summary>The size the longest text needs can still break a shorter one badly: at 12 px "Heavy Load
        /// Training 1" keeps its number alone on a second line, at 11 it is one line. Step the group down until no
        /// text of it is broken so; if even the smallest size does not help, leave the group as it was.</summary>
        static void Settle(Group g)
        {
            if (g.Need >= float.MaxValue / 2) return;
            int first = Math.Max(Smallest, (int)Math.Floor(g.Need + 0.01f)), size = first;
            bool bad = true;
            for (; ; size--)
            {
                bad = false;
                foreach (var x in g.Members)
                {
                    if (x.Box.singleLine || string.IsNullOrEmpty(x.Text) || x.Text.Length <= 3) continue;
                    Write(x, Math.Min(size, x.Design));
                    if (SplitsWord(x.Box._textField)) { bad = true; break; }
                }
                if (!bad || size <= Smallest) break;
            }
            if (!bad && size < first) g.Need = size;
        }

        /// <summary>Set a member's size. The space between letters is a fixed number of pixels in the design, so it
        /// goes down with the size; left alone it would push the smaller text out of its box again.</summary>
        static void Write(Member m, int size)
        {
            var fmt = m.Box.textFormat;
            // In proportion to the size it was first seen with, not to Design: the game makes a selected tab larger,
            // and at the group's size it must come out like its neighbours.
            int spacing = m.Spacing == 0 || size >= m.Design || m.SpacingAt <= 0 ? m.Spacing : (int)Math.Round(m.Spacing * (double)size / m.SpacingAt);
            m.Written = size;
            if (fmt.size == size && fmt.letterSpacing == spacing) return;
            fmt.size = size; fmt.letterSpacing = spacing;
            m.Box.textFormat = fmt;
        }

        /// <summary>Now and then: a box whose size the game changed on its own (the selected tab) is measured again.</summary>
        static void Sweep()
        {
            if (++_prune >= 200) { _prune = 0; Prune(); }
            foreach (var kv in Groups)
            {
                var g = kv.Value;
                if (g.Members.Count < 2 && g.Need >= float.MaxValue / 2) continue;
                foreach (var m in g.Members)
                {
                    try
                    {
                        if (m.Written == 0 || Queued.Contains(m.Box.Pointer) || !m.Box.onStage) continue;
                        if (m.Box.textFormat.size != m.Written && Queued.Add(m.Box.Pointer)) Queue.Add(m);
                    }
                    catch { }
                }
            }
        }

        static void Forget(Member m)
        {
            try { Known.Remove(m.Box.Pointer); } catch { }
            if (m.Key != null && Groups.TryGetValue(m.Key, out var g)) g.Members.Remove(m);
        }

        static void Prune()
        {
            // Boxes that never got into a group (no parent when they were measured) are in Known only.
            var lost = new List<IntPtr>();
            foreach (var kv in Known) if (kv.Value.Key == null && Gone(kv.Value.Box)) lost.Add(kv.Key);
            foreach (var k in lost) Known.Remove(k);
            var dead = new List<string>();
            foreach (var kv in Groups)
            {
                kv.Value.Members.RemoveAll(x => { if (Gone(x.Box)) { try { Known.Remove(x.Box.Pointer); } catch { } return true; } return false; });
                if (kv.Value.Members.Count == 0) dead.Add(kv.Key);
            }
            foreach (var k in dead) Groups.Remove(k);
        }

        internal static string Sizes() { int n = 0; foreach (var g in Groups.Values) n += g.Members.Count; return "sizematch known " + Known.Count + " groups " + Groups.Count + " members " + n; }

        static void Once(Exception e)
        {
            var root = e.InnerException ?? e;
            if (Said.Add(root.GetType().Name + root.Message)) Plugin.L.LogWarning("size-match: " + root.GetType().Name + ": " + root.Message);
            Compat.Fail("size-match", e);
        }

        /// <summary>For the dev command "sizes": every group with more than one box, or one that was made smaller.</summary>
        internal static string Dump(bool onScreenOnly)
        {
            var sb = new StringBuilder();
            foreach (var kv in Groups)
            {
                var g = kv.Value;
                if (g.Members.Count < 2 && g.Need >= float.MaxValue / 2) continue;
                var part = new StringBuilder();
                foreach (var x in g.Members)
                {
                    string t; int now; float k; bool on;
                    try { t = x.Box.text; now = x.Box.textFormat.size; k = x.Box._textField._fontSizeScale; on = x.Box.onStage; }
                    catch { continue; }
                    if (onScreenOnly && !on) continue;
                    part.Append("    ").Append(on ? "on  " : "off ").Append("design ").Append(x.Design).Append(" now ").Append(now).Append(" x").Append(k.ToString("0.00"))
                        .Append(" box ").Append((int)x.Box.width).Append('x').Append((int)x.Box.height).Append(" sp ").Append(x.Spacing).Append(" need ").Append(x.Need >= float.MaxValue / 2 ? "-" : x.Need.ToString("0.0")).Append("  ")
                        .Append((t ?? "").Replace("\n", "/")).Append("  | ").Append(Hooks.PathOf(x.Box)).Append('\n');
                }
                if (part.Length == 0) continue;
                sb.Append(kv.Key).Append("  need ").Append(g.Need >= float.MaxValue / 2 ? "-" : g.Need.ToString("0.0")).Append('\n').Append(part);
            }
            return sb.ToString();
        }
    }

    public class SizeMatchTick : MonoBehaviour
    {
        public SizeMatchTick(IntPtr ptr) : base(ptr) { }
        static readonly Feature F = Compat.Get("size-match");
        void Update() { Step(); }
        void LateUpdate() { Step(); }
        void Step() { if (!F.Ok) return; long t = Perf.Start(); try { SizeMatch.Flush(); } catch (Exception e) { Compat.Fail(F, e); } Perf.Stop(Perf.SizeMatch, t); }
    }
}
