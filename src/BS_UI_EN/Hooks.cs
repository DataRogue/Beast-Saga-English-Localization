using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using FairyGUI;
using HarmonyLib;

namespace BeastSagaEN
{
    /// <summary>
    /// Where English enters the game. Four doors, from most to least specific:
    ///   ui-strings-file  the FairyGUI strings file the game loads for its language setting (by UI key)
    ///   story-text       DialogueSystemController.StringLanguage, the game's own per-language step for dialogue
    ///   data-text        SolGameHelp.AutoLanguage, the same step for names, descriptions and other data
    ///   ui-text          GTextField.text, the last stop before any FairyGUI text is drawn (catch-all, and the log)
    ///   ui-prompt        InputTextField.promptText, the grey hint inside an empty input box (Search)
    ///   ugui-text        UnityEngine.UI.Text.text, the same for the few screens built with Unity's own UI
    ///   tmp-text         TMP_Text.text, the same for TextMeshPro text (the dialogue box)
    /// Each installs in its own method so a missing game type only switches that one off.
    /// </summary>
    internal static class Hooks
    {
        static Harmony _h;

        // The record of each door, held here so the hooks check it without a lookup: a door that keeps failing at
        // run time is switched off by Compat and its hook returns at once from then on.
        static readonly Feature FStrings = Compat.Get("ui-strings-file"), FStory = Compat.Get("story-text"), FData = Compat.Get("data-text"),
            FCode = Compat.Get("code-text"), FSimple = Compat.Get("simplified-source"), FUi = Compat.Get("ui-text"), FPrompt = Compat.Get("ui-prompt"),
            FSearch = Compat.Get("search-english"), FUgui = Compat.Get("ugui-text"), FTmp = Compat.Get("tmp-text"), FFont = Compat.Get("latin-font"),
            FLayout = Compat.Get("layout-rules"), FHold = Compat.Get("size-hold"), FMatch = Compat.Get("size-match"), FWrap = Compat.Get("word-wrap"),
            FDetail = Compat.Get("detail-panel");

        public static void Install(Harmony h)
        {
            _h = h;
            Compat.Try("ui-strings-file", InstallUiStringsFile);
            Compat.Try("story-text", InstallStoryText);
            Compat.Try("data-text", InstallDataText);
            Compat.Try("code-text", InstallCodeText);
            if (Plugin.SimplifiedSource.Value) Compat.Try("simplified-source", InstallSimplifiedSource);
            Compat.Try("ui-text", InstallUiText);
            Compat.Try("ui-prompt", InstallUiPrompt);
            Compat.Try("search-english", InstallSearch);
            Compat.Try("ugui-text", InstallUguiText);
            Compat.Try("tmp-text", InstallTmpText);
            Compat.Try("latin-font", () => Fonts.Configure(System.IO.Path.Combine(Plugin.Dir, "fonts"), Plugin.FontFile.Value));
            Compat.Try("layout-rules", () => Layout.Load(System.IO.Path.Combine(Plugin.Dir, "layout.json")));
            Compat.Try("size-hold", InstallSizeHold);
        }

        static MethodInfo Need(Type t, string name, params Type[] args)
        {
            var m = args.Length == 0 ? AccessTools.Method(t, name) : AccessTools.Method(t, name, args);
            if (m == null) throw new MissingMethodException(t.FullName, name);
            return m;
        }

        static HarmonyMethod Mine(string name) =>
            new HarmonyMethod(typeof(Hooks).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));

        // ---- ui-strings-file -------------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallUiStringsFile()
        {
            _h.Patch(Need(typeof(FGUIHelp), "ChangeLanguage", typeof(string)), prefix: Mine(nameof(ChangeLanguagePrefix)));
        }

        static void ChangeLanguagePrefix(ref string __0)
        {
            if (!FStrings.Ok) return;
            try
            {
                if (string.IsNullOrEmpty(__0)) return;
                __0 = TextStore.RewriteUiXml(__0, out int byKey, out int bySource, out int left);
                Plugin.L.LogInfo($"UI strings file: {byKey} by key, {bySource} by source text, {left} still Chinese");
            }
            catch (Exception e) { Plugin.L.LogWarning("ui-strings-file: " + e.Message); }
        }

