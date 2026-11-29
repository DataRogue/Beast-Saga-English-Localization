using System;
using System.IO;
using FairyGUI;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// The bundled Latin font. Unity 2021.3 will not make a usable dynamic font from a
    /// .ttf at runtime, so the font ships as a small asset bundle (tools/build_font_bundle.py
    /// builds it from the .ttf). It is wrapped in a FairyGUI DynamicFont and registered
    /// under an alias. A text box uses it while its text has no Chinese characters and
    /// goes back to the game's font when it does, so untranslated text never loses glyphs.
    /// </summary>
    internal static class Fonts
    {
        public const string Alias = "BS_Latin";

        static string _path;
        static bool _tried;
        static AssetBundle _bundle;
        static Font _font;
        static DynamicFont _dynamic;

        public static void Configure(string dir, string file)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new InvalidOperationException("no font set in the config (Font.File), keeping the game's font");
            var p = Path.Combine(dir, Path.ChangeExtension(file, ".bundle"));
            if (!File.Exists(p)) throw new FileNotFoundException("font bundle not found", p);
            _path = p;
            Compat.Note("font bundle: " + Path.GetFileName(p) + " (loads on first text)");
        }

        static bool Ensure()
        {
            if (_dynamic != null) return true;
            if (_tried || _path == null) return false;
            _tried = true;
            try
            {
                _bundle = AssetBundle.LoadFromFile(_path);
                if (_bundle == null) throw new InvalidOperationException("Unity would not open the font bundle");
                Font f = null;
                var all = _bundle.LoadAllAssets(Il2CppType.Of<Font>());
                if (all != null)
                    foreach (var o in all)
                    {
                        if (o == null) continue;
                        f = o.TryCast<Font>();
                        if (f != null) break;
                    }
                if (f == null) throw new InvalidOperationException("the bundle holds no font");
                Describe(f);
                if (!Usable(f)) throw new InvalidOperationException("the font loaded but gives no glyph for 'A'");
                f.hideFlags = HideFlags.HideAndDontSave;
                _font = f;
                _dynamic = new DynamicFont(Alias, f);
                FontManager.RegisterFont(_dynamic, Alias);
                Plugin.L.LogInfo("Latin font ready: " + Path.GetFileName(_path));
                return true;
            }
            catch (Exception e)
            {
                Plugin.L.LogWarning("latin-font is off: " + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        static bool Usable(Font f)
        {
            try
            {
                f.RequestCharactersInTexture("Aa", 32, FontStyle.Normal);
                return f.GetCharacterInfo('A', out var ci, 32, FontStyle.Normal) && ci.advance > 0;
            }
            catch (Exception e) { Plugin.L.LogInfo("glyph check failed: " + e.Message); return false; }
        }

        static void Describe(Font f)
        {
            string names = "";
            try { var n = f.fontNames; if (n != null) names = string.Join("|", n); } catch { }
            Plugin.L.LogInfo($"font from bundle: name='{f.name}' dynamic={f.dynamic} fontSize={f.fontSize} lineHeight={f.lineHeight} names='{names}'");
        }

        static readonly System.Collections.Generic.Dictionary<int, Font> UguiOriginal = new System.Collections.Generic.Dictionary<int, Font>();

        /// <summary>The same choice for a Unity UI text: Latin font for text without Chinese, its own font otherwise.</summary>
        public static void Apply(UnityEngine.UI.Text box, string text)
        {
            if (_path == null || string.IsNullOrEmpty(text)) return;
            if (!Ensure()) return;
            int id = box.GetInstanceID();
            if (!TextStore.HasHan(text))
            {
                if (UguiOriginal.ContainsKey(id)) return;
                UguiOriginal[id] = box.font;
                box.font = _font;
            }
            else if (UguiOriginal.TryGetValue(id, out var orig))
            {
                UguiOriginal.Remove(id);
                if (orig != null) box.font = orig;
            }
        }

        /// <summary>An input box whose grey hint is English: the hint and what is typed use the Latin font.</summary>
        public static void Apply(InputTextField box)
        {
            if (_path == null || box == null || !Ensure()) return;
            var fmt = box.textFormat;
            if (fmt == null || !string.IsNullOrEmpty(fmt.font)) return;
            fmt.font = Alias;
            box.textFormat = fmt;
        }

        /// <summary>Pick the font for the text this box is about to show.</summary>
        static readonly System.Text.RegularExpressions.Regex TemplateSample = new System.Text.RegularExpressions.Regex(@"\{\w+=[^{}]*\}");

        public static void Apply(GTextField box, string text)
        {
            if (_path == null || string.IsNullOrEmpty(text)) return;
            if (!Ensure()) return;
            var fmt = box.textFormat;
            if (fmt == null) return;
            var cur = fmt.font;
            // A template's own sample values ({t0=时间}) are never shown: the game writes the real value in
            // later, without setting the text again. Judge the text without them, or the box keeps the game's
            // font for good (the quest tracker, "Wait until ...").
            if (text.IndexOf('{') >= 0) text = TemplateSample.Replace(text, "");
            if (!TextStore.HasHan(text))
            {
                if (string.IsNullOrEmpty(cur)) { fmt.font = Alias; box.textFormat = fmt; }
            }
            else if (cur == Alias) { fmt.font = ""; box.textFormat = fmt; }
        }
    }
}
