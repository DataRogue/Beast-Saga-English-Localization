using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using FairyGUI;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// The mod's own page in the game's Settings screen: a sixth tab "English Mod" under Language, with one
    /// check box per option. The tab and the boxes are copies of the game's own (a Settings tab, the check box
    /// of VSync), so they look and click like the rest of the screen. Nothing of the game's own handling is
    /// changed: the tab is not part of the game's tab group; while it is chosen the game's five pages are hidden
    /// and its five tabs drawn as not chosen, and a click on one of them brings its page back. The Settings
    /// panel is found by looking for it and the state of the boxes is read once a frame, so nothing is hooked
    /// into the game's code or its buttons.
    /// Every option is a line in BepInEx/config/bs.ui.en.cfg under [Menu] and is saved the moment it changes.
    /// </summary>
    internal static class Menu
    {
        internal static ConfigEntry<bool> BadgeIcons, HoverNames, FilmSubtitles, EnglishPictures, ShopKinds, ShopBuyAll, TravelMarkers, CrushButton, LifeLevelNotice;
        internal static ConfigEntry<string> EntranceArrows;
        static readonly string[] ArrowModes = { "Off", "Inspect", "Always" };

        sealed class Row_
        {
            public string Heading;           // the first row of a section carries the section's title
            public string Label, Note; public ConfigEntry<bool> Entry; public Action<bool> Apply; public GButton Box;
            public string Part;              // the feature behind the row (Compat): its note turns red when that feature is down
            public GTextField NoteBox;
            // a row with a choice of several: one box per value, only one of them ticked
            public ConfigEntry<string> Choice; public string[] Values, Names; public Action<int> ApplyChoice; public GButton[] Boxes;
            public int Index { get { int i = Array.IndexOf(Values, Choice.Value); return i < 0 ? 0 : i; } }
        }

        static readonly List<Row_> Rows = new List<Row_>();
        static readonly string[] GamePages = { "ShortcutKeyPanel", "Screen", "VolumePanel", "Difficulty", "LanguagePanel" };
        static readonly string[] GameTabs = { "SBtn0", "SBtn1", "SBtn2", "SBtn3", "SBtn4" };

        static GComponent _host;        // the game's AllOptionsPanel
        static GButton _tab;
        static GComponent _page;
        static GTextField _health;
        static Color _grey, _white;
        static int _shownChanges = -1;
        static readonly Color Red = new Color(0.96f, 0.47f, 0.42f, 1f);
        static readonly Color Green = new Color(0.55f, 0.82f, 0.55f, 1f);

        /// <summary>Mark the rows whose feature is down and say on the last line which parts do not work.
        /// Done when the page is built and again whenever a feature changes state while it is up.</summary>
        static void Health()
        {
            if (_shownChanges == Compat.Changes) return;
            _shownChanges = Compat.Changes;
            foreach (var r in Rows)
            {
                if (r.NoteBox == null || r.NoteBox.isDisposed) continue;
                var f = r.Part == null ? null : Compat.Get(r.Part);
                bool down = f != null && f.Down;
                string text = down ? (f.Broken ? "Not working: switched off after errors (game updated?)" : "Not working with this version of the game") : r.Note;
                if (r.NoteBox.text != text) r.NoteBox.text = text;
                var tf = r.NoteBox.textFormat;
                var want = down ? Red : _grey;
                if (tf.color != want) { tf.color = want; r.NoteBox.textFormat = tf; }
            }
            if (_health == null || _health.isDisposed) return;
            var list = Compat.DownList();
            var names = new List<string>();
            foreach (var f in list) names.Add(Compat.Label(f.Name));
            string line = list.Count == 0
                ? "All " + Compat.TriedCount + " parts of the mod are working."
                : "Not working (" + list.Count + "): " + string.Join(", ", names) + ". The rest of the mod works; the reason is in BepInEx/LogOutput.log.";
            if (_health.text != line) _health.text = line;
            var hf = _health.textFormat;
            var c = list.Count == 0 ? Green : Red;
            if (hf.color != c) { hf.color = c; _health.textFormat = hf; }
        }
        static bool _open;
        static bool _warned;

        internal static int Built { get; private set; }
        internal static string State => _host == null ? (_failed ? "failed, see the log" : "not built yet (open Settings once)") :
            $"built {Built}x, tab {(_tab != null && !_tab.isDisposed ? (_tab.selected ? "chosen" : "not chosen") : "gone")}, page {(_open ? "open" : "closed")}; " +
            $"icons {BadgeIcons.Value}, hover {HoverNames.Value}, film {FilmSubtitles.Value}, arrows {EntranceArrows.Value}, shop kinds {ShopKinds.Value}, buy all {ShopBuyAll.Value}, travel {TravelMarkers.Value}, crush button {CrushButton.Value}, life skill notice {LifeLevelNotice.Value}, pictures {EnglishPictures.Value}, log {Plugin.LogUntranslated.Value}";

        /// <summary>The options exist from the start, so every feature can read its own before it begins.</summary>
        internal static void Bind(ConfigFile c)
        {
            BadgeIcons = c.Bind("Menu", "BadgeIcons", true, "Round badges (sect, kind of art, element) show a picture. Off: the first three letters of the name.");
            HoverNames = c.Bind("Menu", "BadgeHoverNames", true, "The full name of a badge is shown while the mouse is on it.");
            FilmSubtitles = c.Bind("Menu", "FilmSubtitles", true, "English lines under the opening film.");
            EntranceArrows = c.Bind("Menu", "EntranceArrowMode", "Off", new ConfigDescription(
                "A small gold arrow over the door of every building or cave you can walk into. Off; Inspect = while the game's highlight key (Alt) is held; Always = all the time.",
                new AcceptableValueList<string>(ArrowModes)));
            ShopKinds = c.Bind("Menu", "ShopKindFilter", false, "A Kind box under the tabs on both sides of a shop: show only one kind of thing (Fist Technique, Tools, Swords).");
            ShopBuyAll = c.Bind("Menu", "ShopBuyAll", false, "A Buy All button in shops: puts everything the shop lists right now into the trade; the game's Trade button pays.");
            TravelMarkers = c.Bind("Menu", "TravelMarkers", false, "An icon over the head of everyone who can take you to other cities (relay stations, ferries), and on the local map.");
            CrushButton = c.Bind("Menu", "CrushingVictoryButton", false, "A round fist button in the main screen, left of the round button under the clock: turns the game's own Crushing Victory (Settings, Difficulty) on and off.");
            LifeLevelNotice = c.Bind("Menu", "LifeSkillLevelNotice", false, "A line in the game's notices when a life skill (Fishing, Cooking, Lockpicking, ...) goes up a level.");
            EnglishPictures = c.Bind("Menu", "EnglishPictures", true, "Pictures with Chinese painted in (map signs, plaques, the logo) are swapped for English ones. Read when the game starts.");
            Rows.Clear();
            // Two sections: what belongs to the translation, then the helps for play (quality of life).
            Rows.Add(new Row_ { Heading = "Translation", Label = "Badge icons", Part = "badge-icons", Note = "Off: the first three letters of the name", Entry = BadgeIcons, Apply = v => Badge.Show = v });
            Rows.Add(new Row_ { Label = "Badge names on hover", Part = "badge-tips", Note = "The full name while the mouse is on a badge", Entry = HoverNames, Apply = v => Tip.Hover = v });
            Rows.Add(new Row_ { Label = "Film subtitles", Part = "film-subtitles", Note = "English lines under the opening film", Entry = FilmSubtitles, Apply = v => FilmSubs.On = v });
            Rows.Add(new Row_ { Label = "English signs and pictures *", Part = "art", Note = "Map signs, plaques and the logo", Entry = EnglishPictures, Apply = null });
            Rows.Add(new Row_ { Label = "Log untranslated text", Note = "Chinese that still shows is listed in logs/untranslated.tsv", Entry = Plugin.LogUntranslated, Apply = null });
            Rows.Add(new Row_ { Heading = "Quality of Life", Label = "Entrance arrows", Part = "entrance-arrows", Note = "Inspect Mode: while the highlight key (Alt) is held", Choice = EntranceArrows,
                Values = ArrowModes, Names = new[] { "Off", "Inspect Mode", "Always On" }, ApplyChoice = i => Doors.Mode = i });
            Rows.Add(new Row_ { Label = "Travel markers", Part = "travel-markers", Note = "An icon over relay station keepers, also on the local map", Entry = TravelMarkers, Apply = v => Relay.On = v });
            Rows.Add(new Row_ { Label = "Shop filter by kind", Part = "shop-tools", Note = "A Kind box under the tabs on both sides of a shop", Entry = ShopKinds, Apply = v => { Shop.KindOn = v; Shop.Apply(); } });
            Rows.Add(new Row_ { Label = "Shop Buy All button", Part = "shop-tools", Note = "Puts everything listed into the trade; Trade pays", Entry = ShopBuyAll, Apply = v => { Shop.BuyAllOn = v; Shop.Apply(); } });
            Rows.Add(new Row_ { Label = "Crushing Victory button", Part = "crush-button", Note = "A fist under the clock turns the Difficulty option on and off", Entry = CrushButton, Apply = v => Crush.On = v });
            Rows.Add(new Row_ { Label = "Life skill level-up notice", Part = "life-skill-notice", Note = "A notice when Fishing, Cooking and the others level up", Entry = LifeLevelNotice, Apply = v => LifeLevel.On = v });
            foreach (var r in Rows) { if (r.Choice != null) r.ApplyChoice?.Invoke(r.Index); else r.Apply?.Invoke(r.Entry.Value); }
        }

        internal static void Begin(Plugin plugin)
        {
            // What the page is built from: fail here, with a line in the report, when FairyGUI no longer has it.
            if (typeof(UIPackage).GetMethod("CreateObjectFromURL", new[] { typeof(string) }) == null) throw new MissingMethodException("UIPackage.CreateObjectFromURL");
            foreach (var p in new[] { "resourceURL", "onStage" })
                if (typeof(GObject).GetProperty(p) == null) throw new MissingMemberException("GObject." + p);
            plugin.AddComponent<MenuTick>();
        }

        static float _lookAt;
        static bool _failed;

        /// <summary>The game's Settings panel, looked for twice a second until it is found: a component named
        /// OptionsPanel with the five tabs, a few levels under the root or under one of the scene's UI panels. No method of the game is hooked for it
        /// (its empty methods share one body with other classes' in this build, so a hook there is not safe).</summary>
        static GComponent Find(GComponent from, int depth)
        {
            var op = from.GetChild("OptionsPanel")?.TryCast<GComponent>();
            if (op != null && op.GetChild("SBtn4") != null && op.GetChild("Screen") != null) return op;
            int n = from.numChildren;
            for (int i = 0; i < n; i++)
            {
                var c = from.GetChildAt(i)?.TryCast<GComponent>();
                if (c == null) continue;
                if (depth < 4 && c.visible && c.TryCast<GButton>() == null && c.TryCast<GList>() == null)
                {
                    var deeper = Find(c, depth + 1);
                    if (deeper != null) return deeper;
                }
            }
            return null;
        }

        static void Look()
        {
            float now = Time.realtimeSinceStartup;
            if (_failed || now < _lookAt) return;
            _lookAt = now + 0.5f;
            try
            {
                var root = GRoot.inst;
                if (root == null) return;
                var host = Find(root, 0);
                if (host == null)
                    foreach (var panel in UnityEngine.Object.FindObjectsOfType<UIPanel>())
                    {
                        var ui = panel != null ? panel.ui : null;
                        if (ui != null) host = Find(ui, 0);
                        if (host != null) break;
                    }
                if (host != null) Attach(host);
            }
            catch (Exception e) { Warn("attach", e); _failed = true; Compat.Break("mod-menu", e); }      // no second try: half a page may be there
        }

        static void Warn(string where, Exception e)
        {
            if (_warned) return;
            _warned = true;                              // once: the page is simply not there after a failure
            Plugin.L.LogWarning($"mod menu ({where}): {e.GetType().Name}: {e.Message}");
        }

        static GTextField Text(string text, int size, Color color)
        {
            var t = new GTextField();
            t.autoSize = AutoSizeType.Both;
            t.singleLine = true;
            var f = t.textFormat;
            f.size = size; f.color = color; f.font = Fonts.Alias;
            t.textFormat = f;
            t.text = text;
            return t;
        }

        /// <summary>Put the tab and the page into the Settings panel (once for each time the game builds it).</summary>
        static void Attach(GComponent host)
        {
            if (host == null || host.isDisposed) return;
            if (_host != null && !_host.isDisposed && _host.Pointer == host.Pointer && _tab != null && !_tab.isDisposed) return;
            var last = host.GetChild("SBtn4");
            var check = host.GetChild("Screen")?.TryCast<GComponent>()?.GetChild("CheckFps");
            if (last == null || check == null) throw new MissingMemberException("Settings panel: SBtn4 or Screen > CheckFps");

            var tab = UIPackage.CreateObjectFromURL(last.resourceURL)?.TryCast<GButton>();
            if (tab == null) throw new InvalidOperationException("no copy of a Settings tab");
            tab.name = "bs_tab";
            tab.mode = ButtonMode.Radio;                 // stays chosen once clicked; it belongs to no group of the game
            tab.title = "English Mod";
            float step = last.y - (host.GetChild("SBtn3")?.y ?? last.y - 48f);
            tab.SetXY(last.x, last.y + (step > 20f ? step : 48f));
            host.AddChild(tab);
            _tab = tab;

            var white = new Color(0.93f, 0.93f, 0.93f, 1f);
            var grey = new Color(0.72f, 0.72f, 0.72f, 1f);
            var label = host.GetChild("Screen")?.TryCast<GComponent>()?.GetChild("n6")?.TryCast<GTextField>();
            if (label != null) white = label.textFormat.color;

            var page = new GComponent();
            page.name = "bs_page";
            page.SetXY(760f, 205f);                  // higher than the game's pages: two section titles, eleven rows and two lines under them
            const float RowStep = 54f, BoxX = 420f, NoteX = 482f, HeadStep = 56f, SectionGap = 18f;
            var gold = new Color(0.93f, 0.78f, 0.42f, 1f);
            float y = 0f;
            foreach (var r in Rows)
            {
                if (r.Heading != null)
                {
                    // a section title in gold with a thin line under it, across the page
                    if (y > 0f) y += SectionGap;
                    var head = Text(r.Heading, 30, gold);
                    head.SetXY(0f, y);
                    page.AddChild(head);
                    var rule = new GGraph();
                    rule.DrawRect(940f, 1f, 0, grey, new Color(grey.r, grey.g, grey.b, 0.6f));
                    rule.SetXY(0f, y + 42f);
                    rule.touchable = false;
                    page.AddChild(rule);
                    y += HeadStep;
                }
                var name = Text(r.Label, 28, white);
                name.SetXY(0f, y);
                page.AddChild(name);
                if (r.Choice != null)
                {
                    // one box per value, each with its name after it, and the note on a line of its own below
                    r.Boxes = new GButton[r.Values.Length];
                    float x = BoxX;
                    for (int i = 0; i < r.Values.Length; i++)
                    {
                        var b = UIPackage.CreateObjectFromURL(check.resourceURL)?.TryCast<GButton>();
                        if (b == null) throw new InvalidOperationException("no copy of a check box");
                        b.SetXY(x, y + 4f);
                        b.selected = i == r.Index;
                        page.AddChild(b);
                        r.Boxes[i] = b;
                        var word = Text(r.Names[i], 24, white);
                        word.SetXY(x + NoteX - BoxX, y + 6f);
                        page.AddChild(word);
                        x = word.x + word.width + 40f;
                    }
                    var under = Text(r.Note, 20, grey);
                    under.SetXY(BoxX, y + 46f);
                    page.AddChild(under);
                    r.NoteBox = under;
                    y += RowStep + 24f;
                    continue;
                }
                var box = UIPackage.CreateObjectFromURL(check.resourceURL)?.TryCast<GButton>();
                if (box == null) throw new InvalidOperationException("no copy of a check box");
                box.SetXY(BoxX, y + 4f);
                box.selected = r.Entry.Value;
                page.AddChild(box);
                r.Box = box;
                var note = Text(r.Note, 20, grey);
                note.SetXY(NoteX, y + 8f);
                page.AddChild(note);
                r.NoteBox = note;
                y += RowStep;
            }
            var foot = Text("* Takes effect the next time the game starts.   Beast Saga English " + Plugin.Version, 20, grey);
            foot.SetXY(0f, y + 14f);
            page.AddChild(foot);
            // The last line: every part of the mod that does not work (switched off at start or at run time).
            var health = new GTextField();
            health.autoSize = AutoSizeType.Height;
            health.singleLine = false;
            health.SetSize(940f, 24f);
            var hf = health.textFormat;
            hf.size = 20; hf.color = grey; hf.font = Fonts.Alias;
            health.textFormat = hf;
            health.SetXY(0f, y + 42f);
            page.AddChild(health);
            _health = health;
            _grey = grey; _white = white;
            _shownChanges = -1;
            Health();
            page.SetSize(1000f, y + 90f);
            page.visible = false;
            host.AddChild(page);
            _page = page;
            _host = host; _open = false;
            Built++;
        }

        /// <summary>A row of choices acts like radio buttons: a box newly ticked becomes the value and the others are
        /// unticked; unticking the chosen box ticks it again (one value is always chosen).</summary>
        static void Choose(Row_ r)
        {
            int cur = r.Index, picked = -1;
            for (int i = 0; i < r.Boxes.Length; i++)
                if (i != cur && r.Boxes[i] != null && !r.Boxes[i].isDisposed && r.Boxes[i].selected) { picked = i; break; }
            if (picked >= 0)
            {
                r.Choice.Value = r.Values[picked];
                r.ApplyChoice?.Invoke(picked);
                Plugin.L.LogInfo($"mod menu: {r.Choice.Definition.Key} = {r.Choice.Value}");
                cur = picked;
            }
            for (int i = 0; i < r.Boxes.Length; i++)
                if (r.Boxes[i] != null && !r.Boxes[i].isDisposed && r.Boxes[i].selected != (i == cur)) r.Boxes[i].selected = i == cur;
        }

        static void Pages(bool show)
        {
            foreach (var n in GamePages)
            {
                var p = _host.GetChild(n);
                if (p != null && p.visible != show) p.visible = show;
            }
        }

        /// <summary>Once a frame while the Settings screen is up: which tab is chosen, which boxes changed.</summary>
        internal static void Flush()
        {
            if (_host == null) { Look(); return; }
            try
            {
                if (_host.isDisposed || _tab == null || _tab.isDisposed || _page == null || _page.isDisposed) { _host = null; _open = false; return; }
                if (!_host.onStage) return;
                bool game = false;
                foreach (var n in GameTabs)
                {
                    var t = _host.GetChild(n)?.TryCast<GButton>();
                    if (t != null && t.selected) { game = true; if (!_open) break; }
                }
                if (!_open && _tab.selected)
                {
                    // The game's tabs are drawn as not chosen; its own choice of page stays as it is underneath.
                    foreach (var n in GameTabs) { var t = _host.GetChild(n)?.TryCast<GButton>(); if (t != null && t.selected) t.selected = false; }
                    Pages(false);
                    foreach (var r in Rows)
                    {
                        if (r.Box != null && r.Box.selected != r.Entry.Value) r.Box.selected = r.Entry.Value;
                        if (r.Boxes != null) for (int i = 0; i < r.Boxes.Length; i++) if (r.Boxes[i] != null && r.Boxes[i].selected != (i == r.Index)) r.Boxes[i].selected = i == r.Index;
                    }
                    _page.visible = true;
                    _open = true;
                    return;
                }
                if (_open && (game || !_tab.selected))
                {
                    _open = false;
                    _page.visible = false;
                    if (_tab.selected) _tab.selected = false;
                    Pages(true);
                    return;
                }
                if (!_open) return;
                Health();
                foreach (var r in Rows)
                {
                    if (r.Boxes != null) { Choose(r); continue; }
                    if (r.Box == null || r.Box.isDisposed || r.Box.selected == r.Entry.Value) continue;
                    r.Entry.Value = r.Box.selected;              // BepInEx writes the config file on every change
                    r.Apply?.Invoke(r.Entry.Value);
                    Plugin.L.LogInfo($"mod menu: {r.Entry.Definition.Key} = {r.Entry.Value}");
                }
            }
            catch (Exception e) { Warn("frame", e); Compat.Fail("mod-menu", e); }
        }
    }

    public class MenuTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("mod-menu");
        public MenuTick(IntPtr ptr) : base(ptr) { }
        void Update()
        {
            long t = Perf.Start();
            if (!F.Ok) return; try { Menu.Flush(); } catch (Exception e) { Compat.Fail(F, e); }
            Perf.Stop(Perf.Menu, t);
        }
    }
}
