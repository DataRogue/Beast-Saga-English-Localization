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
    /// </summary>
    internal static class Rewrap
    {
        sealed class Item { public GTextField Box; public string Text; }

        static readonly Dictionary<IntPtr, Item> Queue = new Dictionary<IntPtr, Item>();
        static readonly HashSet<string> Said = new HashSet<string>();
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
            if (box.singleLine) return;
            var auto = box.autoSize;
            if (auto == AutoSizeType.Shrink || auto == AutoSizeType.Both) return;
            Queue[box.Pointer] = new Item { Box = box, Text = text };
        }

        internal static void Flush()
        {
            if (Queue.Count == 0) return;
            var items = new List<Item>(Queue.Values);
            Queue.Clear();
            foreach (var it in items)
            {
                try { Fix(it); }
                catch (Exception e) { if (Said.Add(e.GetType().Name)) Plugin.L.LogWarning("word-wrap: " + e.GetType().Name + ": " + e.Message); }
            }
        }

        static void Fix(Item it)
        {
            var box = it.Box;
            if (box == null || box.isDisposed || box.displayObject == null) return;
            if (box.TryCast<GTextInput>() != null) return;            // what the player types is left alone
            var tf = box._textField;
            if (tf == null || !tf.wordWrap) return;
            string src = it.Text;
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
                if (k < 0) return;
                src = space ? src.Substring(0, k) + "\n" + src.Substring(k + 1) : src.Substring(0, k + 1) + "\n" + src.Substring(k + 1);
                _writing = true;
                try { box.text = src; } finally { _writing = false; }
                Fixed++;
                if (Plugin.DevCommandsOn.Value && round == 0) { if (Last.Count >= 30) Last.RemoveAt(0); Last.Add(Hooks.PathOf(box) + " | " + src.Replace("\n", " / ")); }
            }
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
        void LateUpdate() { Rewrap.Flush(); }
    }
}
