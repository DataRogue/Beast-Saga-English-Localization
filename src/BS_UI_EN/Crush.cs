using System;
using System.IO;
using FairyGUI;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// A round button in the game's main screen, top right beside the game's own round button under the clock:
    /// a fist breaking out of a burst, red while the game's "Crushing Victory" is on, grey while it is off. A
    /// click turns that option on or off. It is the game's own option (Settings, Difficulty, "Crushing Victory"),
    /// kept in ParaManager.BattleLvWin and saved by ParaManager.SaveOptionDiffBattleLvWin, the same two steps
    /// the Settings page takes, so the page and the button always agree. While the mouse is on the button a
    /// small box says whether it is on. The button is a mod menu option (Quality of Life, Off by default).
    /// Nothing of the game is hooked: the main screen is looked for twice a second until it is found.
    /// </summary>
    internal static class Crush
    {
        /// <summary>The mod menu's "Crushing Victory button": the button is shown.</summary>
        internal static bool On;

        static string _dir;
        static GComponent _panel;      // <Main/MainCom> > MainPanel: city name, clock and the round buttons
        static GComponent _btn;
        static GObject _anchor;        // the game's round button under the clock (Btn_5); the button follows it
        internal static int Moves { get; private set; }
        static GLoader _pic;
        static GComponent _tip;
        static GGraph _tipBack;
        static GTextField _tipText;
        static bool _hover, _shown, _failed, _warned;
        static int _state = -1;        // what the picture shows: 1 on, 0 off, -1 nothing yet
        static float _lookAt;
        static Texture2D _rawOn, _rawOff;
        static NTexture _texOn, _texOff;

        internal static int Clicks { get; private set; }
        internal static string Last = "";

        internal static void Begin(Plugin plugin, string dir)
        {
            _dir = dir;
            // What the button works with: fail here, with a line in the report, when the game no longer has it.
            if (AccessTools.Property(typeof(ParaManager), "BattleLvWin") == null) throw new MissingMemberException("ParaManager.BattleLvWin");
            if (AccessTools.Method(typeof(ParaManager), "SaveOptionDiffBattleLvWin") == null) throw new MissingMethodException("ParaManager.SaveOptionDiffBattleLvWin");
            if (AccessTools.Property(typeof(ParaManager), "_Inst") == null) throw new MissingMemberException("ParaManager._Inst");
            plugin.AddComponent<CrushTick>();
        }

        /// <summary>The game's option: true = on, false = off, null = the game is not up yet.</summary>
        internal static bool? Game
        {
            get { var pm = ParaManager._Inst; return pm == null ? (bool?)null : pm.BattleLvWin; }
        }

        internal static void Toggle()
        {
            try
            {
                var pm = ParaManager._Inst;
                if (pm == null) return;
                bool v = !pm.BattleLvWin;
                pm.BattleLvWin = v;
                pm.SaveOptionDiffBattleLvWin();          // what the Settings page does on a click of its box
                Clicks++;
                Last = "turned " + (v ? "on" : "off");
                Plugin.L.LogInfo("crushing victory button: the game's Crushing Victory is now " + (v ? "on" : "off"));
                Show();
            }
            catch (Exception e) { Warn("click", e); Compat.Fail("crush-button", e); }
        }

        static void Warn(string where, Exception e)
        {
            if (_warned) return;
            _warned = true;
            Plugin.L.LogWarning($"crushing victory button ({where}): {e.GetType().Name}: {e.Message}");
        }

        static NTexture Texture(string name, ref Texture2D raw, ref NTexture t)
        {
            if (t != null && !Badge.Dead(t)) return t;
            bool alive = false;
            try { alive = raw != null && raw.m_CachedPtr != IntPtr.Zero; } catch { }
            if (!alive)
            {
                var f = Path.Combine(_dir, name + ".png");
                if (!File.Exists(f)) throw new FileNotFoundException("no picture " + f);
                raw = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!ImageConversion.LoadImage(raw, (Il2CppStructArray<byte>)File.ReadAllBytes(f), true))
                    throw new InvalidOperationException("Unity would not read " + name + ".png");
                raw.wrapMode = TextureWrapMode.Clamp;
                raw.filterMode = FilterMode.Trilinear;
                raw.hideFlags = HideFlags.HideAndDontSave;
            }
            t = new NTexture(raw);
            try { t.destroyMethod = DestroyMethod.None; } catch (Exception) { }
            return t;
        }

        /// <summary>The game's main screen panel with the clock and its round buttons.</summary>
        static GComponent Find(GComponent from, int depth)
        {
            var mp = from.GetChild("MainPanel")?.TryCast<GComponent>();
            if (mp != null && mp.GetChild("Btn_5") != null && mp.GetChild("Clock") != null) return mp;
            if (depth >= 2) return null;
            int n = from.numChildren;
            for (int i = 0; i < n; i++)
            {
                var c = from.GetChildAt(i)?.TryCast<GComponent>();
                if (c == null || c.TryCast<GButton>() != null || c.TryCast<GList>() != null) continue;
                var deeper = Find(c, depth + 1);
                if (deeper != null) return deeper;
            }
            return null;
        }

        static void Look()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _lookAt) return;
            _lookAt = now + 0.5f;
            var root = GRoot.inst;
            if (root == null) return;
            var p = Find(root, 0);
            if (p == null)
                foreach (var panel in UnityEngine.Object.FindObjectsOfType<UIPanel>())
                {
                    var ui = panel != null ? panel.ui : null;
                    if (ui != null) p = Find(ui, 0);
                    if (p != null) break;
                }
            if (p != null) Build(p);
        }

        static void Build(GComponent panel)
        {
            var anchor = panel.GetChild("Btn_5");
            var btn = new GComponent();
            btn.name = "bs_crush";
            btn.opaque = true;                         // the whole square takes the click, not only the drawn pixels
            float size = anchor.width > 0f ? anchor.width : 45f;
            btn.SetSize(size, size);
            // one step to the left of the game's round button under the clock, at the same height (Follow keeps it there)
            btn.SetXY(anchor.x - size - 6f, anchor.y);
            var pic = new GLoader { name = "bs_crush_pic", fill = FillType.ScaleFree, touchable = false };
            pic.SetSize(size, size);
            btn.AddChild(pic);
            btn.onClick.Add((EventCallback0)(Action)Toggle);
            btn.onRollOver.Add((EventCallback0)(Action)(() => { _hover = true; Show(); }));
            btn.onRollOut.Add((EventCallback0)(Action)(() => { _hover = false; Show(); }));
            panel.AddChild(btn);
            _panel = panel; _btn = btn; _pic = pic; _anchor = anchor; _state = -1; _hover = false;
            _shown = true;
        }

        /// <summary>The game moves its round button after the main screen is built (the clock and the panel are
        /// laid out again when a save loads or the window changes size); a button placed once beside it then
        /// lies over the row of icons above (issue 45). So the place is checked every frame.</summary>
        static void Follow()
        {
            if (_anchor == null || _anchor.isDisposed || _anchor.parent == null) { _anchor = _panel.GetChild("Btn_5"); if (_anchor == null) return; }
            float x = _anchor.x - _btn.width - 6f, y = _anchor.y;
            if (Math.Abs(_btn.x - x) > 0.5f || Math.Abs(_btn.y - y) > 0.5f) { _btn.SetXY(x, y); Moves++; }
        }

        /// <summary>The box under the button while the mouse is on it.</summary>
        static void Show()
        {
            if (_btn == null || _btn.isDisposed) return;
            if (!_hover || !_btn.onStage) { if (_tip != null && !_tip.isDisposed) _tip.visible = false; return; }
            if (_tip == null || _tip.isDisposed)
            {
                _tip = new GComponent { name = "bs_crush_tip", touchable = false };
                _tipBack = new GGraph();
                _tip.AddChild(_tipBack);
                _tipText = new GTextField { autoSize = AutoSizeType.Both, singleLine = false };
                var f = _tipText.textFormat;
                f.size = 22; f.color = Color.white; f.font = Fonts.Alias; f.lineSpacing = 4;
                _tipText.textFormat = f;
                _tip.AddChild(_tipText);
            }
            bool? g = Game;
            string text = g == true ? "Crushing Victory: On\nClick to turn it off" : g == false ? "Crushing Victory: Off\nClick to turn it on" : "Crushing Victory";
            if (_tipText.text != text)
            {
                _tipText.text = text;
                float w = (float)Math.Ceiling(_tipText.width) + 24f, h = (float)Math.Ceiling(_tipText.height) + 12f;
                _tipBack.SetSize(w, h);
                _tipBack.DrawRect(w, h, 2, new Color(0.85f, 0.85f, 0.85f, 1f), new Color(0.05f, 0.05f, 0.05f, 0.96f));
                _tipText.SetXY(12f, 6f);
                _tip.SetSize(w, h);
            }
            var root = GRoot.inst;
            if (root == null) return;
            if (_tip.parent == null || _tip.parent.Pointer != root.Pointer || root.GetChildIndex(_tip) != root.numChildren - 1) root.AddChild(_tip);
            // under the button, its right edge at the screen's right edge less a margin
            var at = _btn.LocalToRoot(new Vector2(_btn.width / 2f, _btn.height + 8f), root);
            float x = Math.Min(at.x - _tip.width / 2f, root.width - 8f - _tip.width);
            _tip.SetXY((float)Math.Round(x), (float)Math.Round(at.y));
            _tip.visible = true;
        }

        static void Hide()
        {
            if (_btn != null && !_btn.isDisposed && _btn.visible) _btn.visible = false;
            if (_tip != null && !_tip.isDisposed && _tip.visible) _tip.visible = false;
            _hover = false;
        }

        /// <summary>Once a frame: the option, the panel, the picture for the game's state.</summary>
        internal static void Flush()
        {
            if (_failed) return;
            try
            {
                if (!On) { if (_shown) { Hide(); _shown = false; } return; }
                if (_panel == null || _panel.isDisposed || _btn == null || _btn.isDisposed || _btn.parent == null) { _panel = null; _btn = null; Look(); return; }
                if (!_btn.visible) { _btn.visible = true; _state = -1; }
                _shown = true;
                Follow();
                if (!_btn.onStage) { if (_hover) { _hover = false; Show(); } return; }
                bool? g = Game;
                int want = g == true ? 1 : 0;
                bool dead = _pic.texture == null || Badge.Dead(_pic.texture);
                if (want != _state || dead)
                {
                    var tex = want == 1 ? Texture("crush_on", ref _rawOn, ref _texOn) : Texture("crush_off", ref _rawOff, ref _texOff);
                    _pic.texture = tex;
                    _state = want;
                    if (_hover) Show();
                }
            }
            catch (Exception e) { Warn("frame", e); _failed = true; Hide(); Compat.Break("crush-button", e); }
        }

        internal static string Dump()
        {
            bool? g = Game;
            return "crushing victory button: option " + (On ? "on" : "off") + ", game's Crushing Victory " + (g == null ? "unknown" : g.Value ? "on" : "off")
                + ", button " + (_btn == null || _btn.isDisposed ? "not built" : (_btn.onStage ? "on screen" : "built, not on screen") + " at " + _btn.x + "," + _btn.y)
                + (_anchor != null && !_anchor.isDisposed ? " (game's button at " + _anchor.x + "," + _anchor.y + ", moved " + Moves + " times)" : "") + ", clicks " + Clicks + (Last.Length > 0 ? " (last " + Last + ")" : "") + (_failed ? ", FAILED (see the log)" : "");
        }
    }

    public class CrushTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("crush-button");
        public CrushTick(IntPtr ptr) : base(ptr) { }
        void Update()
        {
            if (!F.Ok) return; try { Crush.Flush(); } catch (Exception e) { Compat.Fail(F, e); }
        }
    }
}
