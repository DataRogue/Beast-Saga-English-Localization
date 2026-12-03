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
    ///   hashed*.tsv  : the same rows as they ship, keyed on a hash of the Chinese (tools/hash_text.py):
    ///                  the packages carry none of the game's text. Every table below is keyed on Hash(text),
    ///                  so both kinds of file give the same tables.
    ///   ui_keys*.tsv : FairyGUI string key TAB English (matched on the game's own UI key)
    ///   patterns*.tsv: regex TAB replacement, for text the game builds at run time
    ///                  (the regex must match the whole text; $1.. are the captures as
    ///                  they are, {{1}}.. are the captures looked up in the translations)
    /// In both files \n, \t and \\ are escapes, lines starting with # are comments.
    /// </summary>
    internal static class TextStore
    {
        static readonly Dictionary<ulong, string> BySource = new Dictionary<ulong, string>();
        static readonly Dictionary<string, string> ByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        // Fragments: rows whose Chinese begins or ends with a space (" 施展了 ", " 对 "), by the text without it.
        // The game glues a line of its battle log from such words; cut at its spaces, the words come without them.
        static readonly Dictionary<ulong, string> ByCore = new Dictionary<ulong, string>();
        public static int CoreCount => ByCore.Count;
        static readonly List<KeyValuePair<Regex, string>> Patterns = new List<KeyValuePair<Regex, string>>();
        static readonly Regex GroupToken = new Regex(@"\{\{(\d+)(/?)\}\}", RegexOptions.CultureInvariant);
        static readonly Dictionary<string, string> PatternCache = new Dictionary<string, string>(StringComparer.Ordinal);
        public static int PatternCount => Patterns.Count;

        // Story lines mark names as [em2]...[/em2]; the game turns the marks into <color=#rrggbbaa>...</color>
        // before it asks for the text. Index those lines by the text with every mark taken out of the picture.
        sealed class EmRow { public string Marks, En; }      // Marks: the row's [emN] marks in order, "2 /2 3 /3"
        static readonly Dictionary<ulong, EmRow> ByEmShape = new Dictionary<ulong, EmRow>();
        static readonly Regex EmTag = new Regex(@"\[(/?)em(\d)\]", RegexOptions.CultureInvariant);
        static readonly Regex ColorTag = new Regex(@"<color=(#[0-9a-fA-F]{6,8})>|</color>", RegexOptions.CultureInvariant);
        const string Mark = "\u0001";
        public static int EmCount => ByEmShape.Count;

        // Effect texts keep a letter where the game writes a number at run time: "速度属性增加 N" is shown as
        // "速度属性增加 10", "K%" as "25%", "T 回合" as "2 回合". Index those rows by their shape, every letter slot
        // and every number taken out, and find a shown text by the same shape.
        sealed class NumRow { public string[] Slots; public string En; }      // Slots: the letters and numbers of the Chinese, in order
        static readonly Dictionary<ulong, List<NumRow>> ByNumShape = new Dictionary<ulong, List<NumRow>>();
        static readonly Regex NumSlot = new Regex(@"(?<![A-Za-z])[NKTM](?![A-Za-z])", RegexOptions.CultureInvariant);
        static readonly Regex NumRun = new Regex(@"-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
        static readonly Regex NumEither = new Regex(@"(?<![A-Za-z])[NKTM](?![A-Za-z])|-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
        public static int NumCount { get; private set; }

        public static int Count => BySource.Count;

        /// <summary>64-bit FNV-1a over the UTF-16 code units of the text (tools/hash_text.py does the same).</summary>
        public static ulong Hash(string s)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 1099511628211UL; }
            return h;
        }

        static bool Src(string s, out string en) => BySource.TryGetValue(Hash(s), out en);
        static bool HasSrc(string s) => BySource.ContainsKey(Hash(s));
        public static int KeyCount => ByKey.Count;

        public static void Load(string dir)
        {
            if (!Directory.Exists(dir)) { Plugin.L.LogWarning("No text folder at " + dir); return; }
            // In the order of their names, whatever order the file system gives: the first pattern that fits wins,
            // and patterns_before_code.tsv counts on being read before patterns_code.tsv.
            var files = Directory.GetFiles(dir, "*.tsv");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            // Plain rows (Chinese TAB English) in the order read, a later row for the same text replacing the
            // earlier one; the fragment, marked-line and number tables are worked out from them at the end.
            var plain = new Dictionary<string, string>(StringComparer.Ordinal);
            var emKey = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var f in files)
            {
                var name = Path.GetFileName(f);
                bool patterns = name.StartsWith("patterns", StringComparison.OrdinalIgnoreCase);
                bool hashed = name.StartsWith("hashed", StringComparison.OrdinalIgnoreCase);
                bool keys = name.StartsWith("ui_keys", StringComparison.OrdinalIgnoreCase);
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
                    if (hashed) { if (LoadHashed(raw, tab)) n++; continue; }
                    var k = Unescape(raw.Substring(0, tab));
                    var v = Unescape(raw.Substring(tab + 1));
                    if (v.Length == 0) continue;
                    if (keys) { ByKey[k] = v; n++; continue; }
                    plain[k] = v;
                    if (k.IndexOf("[em", StringComparison.Ordinal) >= 0) emKey[EmTag.Replace(k, Mark)] = k;
                    n++;
                }
                Plugin.L.LogInfo($"text/{name}: {n} rows");
            }
            if (plain.Count == 0) return;
            foreach (var kv in plain) BySource[Hash(kv.Key)] = kv.Value;
            var core = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in plain)
            {
                int kl = kv.Key.Length;
                if (kl > 1 && kl <= 16 && (kv.Key[0] == ' ' || kv.Key[kl - 1] == ' ') && HasHan(kv.Key))
                {
                    var c = kv.Key.Trim();
                    if (c.Length > 0 && !plain.ContainsKey(c) && !core.ContainsKey(c)) core[c] = kv.Value.Trim();
                }
            }
            foreach (var kv in core) ByCore[Hash(kv.Key)] = kv.Value;
            foreach (var kv in emKey) ByEmShape[Hash(kv.Key)] = new EmRow { Marks = MarksOf(kv.Value), En = plain[kv.Value] };
            foreach (var kv in plain)
            {
                if (!NumSlot.IsMatch(kv.Key) || !HasHan(kv.Key) || !NumSlot.IsMatch(kv.Value)) continue;
                // Without outer whitespace: a shown text is asked for trimmed (its own whitespace goes back around
                // the English), and six rows end in a space ("…则中毒增加 N ") and were never found.
                string zh = kv.Key.Trim(), e = kv.Value.Trim();
                var slots = new List<string>();
                foreach (Match m in NumEither.Matches(zh)) slots.Add(m.Value);
                AddNum(Hash(NumEither.Replace(zh, Mark)), new NumRow { Slots = slots.ToArray(), En = e });
            }
        }

        static void AddNum(ulong shape, NumRow row)
        {
            if (!ByNumShape.TryGetValue(shape, out var list)) ByNumShape[shape] = list = new List<NumRow>();
            list.Add(row);
            NumCount++;
        }

        static string MarksOf(string key)
        {
            var sb = new StringBuilder();
            foreach (Match m in EmTag.Matches(key)) { if (sb.Length > 0) sb.Append(' '); sb.Append(m.Groups[1].Value).Append(m.Groups[2].Value); }
            return sb.ToString();
        }

        /// <summary>A row of hashed.tsv: kind TAB hash TAB [marks or slots TAB] English.</summary>
        static bool LoadHashed(string raw, int tab)
        {
            var kind = raw.Substring(0, tab);
            int t2 = raw.IndexOf('\t', tab + 1);
            if (t2 < 0 || !ulong.TryParse(raw.Substring(tab + 1, t2 - tab - 1), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var h)) return false;
            string rest = raw.Substring(t2 + 1), extra = null;
            if (kind == "e" || kind == "n")
            {
                int t3 = rest.IndexOf('\t');
                if (t3 < 0) return false;
                extra = rest.Substring(0, t3);
                rest = rest.Substring(t3 + 1);
            }
            var en = Unescape(rest);
            switch (kind)
            {
                case "h": if (en.Length == 0) return false; BySource[h] = en; return true;
                case "c": ByCore[h] = en; return true;
                case "e": ByEmShape[h] = new EmRow { Marks = extra, En = en }; return true;
                case "n": AddNum(h, new NumRow { Slots = extra.Length == 0 ? new string[0] : extra.Split(' '), En = en }); return true;
            }
            return false;
        }

        /// <summary>A text with numbers in it that is a row with letter slots (N, K, T, M) once the numbers are
        /// taken for the letters: the row's English with the same numbers.</summary>
        static bool TryNumber(string src, out string en)
        {
            en = null;
            if (ByNumShape.Count == 0) return false;
            bool digit = false;
            foreach (var ch in src) if (ch >= '0' && ch <= '9') { digit = true; break; }
            if (!digit) return false;
            if (TryNumber(src, NumRun, out en)) return true;
            // "受到外伤-K%" is shown as "受到外伤-25%": the minus belongs to the row, not to the number. The first
            // try took it for the number's sign and found no row of that shape.
            return src.IndexOf('-') >= 0 && TryNumber(src, NumPlain, out en);
        }

        static readonly Regex NumPlain = new Regex(@"\d+(?:\.\d+)?", RegexOptions.CultureInvariant);

        static bool TryNumber(string src, Regex run, out string en)
        {
            en = null;
            if (!ByNumShape.TryGetValue(Hash(run.Replace(src, Mark)), out var rows)) return false;
            var shown = run.Matches(src);
            foreach (var row in rows)
            {
                var slots = row.Slots;
                if (slots.Length != shown.Count) continue;
                var values = new Dictionary<char, Queue<string>>();
                bool fits = true;
                for (int i = 0; i < slots.Length && fits; i++)
                {
                    var slot = slots[i];
                    if (slot.Length == 1 && slot[0] >= 'A') { if (!values.TryGetValue(slot[0], out var q)) values[slot[0]] = q = new Queue<string>(); q.Enqueue(shown[i].Value); }
                    else if (slot != shown[i].Value && slot.TrimStart('-') != shown[i].Value) fits = false;      // a number the row itself holds must be the same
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

        /// <summary>
        /// English for a text: a row or a pattern (Known), and when there is none, the text taken apart
        /// along its marks, brackets, numbers and punctuation and put together again from the rows of its
        /// pieces (TryPieces). The second step is what makes a text the game glued together at run time
        /// readable without a pattern written for its exact shape.
        /// </summary>
        public static bool TryTranslate(string src, out string en)
        {
            // before the patterns: "感知{0}" would take "感知18 拳法10 " as one value
            if (!string.IsNullOrEmpty(src) && (src[src.Length - 1] == ' ' || src[src.Length - 1] == '\u3000') && TryList(src, true, out en)) return true;
            if (Known(src, out en)) return true;
            if (string.IsNullOrEmpty(src) || !HasHan(src)) return false;
            if (TryPieces(src, out en)) return true;
            return TrySpoken(src, out en);
        }

        static readonly Regex Spoken = new Regex(@"^([^:：\n\[\]{}<>]{1,12})[:：](\s*)([\s\S]+)$", RegexOptions.CultureInvariant);
        public static int SpokenDone { get; private set; }

        /// <summary>
        /// The last resort for "name:line", the shape of a spoken line in the talk box: the line is a row, the
        /// speaker's name has no English (GitHub issue 35: a name a script gave the speaker in the middle of a
        /// conversation, ChangeActorName, which no table of the game holds). A name without English must not
        /// cost the line: the line is given in English behind the name as it is, and the name goes to
        /// logs/untranslated.tsv.
        /// </summary>
        static bool TrySpoken(string src, out string en)
        {
            en = null;
            if (src.Length < 4 || src.Length > 1200) return false;
            int c = src.IndexOf(':'), d = src.IndexOf('：');
            if (c < 0 || (d >= 0 && d < c)) c = d;
            if (c < 1 || c > 12) return false;
            var m = Spoken.Match(src);
            if (!m.Success) return false;
            var line = m.Groups[3].Value;
            if (!HasHan(line) || !Known(line, out var said)) return false;
            en = m.Groups[1].Value + ":" + (m.Groups[2].Length > 0 ? m.Groups[2].Value : " ") + said;
            SpokenDone++;
            if (!Quiet) SeenLog.Untranslated("speaker", m.Groups[1].Value, null);
            return true;
        }

        /// <summary>Exact match first, then a match that ignores outer whitespace and keeps it, then the patterns.</summary>
        static bool Known(string src, out string en)
        {
            en = null;
            if (string.IsNullOrEmpty(src)) return false;
            if (Src(src, out en)) return true;
            // Many book pages and some lines of the game end their lines with CR LF, or carry a stray CR.
            // The tables hold every text without CR, so look it up that way.
            if (src.IndexOf('\r') >= 0) return Known(src.Replace("\r", ""), out en);
            int a = 0, b = src.Length;
            while (a < b && char.IsWhiteSpace(src[a])) a++;
            while (b > a && char.IsWhiteSpace(src[b - 1])) b--;
            if ((a != 0 || b != src.Length) && Src(src.Substring(a, b - a), out var core))
            {
                en = src.Substring(0, a) + core + src.Substring(b);
                return true;
            }
            if (TryBig(a != 0 || b != src.Length ? src.Substring(a, b - a) : src, out var big))
            {
                en = src.Substring(0, a) + big + src.Substring(b);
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

        // ---- lists: what the game wrote in a loop, each item with a space or two behind it ----

        static readonly Regex ListCut = new Regex(@"[ \u3000]+", RegexOptions.CultureInvariant);
        static readonly Regex NameNumber = new Regex(@"^([^\d\s]+?)(\d+(?:\.\d+)?%?)$", RegexOptions.CultureInvariant);

        /// <summary>
        /// A list the game builds in a loop: every item followed by one or two spaces, the last one too
        /// ("感知18 拳法10 " as what a manual requires, "剑  腿  指  " as the weapons a companion can use). In
        /// Chinese the items stand apart by themselves; English names are several words, and a space between
        /// two names is no longer a border (GitHub issue 31: "Serpent Belly Crawl Physique 25"). The items come
        /// out with ", " between them. Only a text of names and numbers is a list, and every item must be a
        /// row, fit a pattern, or be a row with a number behind it. With "loop" false, three names or more
        /// with spaces between them count as a list without the space at the end.
        /// </summary>
        static bool TryList(string src, bool loop, out string en)
        {
            en = null;
            int n = src.Length;
            if (n < 4 || n > 200) return false;
            bool trailing = src[n - 1] == ' ' || src[n - 1] == '\u3000';
            if (loop && !trailing) return false;
            bool han = false, gap = false;
            for (int i = 0; i < n; i++)
            {
                char c = src[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) { han = true; continue; }
                if (c == ' ' || c == '\u3000') { if (i > 0 && i < n - 1) gap = true; continue; }
                if ((c >= '0' && c <= '9') || c == '%' || c == '.') continue;
                return false;
            }
            if (!han || !gap) return false;
            var core = src.Trim(' ', '\u3000');
            if (HasSrc(src) || HasSrc(core)) return false;      // a row of its own
            var items = ListCut.Split(core);
            if (items.Length < (trailing ? 2 : 3)) return false;
            var sb = new StringBuilder(n * 3);
            foreach (var item in items)
            {
                if (item.Length == 0 || item.Length > 14 || !HasHan(item)) return false;
                string e;
                if (!Known(item, out e))
                {
                    var m = NameNumber.Match(item);
                    if (!m.Success || !Src(m.Groups[1].Value, out var name)) return false;
                    e = name + " " + m.Groups[2].Value;
                }
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(e.Trim());
            }
            en = sb.ToString();
            if (!Quiet) SeenLog.Glued(src, en);
            return true;
        }

        static readonly Regex Big = new Regex(@"^(\d+(?:\.\d+)?)(千|万|亿)$", RegexOptions.CultureInvariant);

        /// <summary>A count the game shortens with a Chinese unit ("5千" for 5000 coins in the pack, "1.2万"):
        /// the same count with K, M or B.</summary>
        static bool TryBig(string src, out string en)
        {
            en = null;
            if (src.Length < 2 || src.Length > 12) return false;
            char u = src[src.Length - 1];
            if (u != '千' && u != '万' && u != '亿') return false;
            var m = Big.Match(src);
            if (!m.Success || !double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n)) return false;
            double v = n * (u == '千' ? 1e3 : u == '万' ? 1e4 : 1e8);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            en = v < 1e6 ? (v / 1e3).ToString("0.#", inv) + "K" : v < 1e9 ? (v / 1e6).ToString("0.##", inv) + "M" : (v / 1e9).ToString("0.##", inv) + "B";
            return true;
        }

        // ---- pieces: a text the game glued together, for which no row and no pattern stands ----

        // The cuts, coarsest first. A piece that is a row (or fits a pattern) is taken whole; only a piece
        // without English is cut again at the next finer level.
        static readonly Regex[] Cuts =
        {
            new Regex(@"(\[/?[a-zA-Z]+\d?(?:=[^\[\]]*)?\]|</?[a-zA-Z]+(?:=[^<>]*)?>|\r?\n)", RegexOptions.CultureInvariant),   // marks and line ends
            new Regex(@"([（）()【】《》「」『』\[\]{}])", RegexOptions.CultureInvariant),                                      // brackets
            new Regex(@"([：:])", RegexOptions.CultureInvariant),
            new Regex(@"([ \u3000\t]+)", RegexOptions.CultureInvariant),                                                  // spaces before numbers: "25级 name" keeps "25级" for a pattern
            new Regex(@"([+\-－]?\d+(?:\.\d+)?%?(?:[/\-~～]\d+(?:\.\d+)?%?)?)", RegexOptions.CultureInvariant),            // numbers, "8-20", "1/3"
            new Regex(@"([，、；。,;！？!?…·•×/|+＋=→]+)", RegexOptions.CultureInvariant),
        };
        static readonly Dictionary<string, string> PieceCache = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Regex SpaceRun = new Regex(@"(?<=\S) {2,}", RegexOptions.CultureInvariant);
        static readonly Regex SpaceBefore = new Regex(@" +(?=[,.;:!?)\]])", RegexOptions.CultureInvariant);
        static readonly Regex SpaceAfterOpen = new Regex(@"(?<=[(]) +", RegexOptions.CultureInvariant);
        static readonly Regex ColonTight = new Regex(@"(?<=[A-Za-z)]):(?=[^\s/])", RegexOptions.CultureInvariant);
        static readonly Regex OpenTight = new Regex(@"(?<=[A-Za-z0-9%,.:;!?\]])\((?=[A-Za-z])", RegexOptions.CultureInvariant);
        static readonly Regex TrailSpace = new Regex(@"(?<=[)\].,;:!?""]) +(?=\n|$)", RegexOptions.CultureInvariant);
        /// <summary>Set while the dev command "selftest" asks for thousands of made-up texts: nothing goes to the logs.</summary>
        public static bool Quiet;
        [ThreadStatic] static int _inPattern;
        public static int PiecesDone { get; private set; }
        public static string PiecesLast = "";
        [ThreadStatic] static int _pieceDepth;

        /// <summary>
        /// The text cut into pieces, every piece with Chinese in it found in the tables, and the English
        /// put together in the same order with the marks and numbers as they were. All pieces or nothing.
        /// What was made this way is written to logs/glued.tsv: a place where a pattern could word it better.
        /// </summary>
        static bool TryPieces(string src, out string en)
        {
            en = null;
            if (_pieceDepth > 0 || src.Length > 1200) return false;      // the pieces themselves are looked up with Known only
            if (PieceCache.TryGetValue(src, out en)) return en != null;
            _pieceDepth++;
            try
            {
                var sb = new StringBuilder(src.Length * 2);
                List<string> missing = null;
                bool ok = Piece(src, 0, sb, ref missing);
                // one piece only, and that one unknown: nothing was learned, the caller logs the whole text
                if (ok) { en = Tidy(sb.ToString()); PiecesDone++; PiecesLast = src + " => " + en; if (!Quiet) SeenLog.Glued(src, en); }
                // The pieces without English are worth a line only for a whole text: a part a pattern asked about
                // (_inPattern) is often a wrong cut, and the pattern after it gives the text.
                else if (missing != null && !Quiet && _inPattern == 0) foreach (var m in missing) if (m != src) SeenLog.Untranslated("piece", m, null);
            }
            catch (Exception e) { Plugin.L.LogWarning("pieces: " + e.Message); en = null; }
            finally { _pieceDepth--; }
            if (PieceCache.Count > 20000) PieceCache.Clear();
            PieceCache[src] = en;
            return en != null;
        }

        static bool Piece(string s, int level, StringBuilder sb, ref List<string> missing)
        {
            if (s.Length == 0) return true;
            if (!HasHan(s)) { Join(sb, Punct(s)); return true; }
            if (Known(s, out var whole)) { Join(sb, whole); return true; }
            if (level <= 3 && TryList(s, false, out var list)) { Join(sb, list); return true; }
            for (int l = level; l < Cuts.Length; l++)
            {
                var parts = Cuts[l].Split(s);
                if (parts.Length < 2) continue;
                bool all = true;
                for (int i = 0; i < parts.Length; i++)
                {
                    var part = parts[i];
                    if (part.Length == 0) continue;
                    if ((i & 1) == 1)
                    {
                        // a row that holds its own brackets: "（已装备）"
                        if (l == 1 && i + 2 < parts.Length && parts[i + 1].Length > 0 && HasHan(parts[i + 1])
                            && !Known(parts[i + 1], out _) && Known(part + parts[i + 1] + parts[i + 2], out var boxed))
                        { Join(sb, boxed); i += 2; continue; }
                        if (l == 0) sb.Append(part); else Join(sb, Punct(part));
                        continue;
                    }
                    // a row that holds its own separator: the label "所属门派：" in front of a value. The game
                    // writes the colon in either width, so both are asked.
                    if (l >= 1 && i + 1 < parts.Length && HasHan(part) && !Known(part, out _) && WithSep(part, parts[i + 1], out var held))
                    { Join(sb, held); i++; continue; }
                    if (!Piece(part, l + 1, sb, ref missing)) all = false;      // go on, so that every missing piece is noted
                }
                return all;
            }
            if (Words(s, out var words)) { Join(sb, words); return true; }
            // a word the game glues in with its own spaces around it: the row is " 施展了 "
            if (ByCore.TryGetValue(Hash(s), out var frag)) { Join(sb, frag); return true; }
            (missing ??= new List<string>()).Add(s);
            return false;
        }

        static bool WithSep(string part, string sep, out string en)
        {
            en = null;
            if (sep.Length == 0 || sep.Length > 2) return false;
            if (Known(part + sep, out en)) return true;
            string other = sep == ":" ? "：" : sep == "：" ? ":" : null;
            return other != null && Known(part + other, out en);
        }

        /// <summary>A run of Chinese without a separator that is two or three rows written one behind the
        /// other ("道具不足" and the name of an item): the fewest rows that give the whole run.</summary>
        static bool Words(string s, out string en)
        {
            en = null;
            int n = s.Length;
            if (n < 4 || n > 16) return false;
            for (int a = 2; a <= n - 2; a++)
                if (Src(s.Substring(0, a), out var x) && Src(s.Substring(a), out var y)) { en = x + " " + y; return true; }
            if (n < 6) return false;
            for (int a = 2; a <= n - 4; a++)
            {
                if (!Src(s.Substring(0, a), out var x)) continue;
                for (int b = a + 2; b <= n - 2; b++)
                    if (Src(s.Substring(a, b - a), out var y) && Src(s.Substring(b), out var z)) { en = x + " " + y + " " + z; return true; }
            }
            return false;
        }

        static bool WordChar(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '%' || c > 0xBF && c < 0x250;

        // Two pieces that both end and begin with a letter or a digit get a space between them ("Staff" "60").
        static void Join(StringBuilder sb, string piece)
        {
            if (piece.Length == 0) return;
            if (sb.Length > 0 && WordChar(sb[sb.Length - 1]) && WordChar(piece[0])) sb.Append(' ');
            sb.Append(piece);
        }

        static string Punct(string s)
        {
            StringBuilder sb = null;
            for (int i = 0; i < s.Length; i++)
            {
                string to;
                switch (s[i])
                {
                    case '（': to = " ("; break;
                    case '）': to = ") "; break;
                    case '：': to = ": "; break;
                    case '，': case '、': to = ", "; break;
                    case '；': to = "; "; break;
                    case '。': to = ". "; break;
                    case '！': to = "! "; break;
                    case '？': to = "? "; break;
                    case '【': to = " ["; break;
                    case '】': to = "] "; break;
                    case '《': case '「': case '『': to = " \""; break;
                    case '》': case '」': case '』': to = "\" "; break;
                    case '…': to = "..."; break;
                    case '－': to = "-"; break;
                    case '＋': to = "+"; break;
                    case '～': to = "~"; break;
                    case '\u3000': to = " "; break;
                    default: to = null; break;
                }
                if (to == null) { sb?.Append(s[i]); continue; }
                (sb ??= new StringBuilder(s, 0, i, s.Length + 8)).Append(to);
            }
            return sb == null ? s : sb.ToString();
        }

        static string Tidy(string s)
        {
            s = ColonTight.Replace(s, ": ");
            s = OpenTight.Replace(s, " (");
            s = SpaceBefore.Replace(s, "");
            s = SpaceAfterOpen.Replace(s, "");
            s = SpaceRun.Replace(s, " ");
            s = TrailSpace.Replace(s, "");
            return s;
        }

        /// <summary>For the dev commands "tr" and "selftest": the way the English was found, and the English.</summary>
        public static string Explain(string src, out string en)
        {
            if (Src(src, out en)) return "row";
            if (Known(src, out en)) return "shape";
            PieceCache.Remove(src);
            if (TryPieces(src, out en)) return "pieces";
            if (TrySpoken(src, out en)) return "spoken";
            en = "";
            return "none";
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
            if (ByEmShape.Count == 0 || !ByEmShape.TryGetValue(Hash(ColorTag.Replace(src, Mark)), out var row)) return false;
            var colours = new Dictionary<string, string>(StringComparer.Ordinal);
            var marks = row.Marks.Length == 0 ? new string[0] : row.Marks.Split(' ');
            var tags = ColorTag.Matches(src);
            if (marks.Length != tags.Count) return false;
            for (int i = 0; i < marks.Length; i++)
            {
                bool open = marks[i][0] != '/';
                if (open != tags[i].Groups[1].Success) return false;
                if (open) colours[marks[i]] = tags[i].Groups[1].Value;
            }
            bool ok = true;
            var text = EmTag.Replace(row.En, m =>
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
            _inPattern++;
            try
            {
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
            }
            finally { _inPattern--; }
            // A text of several lines that the game put together from lines we know one by one: the effect
            // lines of a buff ("  伤害增加 20%\n  速度属性增加 20"). All lines or none.
            if (en == null && src.IndexOf('\n') >= 0 && TryLines(src, out var lines)) { en = lines; missing = null; }
            // Only when no pattern gave English are the parts worth a line in the log.
            if (en == null && missing != null && !Quiet && _inPattern == 0) foreach (var g in missing) SeenLog.Untranslated("part", g, null);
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
