using System;
using System.Collections.Generic;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// The game's text boxes keep a word on one line only when it starts after a space and holds nothing but
    /// letters, digits, full stops and quote marks. "+750", "(C)" or "Bone-and-Flesh" are no words to them, and
    /// are cut wherever the line happens to end ("EXP +7" / "50"). Chinese has no such words, so the game never
    /// met this. After a text is laid out, this looks at each line end; where one falls inside such a run, the
    /// line is ended earlier instead: at the space before the run, or after a hyphen, dash or slash inside it.
    /// Only boxes that wrap and do not shrink are handled; boxes that shrink are SizeMatch's.
    /// A text the game fills piece by piece ("{t1=..} {t2=..}" with SetVar, like a quest in the tracker) is
    /// handled through its pieces: the line end is moved inside the piece it falls in, and the same piece
    /// set again gets the same line ends at once.
    /// </summary>
    internal static class Rewrap
    {
        sealed class Item { public GTextField Box; public string Text; }
        sealed class Piece { public string Was, Now; public float Width; }

        static readonly Dictionary<IntPtr, Item> Queue = new Dictionary<IntPtr, Item>();
        static readonly HashSet<string> Said = new HashSet<string>();
        // With the box: a bare address can belong to another box once this one is freed.
        sealed class Pieces_ { public GTextField Box; public readonly Dictionary<string, Piece> Of = new Dictionary<string, Piece>(StringComparer.Ordinal); }
        static readonly Dictionary<IntPtr, Pieces_> Pieces = new Dictionary<IntPtr, Pieces_>();
        const int MostPieceBoxes = 3000;
        // The boxes whose text got line ends from here, with the text as it came: when such a box gets another
        // width later (a row laid out anew, GitHub issue 42), the line ends are taken out and looked for again.
        static readonly Dictionary<IntPtr, Item> Wrapped = new Dictionary<IntPtr, Item>();
        const int MostWrapped = 1500;
        static readonly string[] Ubb = { "b", "i", "u", "color", "size", "font", "url", "img", "align", "sup", "sub", "strike" };
        const string BreakAfter = "-–—/";
        const int MostBreaks = 6;
        static bool _on, _writing;

        public static int Fixed { get; private set; }
        internal static readonly List<string> Last = new List<string>();     // dev: the boxes it changed last

        internal static void Begin(Plugin plugin)
        {
            if (typeof(TextField).GetProperty("lines") == null) throw new MissingMemberException("TextField.lines");
            if (typeof(TextField).GetProperty("parsedText") == null) throw new MissingMemberException("TextField.parsedText");
            if (typeof(TextField).GetProperty("wordWrap") == null) throw new MissingMemberException("TextField.wordWrap");
            plugin.AddComponent<RewrapTick>();
            _on = true;
        }

        /// <summary>A text was set on this box (after its layout rule, if any).</summary>
        public static void Touch(GTextField box, string text)
        {
            if (!_on || _writing || box == null || text == null || text.Length < 8 || text.IndexOf(' ') < 0) return;
            if (Wrapped.Count > 0) Wrapped.Remove(box.Pointer);      // a new text: the line ends of the old one are gone with it
            if (box.singleLine) return;
            var auto = box.autoSize;
            if (auto == AutoSizeType.Shrink || auto == AutoSizeType.Both) return;
            Queue[box.Pointer] = new Item { Box = box, Text = text };
        }

        /// <summary>The box has another width than when its text was set: the line ends put in for the old width
        /// are taken out, and the text is looked at again once it is laid out.</summary>
        public static void Again(GTextField box)
        {
            if (!_on || _writing || box == null) return;
            try
            {
                string text = box.text;
                if (Wrapped.TryGetValue(box.Pointer, out var w))
                {
                    Wrapped.Remove(box.Pointer);
                    if (w.Box != null && w.Box.Pointer == box.Pointer && w.Text != null && Bare(w.Text) == Bare(text ?? ""))
                    {
                        text = w.Text;
                        _writing = true;
                        try { box.text = text; } finally { _writing = false; }
                    }
                }
                if (text == null || text.Length < 8 || text.IndexOf(' ') < 0 || box.singleLine) return;
                var auto = box.autoSize;
                if (auto == AutoSizeType.Shrink || auto == AutoSizeType.Both) return;
                Queue[box.Pointer] = new Item { Box = box, Text = text };
            }
            catch (Exception e) { if (Said.Add("again " + e.GetType().Name)) Plugin.L.LogWarning("word-wrap again: " + e.GetType().Name + ": " + e.Message); Compat.Fail("word-wrap", e); }
        }

        /// <summary>A value goes into a text the game fills piece by piece. The value is kept, and the box is
        /// looked at once it is laid out; a value that was given line ends before gets them again here.</summary>
        public static void Var(GTextField box, string name, ref string value)
        {
            if (!_on || _writing || box == null || name == null || value == null) return;
            if (box.singleLine) return;
            var auto = box.autoSize;
            if (auto == AutoSizeType.Shrink || auto == AutoSizeType.Both) return;
            if (Pieces.Count > MostPieceBoxes) DropDead();
            if (!Pieces.TryGetValue(box.Pointer, out var pb)) Pieces[box.Pointer] = pb = new Pieces_ { Box = box };
            var d = pb.Of;
            if (d.TryGetValue(name, out var p) && p.Was == value && Math.Abs(p.Width - box.width) < 0.5f)
            {
                if (p.Now != null) value = p.Now;                              // else: looked at, nothing to move
                return;
            }
            d[name] = new Piece { Was = value, Now = null, Width = box.width };
            if (value.Length < 8 || value.IndexOf(' ') < 0) return;
            if (!Queue.ContainsKey(box.Pointer)) Queue[box.Pointer] = new Item { Box = box, Text = null };
        }

        static void DropDead()
        {
            var dead = new List<IntPtr>();
            foreach (var kv in Pieces)
            {
                bool gone;
                try { gone = kv.Value.Box == null || kv.Value.Box.isDisposed; } catch { gone = true; }
                if (gone) dead.Add(kv.Key);
            }
            foreach (var k in dead) Pieces.Remove(k);
            if (Pieces.Count > MostPieceBoxes / 2) Pieces.Clear();          // mostly alive: start again rather than look each time
        }

        static string Bare(string s) => s.Replace("\n", "").Replace(" ", "");

        internal static string Sizes() => "rewrap pieces " + Pieces.Count + " wrapped " + Wrapped.Count;

        internal static void Flush()
        {
            if (Queue.Count == 0) return;
            var items = new List<Item>(Queue.Values);
            Queue.Clear();
            foreach (var it in items)
            {
                try { Fix(it); }
                catch (Exception e) { if (Said.Add(e.GetType().Name)) Plugin.L.LogWarning("word-wrap: " + e.GetType().Name + ": " + e.Message); Compat.Fail("word-wrap", e); }
            }
        }

        static void Fix(Item it)
        {
            var box = it.Box;
            if (box == null || box.isDisposed || box.displayObject == null) return;
            if (box.TryCast<GTextInput>() != null) return;            // what the player types is left alone
            var tf = box._textField;
            if (tf == null || !tf.wordWrap) return;
            string src = it.Text ?? box.text;
            if (src == null) return;
            string came = src;
            for (int round = 0; round < MostBreaks; round++)
            {
                float w = tf.textWidth;                               // builds the lines if they are stale
                var lines = tf.lines;
                var s = tf.parsedText;
                if (lines == null || s == null) return;
                int n = lines.Count;
                if (n < 2) return;
                int at = -1;
                bool space = false;
                for (int i = 0; i + 1 < n && at < 0; i++)
                {
                    var line = lines[i];
                    int start = line.charIndex, end = start + line.charCount;
                    if (end <= 0 || end >= s.Length) continue;
                    char x = s[end - 1], y = s[end];
                    if (char.IsWhiteSpace(x) || char.IsWhiteSpace(y) || x >= 0x2E80 || y >= 0x2E80 || BreakAfter.IndexOf(x) >= 0) continue;
                    for (int q = end - 2; q > start; q--)
                    {
                        if (s[q] == ' ') { at = q; space = true; break; }
                        if (BreakAfter.IndexOf(s[q]) >= 0) { at = q; break; }
                    }
                }
                if (at < 0) return;
                int k = InSource(src, s, at);
                if (k < 0)
                {
                    if (!InPieces(box, src, s, at, space)) return;
                    Fixed++;
                    continue;
                }
                src = space ? src.Substring(0, k) + "\n" + src.Substring(k + 1) : src.Substring(0, k + 1) + "\n" + src.Substring(k + 1);
                _writing = true;
                try { box.text = src; } finally { _writing = false; }
                Fixed++;
                if (round == 0)
                {
                    if (Wrapped.Count > MostWrapped) Wrapped.Clear();
                    Wrapped[box.Pointer] = new Item { Box = box, Text = came };
                }
                if (Plugin.DevCommandsOn.Value && round == 0) { if (Last.Count >= 30) Last.RemoveAt(0); Last.Add(Hooks.PathOf(box) + " | " + src.Replace("\n", " / ")); }
            }
        }

        /// <summary>The same for a text with pieces: the text is put together from the pieces as they were set, the
        /// place is looked up in it, and the piece it lies in is set again with the line end in it.</summary>
        static bool InPieces(GTextField box, string src, string shown, int at, bool space)
        {
            if (src.IndexOf('{') < 0 || !Pieces.TryGetValue(box.Pointer, out var pb) || pb.Of.Count == 0) return false;
            var d = pb.Of;
            var whole = new System.Text.StringBuilder(shown.Length + 16);
            var who = new List<string>(shown.Length + 16);
            var where = new List<int>(shown.Length + 16);
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                int close = c == '{' ? src.IndexOf('}', i + 1) : -1;
                if (close > i)
                {
                    string inner = src.Substring(i + 1, close - i - 1);
                    int eq = inner.IndexOf('=');
                    string name = eq >= 0 ? inner.Substring(0, eq) : inner;
                    string val; bool mine = false;
                    if (d.TryGetValue(name, out var p)) { val = p.Now ?? p.Was; mine = true; }
                    else if (eq >= 0) val = inner.Substring(eq + 1);
                    else val = src.Substring(i, close - i + 1);
                    for (int q = 0; q < val.Length; q++) { whole.Append(val[q]); who.Add(mine ? name : null); where.Add(q); }
                    i = close + 1;
                    continue;
                }
                whole.Append(c); who.Add(null); where.Add(-1); i++;
            }
            int k = InSource(whole.ToString(), shown, at);
            if (k < 0 || who[k] == null) return false;
            var piece = d[who[k]];
            string old = piece.Now ?? piece.Was;
            int at2 = where[k];
            piece.Now = space ? old.Substring(0, at2) + "\n" + old.Substring(at2 + 1) : old.Substring(0, at2 + 1) + "\n" + old.Substring(at2 + 1);
            piece.Width = box.width;
            _writing = true;
            try { box.SetVar(who[k], piece.Now); box.FlushVars(); } finally { _writing = false; }
            if (Plugin.DevCommandsOn.Value) { if (Last.Count >= 30) Last.RemoveAt(0); Last.Add(Hooks.PathOf(box) + " | {" + who[k] + "} " + piece.Now.Replace("\n", " / ")); }
            return true;
        }

        /// <summary>Where the shown letter number <paramref name="at"/> stands in the text as it was set (which may hold
        /// colour and size tags), or -1 when the two cannot be matched letter by letter (templates, entities).</summary>
        static int InSource(string src, string shown, int at)
        {
            int i = 0, j = 0;
            while (i < src.Length && j <= at)
            {
                char c = src[i];
                if (c == '[' || c == '<')
                {
                    int close = src.IndexOf(c == '[' ? ']' : '>', i + 1);
                    if (close > i && IsTag(src, i, close)) { i = close + 1; continue; }
                }
                if (j >= shown.Length || shown[j] != c) return -1;
                if (j == at) return i;
                i++; j++;
            }
            return -1;
        }

        static bool IsTag(string s, int open, int close)
        {
            int a = open + 1;
            if (a < close && s[a] == '/') a++;
            int b = a;
            while (b < close && (s[b] >= 'a' && s[b] <= 'z' || s[b] >= 'A' && s[b] <= 'Z')) b++;
            if (b == a) return false;
            if (b < close && s[b] != '=' && s[b] != ' ') return false;
            if (s[open] == '<') return true;
            string name = s.Substring(a, b - a).ToLowerInvariant();
            return Array.IndexOf(Ubb, name) >= 0;
        }
    }

    public class RewrapTick : MonoBehaviour
    {
        public RewrapTick(IntPtr ptr) : base(ptr) { }
        static readonly Feature F = Compat.Get("word-wrap");
        void LateUpdate() { if (!F.Ok) return; long t = Perf.Start(); try { Rewrap.Flush(); } catch (Exception e) { Compat.Fail(F, e); } Perf.Stop(Perf.Rewrap, t); }
    }
}