        // ---- story-text ------------------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallStoryText()
        {
            _h.Patch(Need(typeof(PixelCrushers.DialogueSystem.DialogueSystemController), "StringLanguage", typeof(string)),
                prefix: Mine(nameof(StringLanguagePrefix)));
        }

        static bool StringLanguagePrefix(ref string __result, string __0) { long t = Perf.Start(); var r = StringLanguagePrefixBody(ref __result, __0); Perf.Stop(Perf.StoryText, t); return r; }
        static bool StringLanguagePrefixBody(ref string __result, string __0)
        {
            if (!FStory.Ok) return true;
            try
            {
                if (TextStore.TryTranslate(__0, out var en)) { __result = en; return false; }
                if (!string.IsNullOrEmpty(__0) && TextStore.HasHan(__0)) SeenLog.Untranslated("story", __0, null);
            }
            catch (Exception e) { Once("story-text", e); }
            return true;
        }

        // ---- data-text -------------------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallDataText()
        {
            _h.Patch(Need(typeof(SolGameHelp), "AutoLanguage", typeof(string)), prefix: Mine(nameof(AutoLanguagePrefix)));
        }

        static bool AutoLanguagePrefix(ref string __result, string __0) { long t = Perf.Start(); var r = AutoLanguagePrefixBody(ref __result, __0); Perf.Stop(Perf.DataText, t); return r; }
        static bool AutoLanguagePrefixBody(ref string __result, string __0)
        {
            if (!FData.Ok) return true;
            try
            {
                if (TextStore.TryTranslate(__0, out var en)) { __result = en; return false; }
                if (!string.IsNullOrEmpty(__0) && TextStore.HasHan(__0)) SeenLog.Untranslated("data", __0, null);
            }
            catch (Exception e) { Once("data-text", e); }
            return true;
        }

        // ---- code-text -------------------------------------------------------
        // Chinese the code writes itself: numerals, the names of the twelve hours, old-style times.

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallCodeText()
        {
            _h.Patch(Need(typeof(SolGameHelp), "NumberToString", typeof(int)), postfix: Mine(nameof(NumberPostfix)));
            _h.Patch(Need(typeof(SolGameHelp), "GetTimeHourName", typeof(int)), postfix: Mine(nameof(CodeTextPostfix)));
            _h.Patch(Need(typeof(SolGameHelp), "TimeToOldTimeChin", typeof(int)), postfix: Mine(nameof(CodeTextPostfix)));
        }

        static void NumberPostfix(ref string __result, int __0)
        {
            if (!FCode.Ok) return;
            try
            {
                if (string.IsNullOrEmpty(__result) || !TextStore.HasHan(__result)) return;
                __result = TextStore.TryTranslate(__result, out var en) ? en : __0.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception e) { Once("code-text", e); }
        }

        static void CodeTextPostfix(ref string __result)
        {
            if (!FCode.Ok) return;
            try
            {
                if (string.IsNullOrEmpty(__result) || !TextStore.HasHan(__result)) return;
                if (TextStore.TryTranslate(__result, out var en)) __result = en;
                else SeenLog.Untranslated("code", __result, null);
            }
            catch (Exception e) { Once("code-text", e); }
        }

        // ---- simplified-source -----------------------------------------------
        // The game's language setting is Simplified (1) or Traditional (2). English is matched
        // on Simplified source text, so the game is kept on Simplified underneath. The saved
        // setting is not rewritten.

