using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BeastSagaEN
{
    /// <summary>
    /// Translations loaded from text/*.tsv beside the DLL.
    ///   strings*.tsv : Chinese source TAB English      (matched on the exact source text)
    ///   ui_keys*.tsv : FairyGUI string key TAB English (matched on the game's own UI key)
    ///   patterns*.tsv: regex TAB replacement, for text the game builds at run time
    ///                  (the regex must match the whole text; $1.. are the captures as
    ///                  they are, {{1}}.. are the captures looked up in the translations)
    /// In both files \n, \t and \\ are escapes, lines starting with # are comments.
    /// </summary>
    internal static class TextStore
    {
        static readonly Dictionary<string, string> BySource = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> ByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly List<KeyValuePair<Regex, string>> Patterns = new List<KeyValuePair<Regex, string>>();
        static readonly Regex GroupToken = new Regex(@"\{\{(\d+)(/?)\}\}", RegexOptions.CultureInvariant);
        static readonly Dictionary<string, string> PatternCache = new Dictionary<string, string>(StringComparer.Ordinal);
        public static int PatternCount => Patterns.Count;

        // Story lines mark names as [em2]...[/em2]; the game turns the marks into <color=#rrggbbaa>...</color>
        // before it asks for the text. Index those lines by the text with every mark taken out of the picture.
        static readonly Dictionary<string, string> ByEmShape = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Regex EmTag = new Regex(@"\[(/?)em(\d)\]", RegexOptions.CultureInvariant);
        static readonly Regex ColorTag = new Regex(@"<color=(#[0-9a-fA-F]{6,8})>|</color>", RegexOptions.CultureInvariant);
        const string Mark = "\u0001";
        public static int EmCount => ByEmShape.Count;

        // Effect texts keep a letter where the game writes a number at run time: "速度属性增加 N" is shown as
        // "速度属性增加 10", "K%" as "25%", "T 回合" as "2 回合". Index those rows by their shape, every letter slot
        // and every number taken out, and find a shown text by the same shape.
        sealed class NumRow { public string Zh, En; }
        static readonly Dictionary<string, List<NumRow>> ByNumShape = new Dictionary<string, List<NumRow>>(StringComparer.Ordinal);
        static readonly Regex NumSlot = new Regex(@"(?<![A-Za-z])[NKTM](?![A-Za-z])", RegexOptions.CultureInvariant);
        static readonly Regex NumRun = new Regex(@"-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
        static readonly Regex NumEither = new Regex(@"(?<![A-Za-z])[NKTM](?![A-Za-z])|-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
        public static int NumCount { get; private set; }

        public static int Count => BySource.Count;
        public static int KeyCount => ByKey.Count;

        public static void Load(string dir)
        {
            if (!Directory.Exists(dir)) { Plugin.L.LogWarning("No text folder at " + dir); return; }
            foreach (var f in Directory.GetFiles(dir, "*.tsv"))
            {
                var name = Path.GetFileName(f);
                bool patterns = name.StartsWith("patterns", StringComparison.OrdinalIgnoreCase);
                var target = name.StartsWith("ui_keys", StringComparison.OrdinalIgnoreCase) ? ByKey : BySource;
                int n = 0;
                foreach (var raw in File.ReadLines(f, Encoding.UTF8))
                {
                    if (raw.Length == 0 || raw[0] == '#') continue;
                    int tab = raw.IndexOf('\t');
                    if (tab <= 0) continue;
                    if (patterns)
                    {
                        try
                        {
                            Patterns.Add(new KeyValuePair<Regex, string>(
                                new Regex("^(?:" + raw.Substring(0, tab) + ")$", RegexOptions.Singleline | RegexOptions.CultureInvariant),
                                Unescape(raw.Substring(tab + 1))));
                            n++;
                        }
                        catch (ArgumentException e) { Plugin.L.LogWarning($"text/{name}: bad pattern '{raw.Substring(0, tab)}': {e.Message}"); }
                        continue;
                    }
                    var k = Unescape(raw.Substring(0, tab));
                    var v = Unescape(raw.Substring(tab + 1));
                    if (v.Length == 0) continue;
                    target[k] = v;
                    if (target == BySource && k.IndexOf("[em", StringComparison.Ordinal) >= 0) ByEmShape[EmTag.Replace(k, Mark)] = k;
                    n++;
                }
                Plugin.L.LogInfo($"text/{name}: {n} rows");
            }
            foreach (var kv in BySource)
            {
                if (!NumSlot.IsMatch(kv.Key) || !HasHan(kv.Key) || !NumSlot.IsMatch(kv.Value)) continue;
                var shape = NumEither.Replace(kv.Key, Mark);
                if (!ByNumShape.TryGetValue(shape, out var list)) ByNumShape[shape] = list = new List<NumRow>();
                list.Add(new NumRow { Zh = kv.Key, En = kv.Value });
                NumCount++;
            }
        }

        /// <summary>A text with numbers in it that is a row with letter slots (N, K, T, M) once the numbers are
        /// taken for the letters: the row's English with the same numbers.</summary>
        static bool TryNumber(string src, out string en)
        {
            en = null;
            if (ByNumShape.Count == 0) return false;
            bool digit = false;
            foreach (var ch in src) if (ch >= '0' && ch <= '9') { digit = true; break; }
            if (!digit || !ByNumShape.TryGetValue(NumRun.Replace(src, Mark), out var rows)) return false;
            var shown = NumRun.Matches(src);
            foreach (var row in rows)
            {
                var slots = NumEither.Matches(row.Zh);
                if (slots.Count != shown.Count) continue;
                var values = new Dictionary<char, Queue<string>>();
                bool fits = true;
                for (int i = 0; i < slots.Count && fits; i++)
                {
                    var slot = slots[i].Value;
                    if (slot.Length == 1 && slot[0] >= 'A') { if (!values.TryGetValue(slot[0], out var q)) values[slot[0]] = q = new Queue<string>(); q.Enqueue(shown[i].Value); }
                    else if (slot != shown[i].Value) fits = false;      // a number the row itself holds must be the same
                }
                if (!fits) continue;
                var last = new Dictionary<char, string>();
                var text = NumSlot.Replace(row.En, m =>
                {
                    char c = m.Value[0];
                    if (values.TryGetValue(c, out var q) && q.Count > 0) last[c] = q.Dequeue();
                    if (last.TryGetValue(c, out var v)) return v;
                    fits = false;
                    return m.Value;
                });
                if (!fits) continue;
                en = text;
                return true;
            }
            return false;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char d = s[++i];
                    sb.Append(d == 'n' ? '\n' : d == 't' ? '\t' : d == 'r' ? '\r' : d);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>True if the text holds at least one Chinese character.</summary>
        public static bool HasHan(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) return true;
            }
            return false;
        }

        /// <summary>Exact match first, then a match that ignores outer whitespace and keeps it.</summary>
        public static bool TryTranslate(string src, out string en)
        {
            en = null;
            if (string.IsNullOrEmpty(src)) return false;
            if (BySource.TryGetValue(src, out en)) return true;
            // Many book pages and some lines of the game end their lines with CR LF, or carry a stray CR.
            // The tables hold every text without CR, so look it up that way.
            if (src.IndexOf('\r') >= 0) return TryTranslate(src.Replace("\r", ""), out en);
            int a = 0, b = src.Length;
            while (a < b && char.IsWhiteSpace(src[a])) a++;
            while (b > a && char.IsWhiteSpace(src[b - 1])) b--;
            if ((a != 0 || b != src.Length) && BySource.TryGetValue(src.Substring(a, b - a), out var core))
            {
                en = src.Substring(0, a) + core + src.Substring(b);
                return true;
            }
            if (src.IndexOf("<color=#", StringComparison.Ordinal) >= 0 && TryEmphasis(src, out en)) return true;
            if (TryNumber(a != 0 || b != src.Length ? src.Substring(a, b - a) : src, out var filled))
            {
                en = src.Substring(0, a) + filled + src.Substring(b);
                return true;
            }
            if (src.IndexOf("/等级", StringComparison.Ordinal) >= 0 && TryPerLevel(src, out en)) return true;
            if (TryPattern(src, out en)) return true;
            // The quest log puts three spaces before a step ("   击杀首领0/1"): the patterns are written
            // for the text without them.
            if ((a != 0 || b != src.Length) && TryPattern(src.Substring(a, b - a), out var inner))
            {
                en = src.Substring(0, a) + inner + src.Substring(b);
                return true;
            }
            return false;
        }

        static readonly Regex PerLevel = new Regex(@"(\d+(?:\.\d+)?)(%?)(?:\+\d+(?:\.\d+)?%?)?/等级", RegexOptions.CultureInvariant);

        /// <summary>
        /// A number slot the game fills with a formula that grows by level: "使敌人的着火条增加 100+150/等级，..."
        /// for the row "... 增加 N，...". The formula is taken for one number, the row is found with it, and
        /// the formula goes back into the English as "100+150/Level".
        /// </summary>
        static bool TryPerLevel(string src, out string en)
        {
            en = null;
            var found = new List<string>();
            for (int pass = 0; pass < 2; pass++)
            {
                bool keepPercent = pass == 1;
                found.Clear();
                bool anyPercent = false;
                string plain = PerLevel.Replace(src, m =>
                {
                    found.Add(m.Value.Replace("/等级", "/Level"));
                    string n = (7654300 + found.Count).ToString();
                    if (m.Groups[2].Length > 0) { anyPercent = true; if (keepPercent) return n + "%"; }
                    return n;
                });
                if (found.Count == 0) return false;
                if (keepPercent && !anyPercent) return false;
                if (!TryTranslate(plain, out var e)) continue;
                for (int i = 0; i < found.Count; i++)
                {
                    string n = (7654301 + i).ToString();
                    if (keepPercent && found[i].IndexOf('%') >= 0 && e.IndexOf(n + "%", StringComparison.Ordinal) >= 0) e = e.Replace(n + "%", found[i]);
                    else e = e.Replace(n, found[i]);
                }
                en = e;
                return true;
            }
            return false;
        }

        /// <summary>
        /// A line whose [emN] marks the game has already turned into colour tags: find it by its shape and
        /// give the English the colours the game chose, mark number by mark number.
        /// </summary>
        static bool TryEmphasis(string src, out string en)
        {
            en = null;
            if (ByEmShape.Count == 0 || !ByEmShape.TryGetValue(ColorTag.Replace(src, Mark), out var key)) return false;
            var colours = new Dictionary<string, string>(StringComparer.Ordinal);
            var marks = EmTag.Matches(key);
            var tags = ColorTag.Matches(src);
            if (marks.Count != tags.Count) return false;
            for (int i = 0; i < marks.Count; i++)
            {
                bool open = marks[i].Groups[1].Length == 0;
                if (open != tags[i].Groups[1].Success) return false;
                if (open) colours[marks[i].Groups[2].Value] = tags[i].Groups[1].Value;
            }
            bool ok = true;
            var text = EmTag.Replace(BySource[key], m =>
            {
                if (m.Groups[1].Length > 0) return "</color>";
                if (colours.TryGetValue(m.Groups[2].Value, out var c)) return "<color=" + c + ">";
                ok = false;
                return m.Value;
            });
            if (!ok) return false;
            en = text;
            return true;
        }

        static bool TryLines(string src, out string en)
        {
            en = null;
            var parts = src.Split('\n');
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!HasHan(parts[i])) continue;
                if (!TryTranslate(parts[i], out var line)) return false;     // one line here, so this does not come back to TryLines
                parts[i] = line;
                any = true;
            }
            if (!any) return false;
            en = string.Join("\n", parts);
            return true;
        }

        static bool TryPattern(string src, out string en)
        {
            en = null;
            if (Patterns.Count == 0 || !HasHan(src)) return false;
            if (PatternCache.TryGetValue(src, out en)) return en != null;
            List<string> missing = null;
            foreach (var p in Patterns)
            {
                var m = p.Key.Match(src);
                if (!m.Success) continue;
                string tpl = p.Value;
                bool whole = true;
                if (tpl.IndexOf("{{", StringComparison.Ordinal) >= 0)
                    tpl = GroupToken.Replace(tpl, t =>
                    {
                        var g = m.Groups[int.Parse(t.Groups[1].Value)].Value;
                        if (t.Groups[2].Length > 0)
                        {
                            // {{n/}}: one-character words the game glued without a separator ("拳掌指"), each by itself
                            var each = new List<string>();
                            foreach (char ch in g)
                            {
                                if (!TryTranslate(ch.ToString(), out var ce)) { whole = false; (missing ??= new List<string>()).Add(g); return g.Replace("$", "$$"); }
                                each.Add(ce);
                            }
                            return string.Join("/", each).Replace("$", "$$");
                        }
                        if (TryTranslate(g, out var ge)) return ge.Replace("$", "$$");
                                // A part we have no English for: this pattern does not give the text.
                        if (HasHan(g)) { whole = false; (missing ??= new List<string>()).Add(g); }
                        return g.Replace("$", "$$");
                    });
                // A pattern that fits the shape but not the words is not the last word: a later one may fit both.
                if (!whole) continue;
                en = m.Result(tpl);
                break;
            }
            // A text of several lines that the game put together from lines we know one by one: the effect
            // lines of a buff ("  伤害增加 20%\n  速度属性增加 20"). All lines or none.
            if (en == null && src.IndexOf('\n') >= 0 && TryLines(src, out var lines)) { en = lines; missing = null; }
            // Only when no pattern gave English are the parts worth a line in the log.
            if (en == null && missing != null) foreach (var g in missing) SeenLog.Untranslated("part", g, null);
            if (PatternCache.Count > 20000) PatternCache.Clear();
            PatternCache[src] = en;
            return en != null;
        }

        /// <summary>
        /// The game hands FairyGUI a strings file (languageCH / languageCHT). Swap in
        /// English for every key or source text we have and leave the rest alone.
        /// </summary>
        public static string RewriteUiXml(string xml, out int byKey, out int bySource, out int left)
        {
            byKey = bySource = left = 0;
            var doc = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            foreach (var e in doc.Root.Elements("string"))
            {
                var key = (string)e.Attribute("name");
                var val = e.Value;
                if (key != null && ByKey.TryGetValue(key, out var en)) { e.Value = en; byKey++; }
                else if (TryTranslate(val, out en)) { e.Value = en; bySource++; }
                else if (HasHan(val)) left++;
            }
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + doc.Root.ToString(SaveOptions.DisableFormatting);
        }
    }
}
