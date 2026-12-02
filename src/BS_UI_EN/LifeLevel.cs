using System;
using HarmonyLib;

namespace BeastSagaEN
{
    /// <summary>
    /// A notice when a life skill (Fishing, Lockpicking, Cooking, ...) goes up a level. The game itself only
    /// notes the experience ("Fishing EXP +N", bottom left) and says nothing when the level changes, unlike a
    /// martial art ("Martial art leveled up"). Every gain of life skill experience goes through
    /// PlayerDataManager.AddLifeExp(LifeType, exp); a prefix notes the level before, a postfix compares it with
    /// the level after and, when it rose, hands the name and level to the game's own martial art level-up line,
    /// bottom left under "Cooking EXP +40" ("Cooking rose to level 3", the same wording the arts use).
    /// Several levels at once give one line with the new level. A mod menu option (Quality of Life, Off by default).
    /// </summary>
    internal static class LifeLevel
    {
        /// <summary>The mod menu's "Life skill level-up notice".</summary>
        internal static bool On;

        /// <summary>Which of the game's notices carries the line (dev command "lifelv style n"):
        /// 0 bottom left, own wording (ShowLeftDown), 1 a box at the top middle (ShowTip2), 2 the martial art line (ShowLeftDownKFLVUp).</summary>
        internal static int Style = 2;

        internal static int Seen { get; private set; }     // level changes noticed (also while off)
        internal static int Shown { get; private set; }
        internal static string Last = "";
        static bool _warned;

        internal static void Begin(Plugin plugin, Harmony h)
        {
            var add = AccessTools.Method(typeof(PlayerDataManager), "AddLifeExp", new[] { typeof(LifeType), typeof(int) });
            if (add == null) throw new MissingMethodException("PlayerDataManager.AddLifeExp(LifeType, int)");
            if (AccessTools.Method(typeof(PlayerDataManager), "GetLifeTypeLV") == null) throw new MissingMethodException("PlayerDataManager.GetLifeTypeLV");
            if (AccessTools.Method(typeof(OpenUIManager), "ShowLeftDown") == null) throw new MissingMethodException("OpenUIManager.ShowLeftDown");
            h.Patch(add,
                prefix: new HarmonyMethod(typeof(LifeLevel).GetMethod(nameof(Before), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(LifeLevel).GetMethod(nameof(After), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
        }

        static readonly Feature F = Compat.Get("life-skill-notice");

        static void Before(PlayerDataManager __instance, LifeType lifeType, out int __state)
        {
            __state = -1;
            if (!F.Ok) return;
            try { __state = __instance.GetLifeTypeLV(lifeType); }
            catch (Exception e) { Warn("before", e); Compat.Fail(F, e); }
        }

        static void After(PlayerDataManager __instance, LifeType lifeType, int exp, int __state)
        {
            if (__state < 0 || !F.Ok) return;
            try
            {
                int now = __instance.GetLifeTypeLV(lifeType);
                if (now <= __state) return;
                Seen++;
                string name = Name(lifeType);
                Last = $"{name} {__state} -> {now} (exp +{exp})";
                if (!On) return;
                Show(name, now);
            }
            catch (Exception e) { Warn("after", e); Compat.Fail(F, e); }
        }

        /// <summary>The English name of a life skill, as the game's own pages show it.</summary>
        internal static string Name(LifeType t)
        {
            string zh = null;
            try { zh = CommonPara.StringLifeType(t); } catch { }
            if (string.IsNullOrEmpty(zh)) return "Life skill";
            return TextStore.TryTranslate(zh, out var en) ? en : zh;
        }

        internal static string Line(string name, int lv) => $"{name} reached level {lv}";

        internal static void Show(string name, int lv)
        {
            var ui = OpenUIManager._Inst;
            if (ui == null) return;
            switch (Style)
            {
                case 1: ui.ShowTip2(Line(name, lv)); break;
                case 2: ui.ShowLeftDownKFLVUp(name, lv.ToString()); break;
                default: ui.ShowLeftDown(Line(name, lv)); break;
            }
            Shown++;
            Plugin.L.LogInfo("life skill level-up notice: " + Line(name, lv));
        }

        /// <summary>Dev command "lifelv": the state; "lifelv style n"; "lifelv test [lv]" shows a line for Fishing.</summary>
        internal static string Dev(string arg)
        {
            var a = (arg ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (a.Length >= 2 && a[0] == "style") Style = int.Parse(a[1]);
            if (a.Length >= 1 && a[0] == "test") Show(Name((LifeType)GuessFishing()), a.Length >= 2 ? int.Parse(a[1]) : 7);
            var pdm = PlayerDataManager._Instance;
            string lv = "";
            if (pdm != null)
                for (int i = 0; i <= 8; i++)
                {
                    try { lv += $"{i} {Name((LifeType)i)} Lv {pdm.GetLifeTypeLV((LifeType)i)} exp {pdm.GetLifeTypeExp((LifeType)i)}\n"; }
                    catch (Exception e) { lv += $"{i}: {e.GetType().Name}\n"; }
                }
            return $"life skill notice on {On}, style {Style}, level changes seen {Seen}, shown {Shown}, last: {Last}\n{lv}";
        }

        static int GuessFishing()
        {
            for (int i = 0; i <= 8; i++)
            {
                try { if (CommonPara.StringLifeType((LifeType)i) == "钓鱼") return i; } catch { }
            }
            return 0;
        }

        static void Warn(string where, Exception e)
        {
            if (_warned) return;
            _warned = true;
            Plugin.L.LogWarning("life skill level-up notice (" + where + "): " + e.Message);
        }
    }
}