        const int Simplified = 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallSimplifiedSource()
        {
            _h.Patch(Need(typeof(ParaManager), "LoadLanguageSetting"), postfix: Mine(nameof(LoadLanguagePostfix)));
            var set = AccessTools.PropertySetter(typeof(ParaManager), "UseLanguage");
            if (set == null) throw new MissingMethodException("ParaManager", "set_UseLanguage");
            _h.Patch(set, prefix: Mine(nameof(UseLanguagePrefix)));
            var dset = AccessTools.PropertySetter(typeof(PixelCrushers.DialogueSystem.DialogueSystemController), "UseLanguage");
            if (dset == null) throw new MissingMethodException("DialogueSystemController", "set_UseLanguage");
            _h.Patch(dset, prefix: Mine(nameof(UseLanguagePrefix)));
        }

        static void LoadLanguagePostfix(ref int __result) { if (FSimple.Ok) __result = Simplified; }
        static void UseLanguagePrefix(ref int __0) { if (FSimple.Ok) __0 = Simplified; }

        // ---- ui-text ---------------------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallUiText()
        {
            var setter = AccessTools.PropertySetter(typeof(GTextField), "text");
            if (setter == null) throw new MissingMethodException("FairyGUI.GTextField", "set_text");
            _h.Patch(setter, prefix: Mine(nameof(SetTextPrefix)), postfix: Mine(nameof(SetTextPostfix)));
            _h.Patch(Need(typeof(GTextField), "SetVar", typeof(string), typeof(string)), prefix: Mine(nameof(SetVarPrefix)));
        }

        // ---- size-hold: a text size given by a layout rule stays when the game's own controllers write theirs ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallSizeHold()
        {
            var setter = AccessTools.PropertySetter(typeof(GTextField), "textFormat");
            if (setter == null) throw new MissingMethodException("FairyGUI.GTextField", "set_textFormat");
            _h.Patch(setter, prefix: Mine(nameof(SetFormatPrefix)));
        }

        static void SetFormatPrefix(GTextField __instance, TextFormat __0) { long t = Perf.Start(); SetFormatPrefixBody(__instance, __0); Perf.Stop(Perf.Format, t); }
        static void SetFormatPrefixBody(GTextField __instance, TextFormat __0)
        {
            if (!FHold.Ok) return;
            try { Layout.KeepSize(__instance, __0); }
            catch (Exception e) { Once("size-hold", e); }
        }

        static void SetTextPrefix(GTextField __instance, ref string __0) { long t = Perf.Start(); SetTextPrefixBody(__instance, ref __0); Perf.Stop(Perf.UiText, t); }
        static void SetTextPrefixBody(GTextField __instance, ref string __0)
        {
            if (!FUi.Ok) return;
            string s;
            try
            {
                s = __0;
                if (string.IsNullOrEmpty(s)) return;
                string src = null;
                if (TextStore.HasHan(s))
                {
                    if (TextStore.TryTranslate(s, out var en)) { src = s; __0 = s = en; }
                    else Missing("ui", s, __instance);
                }
                if (SeenLog.ShownOn) Shown("ui", s, src, __instance);
            }
            catch (Exception e) { Once("ui-text", e); return; }
            // one Chinese word can need two English ones: a layout rule may name the wording for its box
            if (_layoutOn)
            {
                try { if (Layout.Reword(__instance, s, out var other)) __0 = s = other; }
                catch (Exception e) { Once("layout-rules", e); }
            }
            if (_fontOn)
            {
                try { Fonts.Apply(__instance, s); }
                catch (Exception e) { Once("latin-font", e); }
            }
        }

        // Read live: a door switched off at run time stops being used at once.
        static bool _fontOn => FFont.Ok;
        static bool _layoutOn => FLayout.Ok;

        static void SetTextPostfix(GTextField __instance, string __0) { long t = Perf.Start(); SetTextPostfixBody(__instance, __0); Perf.Stop(Perf.UiText, t); }
        static void SetTextPostfixBody(GTextField __instance, string __0)
        {
            // three features ride on this door: each fails on its own
            if (_layoutOn)
            {
                try { Layout.Apply(__instance); }
                catch (Exception e) { Once("layout-rules", e); }
            }
            if (FMatch.Ok)
            {
                try { SizeMatch.Touch(__instance, __0); }
                catch (Exception e) { Once("size-match", e); }
            }
            if (FWrap.Ok)
            {
                try { Rewrap.Touch(__instance, __0); }
                catch (Exception e) { Once("word-wrap", e); }
            }
        }

        static void SetVarPrefix(GTextField __instance, string __0, ref string __1) { long t = Perf.Start(); SetVarPrefixBody(__instance, __0, ref __1); Perf.Stop(Perf.UiVar, t); }
        static void SetVarPrefixBody(GTextField __instance, string __0, ref string __1)
        {
            if (_layoutOn)
            {
                try { Layout.Revisit(__instance); }
                catch (Exception e) { Once("layout-rules", e); }
            }
            if (FMatch.Ok)
            {
                try { SizeMatch.Refill(__instance, __0, __1); }
                catch (Exception e) { Once("size-match", e); }
            }
            var s = __1;
            if (FUi.Ok && !string.IsNullOrEmpty(s))
            {
                try
                {
                    if (TextStore.HasHan(s))
                    {
                        if (TextStore.TryTranslate(s, out var en)) __1 = s = en;
                        else Missing("ui-var", s, __instance);
                    }
                }
                catch (Exception e) { Once("ui-var", e); }
                // A value can need another word in one box than elsewhere, and the game may have had it
                // translated already (AutoLanguage): the dice table's Large is Big, like its plate. A layout
                // rule with whenText names the wording, as for a whole text.
                if (_layoutOn)
                {
                    try { if (Layout.Reword(__instance, s, out var other)) __1 = other; }
                    catch (Exception e) { Once("layout-rules", e); }
                }
                if (FWrap.Ok)
                {
                    try { Rewrap.Var(__instance, __0, ref __1); }
                    catch (Exception e) { Once("word-wrap", e); }
                }
            }
            if (FDetail.Ok)
            {
                try { DetailPanel.Var(__instance, __0, __1); }
                catch (Exception e) { Once("detail-panel", e); }
            }
        }

        // ---- search-english --------------------------------------------------
        // The Search boxes of the pack, the shops and the storehouse compare the typed text with the Chinese
        // name of each thing, and when that fails ask CheckStringInSkillDescription. A typed text without
        // Chinese is compared here with the English name and effect texts instead, in any letter case.

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallSearch()
        {
            _h.Patch(Need(typeof(InfoFormatUnit), "CheckStringInSkillDescription", typeof(string)), postfix: Mine(nameof(SearchPostfix)));
            // The crafting screen compares recipe names itself. So the game filters without the typed text,
            // and the English names are compared here before the list is drawn again.
            _h.Patch(Need(typeof(SmithUILogicResident), "SetFiterData", typeof(string)),
                prefix: Mine(nameof(SmithFilterPrefix)), postfix: Mine(nameof(SmithFilterPostfix)));
        }

        static void SmithFilterPrefix(SmithUILogicResident __instance, out string __state)
        {
            __state = null;
            if (!FSearch.Ok) return;
            try
            {
                string typed = __instance._SearchTxt;
                if (string.IsNullOrWhiteSpace(typed) || TextStore.HasHan(typed)) return;
                __state = typed;
                __instance._SearchTxt = "";
            }
            catch (Exception e) { Once("search-english", e); }
        }

        static void SmithFilterPostfix(SmithUILogicResident __instance, string __state)
        {
            if (__state == null) return;
            try
            {
                __instance._SearchTxt = __state;
                var list = __instance._FiterData;
                if (list == null) return;
                string needle = __state.Trim();
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var x = list[i];
                    if (x == null || !(SearchHit(x.ui_name, needle) || SearchHit(x.d_name, needle))) list.RemoveAt(i);
                }
                var shown = __instance.ui_List;
                if (shown != null) shown.numItems = list.Count;
                var empty = __instance.ui_ListEmpty;
                if (empty != null) empty.visible = list.Count == 0;
            }
            catch (Exception e) { Once("search-english", e); }
        }

        static readonly Dictionary<string, string> SearchEnglish = new Dictionary<string, string>();
        static readonly System.Text.RegularExpressions.Regex UbbTag = new System.Text.RegularExpressions.Regex(@"\[/?[a-zA-Z]+(=[^\[\]]*)?\]|</?[a-zA-Z]+(=[^<>]*)?>");

        static void SearchPostfix(InfoFormatUnit __instance, string __0, ref bool __result)
        {
            if (!FSearch.Ok) return;
            try
            {
                if (__result || __instance == null || string.IsNullOrWhiteSpace(__0) || TextStore.HasHan(__0)) return;
                string needle = __0.Trim();
                __result = SearchHit(__instance.ui_name, needle) || SearchHit(__instance.d_name, needle)
                    || SearchSkills(__instance.skillfixed, needle) || SearchSkills(__instance.skillequip, needle);
            }
            catch (Exception e) { Once("search-english", e); }
        }

        static bool SearchSkills(Il2CppSystem.Collections.Generic.List<ListInfoSkill> skills, string needle)
        {
            if (skills == null) return false;
            for (int i = 0, n = skills.Count; i < n; i++)
            {
                var k = skills[i];
                if (k != null && SearchHit(k.d_name, needle)) return true;
            }
            return false;
        }

        static bool SearchHit(string zh, string needle)
        {
            if (string.IsNullOrEmpty(zh)) return false;
            if (!SearchEnglish.TryGetValue(zh, out var en))
            {
                if (!TextStore.TryTranslate(zh, out en)) en = zh;
                en = UbbTag.Replace(en, "");
                if (SearchEnglish.Count > 6000) SearchEnglish.Clear();
                SearchEnglish[zh] = en;
            }
            return en.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---- ui-prompt -------------------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallUiPrompt()
        {
            var setter = AccessTools.PropertySetter(typeof(InputTextField), "promptText");
            if (setter == null) throw new MissingMethodException("FairyGUI.InputTextField", "set_promptText");
            _h.Patch(setter, prefix: Mine(nameof(PromptPrefix)));
        }

        static readonly System.Text.RegularExpressions.Regex HanRun =
            new System.Text.RegularExpressions.Regex(@"[\u4e00-\u9fff]+", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static void PromptPrefix(InputTextField __instance, ref string __0)
        {
            if (!FPrompt.Ok) return;
            try
            {
                var s = __0;
                if (string.IsNullOrEmpty(s) || !TextStore.HasHan(s)) return;
                if (TextStore.TryTranslate(s, out var en)) { __0 = en; SeenLog.Shown("prompt", en, s, null); PromptFont(__instance); return; }
                // The hint arrives as markup (a colour tag around the words): translate the words inside it.
                bool all = true;
                var done = HanRun.Replace(s, m =>
                {
                    if (TextStore.TryTranslate(m.Value, out var e)) return e;
                    all = false;
                    return m.Value;
                });
                if (all) { __0 = done; SeenLog.Shown("prompt", done, s, null); PromptFont(__instance); }
                else SeenLog.Untranslated("prompt", s, null);
            }
            catch (Exception e) { Once("ui-prompt", e); }
        }

        static void PromptFont(InputTextField box)
        {
            try { if (_fontOn) Fonts.Apply(box); }
            catch (Exception e) { Once("latin-font", e); }
        }

        // ---- ugui-text / tmp-text --------------------------------------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallUguiText()
        {
            var setter = AccessTools.PropertySetter(typeof(UnityEngine.UI.Text), "text");
            if (setter == null) throw new MissingMethodException("UnityEngine.UI.Text", "set_text");
            _h.Patch(setter, prefix: Mine(nameof(UguiTextPrefix)));
        }

        static void UguiTextPrefix(UnityEngine.UI.Text __instance, ref string __0) { long t = Perf.Start(); UguiTextPrefixBody(__instance, ref __0); Perf.Stop(Perf.Ugui, t); }
        static void UguiTextPrefixBody(UnityEngine.UI.Text __instance, ref string __0)
        {
            if (!FUgui.Ok) return;
            try
            {
                var s = __0;
                if (string.IsNullOrEmpty(s)) return;
                string src = null;
                if (TextStore.HasHan(s))
                {
                    if (TextStore.TryTranslate(s, out var en)) { src = s; __0 = s = en; }
                    else Missing("ugui", s, __instance);
                }
                // The game numbers the choices of a talk itself, with the Chinese list comma, and the text
                // behind the number is English by then: "1、Ask about the road" reads "1. Ask about the road".
                else if (s.Length > 2 && char.IsDigit(s[0]))
                {
                    int k = 1;
                    if (char.IsDigit(s[k])) k++;
                    if (s[k] == '\u3001') __0 = s = s.Substring(0, k) + ". " + s.Substring(k + 1).TrimStart();
                }
                if (SeenLog.ShownOn) Shown("ugui", s, src, __instance);
            }
            catch (Exception e) { Once("ugui-text", e); return; }
            if (_fontOn)
            {
                try { Fonts.Apply(__instance, __0); }
                catch (Exception e) { Once("latin-font", e); }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InstallTmpText()
        {
            var setter = AccessTools.PropertySetter(typeof(TMPro.TMP_Text), "text");
            if (setter == null) throw new MissingMethodException("TMPro.TMP_Text", "set_text");
            _h.Patch(setter, prefix: Mine(nameof(TmpTextPrefix)));
        }

        static void TmpTextPrefix(TMPro.TMP_Text __instance, ref string __0)
        {
            if (!FTmp.Ok) return;
            try
            {
                var s = __0;
                if (string.IsNullOrEmpty(s)) return;
                string src = null;
                if (TextStore.HasHan(s))
                {
                    if (TextStore.TryTranslate(s, out var en)) { src = s; __0 = s = en; }
                    else Missing("tmp", s, __instance);
                }
                if (SeenLog.ShownOn) Shown("tmp", s, src, __instance);
            }
            catch (Exception e) { Once("tmp-text", e); }
        }

        // The log calls take the path as a function, so it is only worked out for a line that is written. A lambda in
        // the hooks themselves would allocate a closure on every text the game sets, logged or not: it lives here.
        static void Missing(string where, string s, GObject box) => SeenLog.Untranslated(where, s, () => PathOf(box));
        static void Missing(string where, string s, UnityEngine.Component box) => SeenLog.Untranslated(where, s, () => PathOf(box));
        static void Shown(string where, string s, string src, GObject box) => SeenLog.Shown(where, s, src, () => PathOf(box));
        static void Shown(string where, string s, string src, UnityEngine.Component box) => SeenLog.Shown(where, s, src, () => PathOf(box));

        /// <summary>scene path of a Unity UI text component, outermost first.</summary>
        internal static string PathOf(UnityEngine.Component c)
        {
            var parts = new List<string>();
            var t = c != null ? c.transform : null;
            int guard = 0;
            while (t != null && guard++ < 8) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>package/component path of a text box, outermost first, e.g. Login/LoginCom > n0.</summary>
        internal static string PathOf(GObject o)
        {
            var parts = new List<string>();
            int guard = 0;
            while (o != null && guard++ < 10)
            {
                string part = o.name ?? "";
                var item = o.packageItem;
                if (item != null)
                {
                    var owner = item.owner;
                    part += "<" + (owner != null ? owner.name : "?") + "/" + item.name + ">";
                }
                parts.Add(part);
                o = o.parent;
            }
            parts.Reverse();
            return string.Join(" > ", parts);
        }

        static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>An error inside a door: logged once per kind, and counted against the feature it belongs to
        /// (repeated errors switch that feature off, see Compat).</summary>
        static void Once(string where, Exception e)
        {
            if (Reported.Add(where + e.GetType().Name)) Plugin.L.LogWarning($"{where}: {e.GetType().Name}: {e.Message}");
            Compat.Fail(where == "ui-var" ? "ui-text" : where, e);
        }
    }
}
