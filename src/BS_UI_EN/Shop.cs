using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using FairyGUI;
using HarmonyLib;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// Two shop helpers, each an option in the mod menu (both Off by default):
    ///   Kind filter  a "Kind" box under the tabs on each side of a shop. The game's tabs are wide groups
    ///                (Manuals, Items, Equipment); the box lists the kinds of thing under the chosen tab (Fist
    ///                Technique, Staff Technique; Tools, Medicine; Swords, Headwear) with how many of each, and
    ///                a click shows only that kind. It works after the game's own tab and Search filter.
    ///   Buy All      a button under the shop's side that puts every row the shop side lists right now (after
    ///                tab, Kind and Search) into the trade, its whole stock, the same as the row's own "All"
    ///                button would one by one. Nothing is paid: the trade shows the total and the game's own
    ///                Trade button pays, with its own check of the money. Rows the player cannot pay for after
    ///                what is already in the trade are left out, and a line under the button says how many.
    /// The game's filter (CShopScript.SetFiterItem) is followed by a Harmony postfix that takes the rows of
    /// the other kinds out of the list it just made, as the English search does for the crafting screen.
    /// </summary>
    internal static class Shop
    {
        internal static bool KindOn, BuyAllOn;

        sealed class Side
        {
            public ShopUILogicResident.CShopScript S;
            public string Kind = "";                       // "" = all kinds
            public string KindTag = "";                    // the game's tab the kind was chosen under
            public List<KeyValuePair<string, int>> Present = new List<KeyValuePair<string, int>>();
            public GComponent Box, Pop;
            public GGraph BoxBack;
            public GTextField BoxText, Caption;
        }

        static readonly Side Own = new Side(), Sell = new Side();
        static ShopUILogicResident _logic;
        static GComponent _main;                           // MainPanel of the shop screen the controls hang in
        static GButton _buyAll;
        static GTextField _buyNote;
        static float _noteUntil;
        static bool _busy;

        internal static int Filtered { get; private set; }
        internal static string Last = "";

        static HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(Shop).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic));

        internal static void Begin(Plugin plugin, Harmony h)
        {
            var filter = AccessTools.Method(typeof(ShopUILogicResident.CShopScript), "SetFiterItem");
            var buy = AccessTools.Method(typeof(ShopUILogicResident), "ToBuyOrSell", new[] { typeof(ListInfoShop), typeof(int) });
            var coin = AccessTools.Method(typeof(ShopUILogicResident), "SetCurrintCoin");
            var sort = AccessTools.Method(typeof(ShopUILogicResident), "SortData");
            if (filter == null || buy == null || coin == null || sort == null) throw new MissingMethodException("ShopUILogicResident: SetFiterItem, ToBuyOrSell, SetCurrintCoin or SortData");
            h.Patch(filter, postfix: Mine(nameof(FilterPostfix)));
            h.Patch(coin, postfix: Mine(nameof(LogicPostfix)));
            h.Patch(sort, postfix: Mine(nameof(OpenPostfix)));
            plugin.AddComponent<ShopTick>();
        }

        // ---------- which kind a row is ----------

        static string KFName(int id)
        {
            try
            {
                var zh = ExcelDataHelp.KungFu?.GetKFTypeName(id);
                if (!string.IsNullOrEmpty(zh)) return TextStore.TryTranslate(zh, out var en) ? en : zh;
            }
            catch (Exception) { }
            return null;
        }

        static readonly Dictionary<int, string> WeaponByKF = new Dictionary<int, string>
        {
            { 4, "Sabers" }, { 5, "Swords" }, { 6, "Fist Weapons" }, { 7, "Staves" }, { 8, "Footwear" },
            { 9, "Whips" }, { 10, "Palm Weapons" }, { 11, "Finger Weapons" }, { 12, "Instruments" },
        };
        static readonly string[] Slots = { "", "Headwear", "Clothing", "Trousers", "Weapons", "Accessories" };
        static readonly Dictionary<string, string> Child = new Dictionary<string, string>
        {
            { "药品", "Medicine" }, { "食物", "Food" }, { "工具", "Tools" }, { "书籍", "Books" }, { "信件", "Letters" },
            { "其他", "Other" }, { "暗器", "Hidden Weapons" }, { "医术", "Medicine Materials" }, { "厨艺", "Ingredients" },
            { "巧艺", "Crafting Materials" }, { "织锦", "Weaving Materials" }, { "铁匠", "Smithing Materials" },
            { "灵珠", "Spirit Beads" }, { "山海录", "Shanhai Records" }, { "图纸", "Recipes" },
        };

        /// <summary>The kind of one row, in English, and a number that puts kinds in a steady order.</summary>
        internal static string KindOf(ListInfoShop row, out int order)
        {
            order = 900;
            var f = row?.info;
            if (f == null) return "Other";
            try
            {
                switch (f.formatype)
                {
                    case FormatType.weapon:
                    {
                        var d = f.weapon?.dataset;
                        if (d == null) break;
                        int pos = (int)d._EquipPosition;
                        if (pos == 4)
                        {
                            int kf = d._KfType != null && d._KfType.Count > 0 ? (int)d._KfType[0] : 0;
                            order = 140 + kf;
                            return WeaponByKF.TryGetValue(kf, out var w) ? w : "Weapons";
                        }
                        order = 130 + pos;
                        return pos > 0 && pos < Slots.Length ? Slots[pos] : "Equipment";
                    }
                    case FormatType.chongpot: order = 200; return "Gu Jars";
                    case FormatType.chong: order = 201; return "Gu Insects";
                    case FormatType.kungfu:
                    {
                        int kf = (int)f.kungfu.d_kftype;
                        order = 20 + kf;
                        return KFName(kf) ?? "Martial Arts";
                    }
                    case FormatType.item:
                    {
                        var d = f.item?.dataset;
                        if (d == null) break;
                        if (d._InKangFu != null) { order = 10; return KFName(1) ?? "Internal Skill"; }
                        if (d._KangFuSkill != null) { int kf = (int)d._KangFuSkill.KfType; order = 10 + kf; return KFName(kf) ?? "Ultimate Art"; }
                        if (d._KangFu != null) { int kf = (int)d._KangFu.KfType; order = 20 + kf; return KFName(kf) ?? "Martial Arts"; }
                        if (d._MakeData != null) { int mt = (int)d._MakeData._MakeType; order = 60 + mt; return MakeName(mt); }
                        int t = (int)d._ItemType;
                        if (t == 6) { order = 80; return "Seeds"; }
                        if (t == 5) { order = 81; return "Books"; }
                        string c = d._EquipChildType ?? "";
                        if (c.Length == 0) { order = 120; return (int)d._EquipType == 2 ? "Materials" : "Other"; }
                        if (c == "其他" && (int)d._EquipType == 2) { order = 118; return "Other Materials"; }
                        if (Child.TryGetValue(c, out var en)) { order = 90 + Array.IndexOf(OrderOfChild, c); return en; }
                        order = 119;
                        return TextStore.TryTranslate(c, out var tr) ? tr : c;
                    }
                }
            }
            catch (Exception e) { Last = "kind: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
            var sub = f.d_subtag;
            if (!string.IsNullOrEmpty(sub)) return Child.TryGetValue(sub, out var s) ? s : (TextStore.TryTranslate(sub, out var t2) ? t2 : sub);
            return "Other";
        }

        static readonly string[] OrderOfChild = { "药品", "食物", "工具", "暗器", "书籍", "信件", "医术", "厨艺", "巧艺", "织锦", "铁匠", "灵珠", "山海录", "图纸", "其他" };

        static string MakeName(int mt)
        {
            switch (mt)
            {
                case 1: return "Smithing Blueprints";
                case 2: return "Crafting Blueprints";
                case 3: return "Weaving Blueprints";
                case 4: return "Medicine Recipes";
                case 5: return "Cooking Recipes";
                case 6: return "Bead Blueprints";
                default: return "Other Blueprints";
            }
        }

        // ---------- the filter ----------

        static Side SideOf(ShopUILogicResident.CShopScript s) => s.isOwn ? Own : Sell;

        static readonly Feature F = Compat.Get("shop-tools");

        static void FilterPostfix(ShopUILogicResident.CShopScript __instance)
        {
            if (!F.Ok) return;
            try
            {
                var side = SideOf(__instance);
                side.S = __instance;
                var list = __instance._Fiter;
                if (!KindOn || list == null) { side.Present.Clear(); return; }
                var counts = new Dictionary<string, int>();
                var orders = new Dictionary<string, int>();
                var kinds = new List<string>(list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    var k = KindOf(list[i], out int o);
                    kinds.Add(k);
                    counts[k] = counts.TryGetValue(k, out var n) ? n + 1 : 1;
                    if (!orders.ContainsKey(k)) orders[k] = o;
                }
                side.Present.Clear();
                foreach (var kv in counts) side.Present.Add(kv);
                side.Present.Sort((a, b) => orders[a.Key] != orders[b.Key] ? orders[a.Key].CompareTo(orders[b.Key]) : string.CompareOrdinal(a.Key, b.Key));
                // A kind that is no longer listed: after Buy All under the same tab it stays chosen (the list is
                // empty, so a second press buys nothing more); another tab starts at All again.
                if (side.Kind.Length > 0 && !counts.ContainsKey(side.Kind))
                {
                    if (__instance._SeltTag == side.KindTag) side.Present.Add(new KeyValuePair<string, int>(side.Kind, 0));
                    else side.Kind = "";
                }
                if (side.Kind.Length > 0)
                {
                    for (int i = list.Count - 1; i >= 0; i--) if (kinds[i] != side.Kind) list.RemoveAt(i);
                    var shown = __instance.ui_List;
                    if (shown != null) shown.numItems = list.Count;
                    var empty = __instance.ui_ListEmpty;
                    if (empty != null) empty.visible = list.Count == 0;
                    Filtered++;
                }
                Refresh(side);
            }
            catch (Exception e) { Last = "filter: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        static void LogicPostfix(ShopUILogicResident __instance) { _logic = __instance; }

        /// <summary>A shop was opened (the game sorts its rows): every Kind box starts at All again.</summary>
        static void OpenPostfix(ShopUILogicResident __instance)
        {
            _logic = __instance;
            if (!F.Ok) return;
            try
            {
                foreach (var side in new[] { Own, Sell })
                {
                    ClosePop(side);
                    if (side.Kind.Length == 0) continue;
                    side.Kind = "";
                    if (side.S != null && Alive(side.S.ui_List)) side.S.SetFiterItem();
                    Refresh(side);
                }
                if (Alive(_buyNote)) _buyNote.text = "";
            }
            catch (Exception e) { Last = "open: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        // ---------- the controls ----------

        static readonly Color Line = new Color(0.85f, 0.85f, 0.85f, 1f), Fill = new Color(0.07f, 0.07f, 0.07f, 0.97f);
        static readonly Color Gold = new Color(0.93f, 0.78f, 0.42f, 1f), White = new Color(0.93f, 0.93f, 0.93f, 1f), Grey = new Color(0.68f, 0.68f, 0.68f, 1f);
        const int TextSize = 22, CaptionSize = 20;
        const float BoxW = 140f, BoxH = 64f, RowH = 40f, CaptionY = 786f;

        static GTextField Text(string s, int size, Color c, bool wrap)
        {
            var t = new GTextField();
            t.autoSize = wrap ? AutoSizeType.Height : AutoSizeType.Both;
            t.singleLine = !wrap;
            var f = t.textFormat;
            f.size = size; f.color = c; f.font = Fonts.Alias; f.align = AlignType.Center;
            t.textFormat = f;
            t.text = s;
            return t;
        }

        static bool Alive(GObject o) => o != null && !o.isDisposed;

        /// <summary>Hang the controls into the shop screen (once for each time the game builds it).</summary>
        static void Attach()
        {
            var host = Sell.S?.ui_Panel?.parent ?? Own.S?.ui_Panel?.parent;
            if (!Alive(host)) return;
            if (_main != null && Alive(_main) && _main.Pointer == host.Pointer) return;
            _main = host;
            foreach (var side in new[] { Own, Sell })
            {
                var tags = host.GetChild(side == Own ? "ListTagOwn" : "ListTagShop");
                float cx = tags != null ? tags.x + tags.width / 2f : (side == Own ? 275f : 1646f);
                side.Caption = Text("Kind", CaptionSize, Grey, false);
                side.Caption.name = "bs_kind_caption";
                side.Caption.touchable = false;
                host.AddChild(side.Caption);
                side.Caption.SetXY((float)Math.Round(cx - side.Caption.width / 2f), CaptionY);

                var box = new GComponent { name = "bs_kind_box" };
                box.SetSize(BoxW, BoxH);
                box.SetXY((float)Math.Round(cx - BoxW / 2f), CaptionY + 28f);
                side.BoxBack = new GGraph();
                side.BoxBack.DrawRect(BoxW, BoxH, 2, Line, Fill);
                box.AddChild(side.BoxBack);
                side.BoxText = Text("All", TextSize, White, true);
                side.BoxText.touchable = false;
                side.BoxText.width = BoxW - 12f;
                box.AddChild(side.BoxText);
                var s = side;
                box.onClick.Add((EventCallback0)(Action)(() => Toggle(s)));
                host.AddChild(box);
                side.Box = box;
                side.Pop = null;
            }
            var trade = host.GetChild("Btn1")?.TryCast<GButton>();
            if (trade != null)
            {
                _buyAll = UIPackage.CreateObjectFromURL(trade.resourceURL)?.TryCast<GButton>();
                if (_buyAll != null)
                {
                    _buyAll.name = "bs_buy_all";
                    _buyAll.icon = trade.icon;                 // the frame is a picture the game puts in at run time
                    _buyAll.titleColor = trade.titleColor;
                    _buyAll.titleFontSize = trade.titleFontSize;
                    _buyAll.title = "Buy All";
                    var joy = _buyAll.GetChild("JoyIcon");
                    if (joy != null) joy.visible = false;
                    PlaceBuyAll(host);
                    _buyAll.onClick.Add((EventCallback0)(Action)BuyAll);
                    host.AddChild(_buyAll);
                    _buyNote = Text("", CaptionSize, Grey, false);
                    _buyNote.name = "bs_buy_note";
                    _buyNote.touchable = false;
                    host.AddChild(_buyNote);
                }
            }
            Refresh(Own); Refresh(Sell);
        }

        static readonly Dictionary<IntPtr, float> TagHeights = new Dictionary<IntPtr, float>();

        /// <summary>The game's tab list reaches down to the bottom of the panel; while the Kind box is shown it ends
        /// above the box, so a long list of tabs scrolls instead of running under it.</summary>
        static void FitTags(Side side, bool on)
        {
            if (!Alive(_main)) return;
            var tags = _main.GetChild(side == Own ? "ListTagOwn" : "ListTagShop");
            if (tags == null) return;
            if (!TagHeights.TryGetValue(tags.Pointer, out var full)) TagHeights[tags.Pointer] = full = tags.height;
            float want = on ? Math.Min(full, CaptionY - 8f - tags.y) : full;
            if (Math.Abs(tags.height - want) > 0.5f) tags.SetSize(tags.width, want);
        }

        static void Refresh(Side side)
        {
            if (!Alive(side.Box)) return;
            bool on = KindOn;
            FitTags(side, on);
            side.Box.visible = on;
            if (Alive(side.Caption)) side.Caption.visible = on;
            if (!on) { ClosePop(side); return; }
            string label = side.Kind.Length == 0 ? "All" : side.Kind;
            if (side.BoxText.text != label) side.BoxText.text = label;
            var f = side.BoxText.textFormat;
            var want = side.Kind.Length == 0 ? White : Gold;
            if (f.color != want) { f.color = want; side.BoxText.textFormat = f; }
            side.BoxText.SetXY(6f, (float)Math.Round((BoxH - side.BoxText.height) / 2f));
        }

        static void ClosePop(Side side)
        {
            if (Alive(side.Pop)) side.Pop.Dispose();
            side.Pop = null;
        }

        static void Toggle(Side side)
        {
            try
            {
                if (Alive(side.Pop)) { ClosePop(side); return; }
                ClosePop(Own == side ? Sell : Own);
                if (side.S == null || !Alive(_main)) return;
                var rows = new List<KeyValuePair<string, int>>();
                int all = 0;
                foreach (var kv in side.Present) all += kv.Value;
                rows.Add(new KeyValuePair<string, int>("", all));
                rows.AddRange(side.Present);
                var pop = new GComponent { name = "bs_kind_pop" };
                var back = new GGraph();
                pop.AddChild(back);
                var texts = new List<GTextField>();
                float w = BoxW;
                foreach (var r in rows)
                {
                    var t = Text((r.Key.Length == 0 ? "All" : r.Key) + " (" + r.Value + ")", TextSize, r.Key == side.Kind ? Gold : White, false);
                    t.touchable = false;
                    texts.Add(t);
                    w = Math.Max(w, (float)Math.Ceiling(t.width) + 32f);
                }
                float h = rows.Count * RowH + 12f;
                back.DrawRect(w, h, 2, Line, Fill);
                for (int i = 0; i < rows.Count; i++)
                {
                    var hit = new GGraph();
                    hit.DrawRect(w - 8f, RowH, 0, Fill, Fill);
                    hit.SetXY(4f, 6f + i * RowH);
                    string key = rows[i].Key;
                    hit.onClick.Add((EventCallback0)(Action)(() => Pick(side, key)));
                    pop.AddChild(hit);
                    var t = texts[i];
                    t.SetXY((float)Math.Round((w - t.width) / 2f), (float)Math.Round(6f + i * RowH + (RowH - t.height) / 2f));
                    pop.AddChild(t);
                    if (i > 0)
                    {
                        var sep = new GGraph();
                        sep.DrawRect(w - 28f, 1f, 0, Grey, new Color(0.4f, 0.4f, 0.4f, 1f));
                        sep.SetXY(14f, 6f + i * RowH);
                        sep.touchable = false;
                        pop.AddChild(sep);
                    }
                }
                pop.SetSize(w, h);
                float x = side == Own ? side.Box.x : side.Box.x + BoxW - w;
                float y = side.Box.y - 6f - h;
                if (y < 100f) y = 100f;
                pop.SetXY((float)Math.Round(x), (float)Math.Round(y));
                _main.AddChild(pop);
                side.Pop = pop;
            }
            catch (Exception e) { Last = "pop: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        static void Pick(Side side, string kind)
        {
            try
            {
                ClosePop(side);
                if (side.Kind == kind) return;
                side.Kind = kind;
                side.KindTag = side.S?._SeltTag ?? "";
                side.S?.SetFiterItem();
                var l = side.S?.ui_List;
                if (l != null) l.scrollPane?.ScrollTop();
                Refresh(side);
                Last = "kind " + (kind.Length == 0 ? "All" : kind) + (side == Own ? " (pack)" : " (shop)");
            }
            catch (Exception e) { Last = "pick: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        // ---------- Buy All ----------

        /// <summary>Money the player has left for more rows: what the pack holds less what the trade already
        /// costs. The game keeps the trade's balance in one coin row (_CoinIng): the player's when the trade costs
        /// money, the shop's when it brings money in. -1: not known (no limit is then put on Buy All).</summary>
        static int Money()
        {
            if (Own.S == null || _logic == null) return -1;
            var coin = Own.S._Coin;                     // none: the pack holds none of the money this shop takes
            int pending = 0;
            var ing = _logic._CoinIng;
            if (ing != null && ing.count > 0) pending = ing.isown ? ing.count : -ing.count;
            return (coin != null ? coin.count : 0) - pending;
        }

        internal static void BuyAll()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                var s = Sell.S;
                if (_logic == null || s == null || s._Fiter == null) { Note("Nothing to buy"); return; }
                var rows = new List<ListInfoShop>();
                for (int i = 0; i < s._Fiter.Count; i++) { var r = s._Fiter[i]; if (r != null && r.count > 0 && !r.empty) rows.Add(r); }
                int added = 0, left = 0;
                foreach (var r in rows)
                {
                    int count = r.count;
                    int money = Money();
                    int price = r.price;
                    if (money >= 0 && price > 0)
                    {
                        int can = money / price;
                        if (can < count) { left++; count = can; }
                    }
                    if (count <= 0) continue;
                    _logic.ToBuyOrSell(r, count);
                    added++;
                }
                Last = $"buy all: {rows.Count} rows, {added} put into the trade, {left} not paid for in full; money left {Money()}";
                if (rows.Count == 0) Note("Nothing to buy");
                else if (left > 0) Note(left == 1 ? "Not enough money for 1 item" : "Not enough money for " + left + " items");
                else Note("");
            }
            catch (Exception e) { Last = "buy all: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
            finally { _busy = false; }
        }

        static void Note(string s)
        {
            if (!Alive(_buyNote)) return;
            _buyNote.text = s;
            // one line to the left of the button, under the shop's list
            _buyNote.SetXY((float)Math.Round(_buyAll.x - 18f - _buyNote.width), (float)Math.Round(_buyAll.y + (_buyAll.height - _buyNote.height) / 2f));
            _noteUntil = Time.realtimeSinceStartup + 6f;
        }

        /// <summary>In the place of the game's Haggle button when the shop has none, else left of it, on the line of
        /// the Trade button. The game shows or hides Haggle and moves its buttons after the screen is built, so this
        /// runs every frame and not only once (a button placed once lay over Haggle; the kind of issue 45).</summary>
        static void PlaceBuyAll(GComponent host)
        {
            var trade = host.GetChild("Btn1");
            if (trade == null || !Alive(_buyAll)) return;
            var haggle = host.GetChild("Btn2");
            bool free = haggle != null && (!haggle.visible || haggle.displayObject == null || haggle.displayObject.parent == null);
            float x = free ? haggle.x : 1211f, y = trade.y;
            if (Math.Abs(_buyAll.x - x) > 0.5f || Math.Abs(_buyAll.y - y) > 0.5f)
            {
                _buyAll.SetXY(x, y);
                if (Alive(_buyNote) && _buyNote.text.Length > 0)
                    _buyNote.SetXY((float)Math.Round(_buyAll.x - 18f - _buyNote.width), (float)Math.Round(_buyAll.y + (_buyAll.height - _buyNote.height) / 2f));
            }
        }

        // ---------- each frame ----------

        internal static void Tick()
        {
            if (Sell.S == null && Own.S == null) return;
            try
            {
                var host = Sell.S?.ui_Panel?.parent;
                if (!Alive(host) || !host.onStage) return;
                if ((KindOn || BuyAllOn) && (_main == null || !Alive(_main) || _main.Pointer != host.Pointer)) Attach();
                if (Alive(_buyAll)) { if (_buyAll.visible != BuyAllOn) _buyAll.visible = BuyAllOn; if (BuyAllOn) PlaceBuyAll(host); }
                if (Alive(_buyNote) && _buyNote.text.Length > 0 && Time.realtimeSinceStartup > _noteUntil) _buyNote.text = "";
                if (Alive(_buyNote) && !BuyAllOn && _buyNote.text.Length > 0) _buyNote.text = "";
            }
            catch (Exception e) { Last = "tick: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        /// <summary>The mod menu changed an option: show or hide the controls, and give back the full list when the filter goes off.</summary>
        internal static void Apply()
        {
            try
            {
                foreach (var side in new[] { Own, Sell })
                {
                    if (!KindOn && side.Kind.Length > 0) { side.Kind = ""; if (side.S != null && Alive(side.S.ui_List)) side.S.SetFiterItem(); }
                    Refresh(side);
                }
            }
            catch (Exception e) { Last = "apply: " + e.GetType().Name + ": " + e.Message; Compat.Fail("shop-tools", e); }
        }

        // ---------- dev ----------

        internal static string Dump()
        {
            var sb = new StringBuilder();
            try
            {
                var ci = _logic?._CoinIng;
                sb.AppendLine($"coining: {(ci == null ? "null" : ci.info?.d_name + " count=" + ci.count + " price=" + ci.price + " own=" + ci.isown)}; own coin {Own.S?._Coin?.count}; shop coin {Sell.S?._Coin?.count}");
                foreach (var side in new[] { Own, Sell })
                {
                    var c = side.S?._InCart;
                    if (c != null) for (int i = 0; i < c.Count; i++) sb.AppendLine($"  cart {(side == Own ? "pack" : "shop")} {c[i]?.info?.d_name} count={c[i]?.count} price={c[i]?.price}");
                    var fc = side.S?._FiterCar;
                    if (fc != null) sb.AppendLine($"  fitercar {(side == Own ? "pack" : "shop")} {fc.Count}");
                    if (_logic != null && c != null) sb.AppendLine($"  AccountPrice {(side == Own ? "pack" : "shop")} = {_logic.AccountPrice(c)}");
                }
            }
            catch (Exception e) { sb.AppendLine("coin dump: " + e.Message); }
            sb.AppendLine($"kind filter {KindOn}, buy all {BuyAllOn}; filtered {Filtered} times; logic {(_logic != null)}; money left {Money()}; last: {Last}");
            foreach (var side in new[] { Own, Sell })
            {
                var s = side.S;
                if (s == null) { sb.AppendLine("side: none"); continue; }
                sb.AppendLine($"side {(s.isOwn ? "pack" : "shop")} tag={s._SeltTag} kind='{side.Kind}' all={s._All?.Count} shown={s._Fiter?.Count} incart={s._InCart?.Count} box={(Alive(side.Box) ? side.Box.x + "," + side.Box.y + (side.Box.visible ? "" : " hidden") : "none")}");
                foreach (var kv in side.Present) sb.AppendLine("  kind " + kv.Key + " " + kv.Value);
                var all = s._All;
                if (all == null) continue;
                for (int i = 0; i < all.Count && i < 60; i++)
                {
                    var r = all[i];
                    if (r?.info == null) continue;
                    sb.AppendLine($"  [{i}] {r.info.d_name} | {KindOf(r, out int o)} ({o}) count={r.count} price={r.price}");
                }
            }
            return sb.ToString();
        }

        internal static string Kinds()
        {
            var sb = new StringBuilder();
            for (int i = 0; i <= 13; i++) sb.AppendLine("KFType " + i + " = " + (KFName(i) ?? "-"));
            var seen = new Dictionary<string, (int n, string ex)>();
            void Note2(string k, string ex) { seen[k] = seen.TryGetValue(k, out var v) ? (v.n + 1, v.ex) : (1, ex); }
            foreach (var d in Resources.FindObjectsOfTypeAll<ItemDataSet>())
            {
                if (d == null) continue;
                if (d._KangFuSkill != null) Note2("ult kf=" + (int)d._KangFuSkill.KfType, d._Name);
                if (d._MakeData != null) Note2("recipe make=" + (int)d._MakeData._MakeType, d._Name + "/" + (TextStore.TryTranslate(d._Name, out var en) ? en : "?"));
            }
            var keys = new List<string>(seen.Keys); keys.Sort(StringComparer.Ordinal);
            foreach (var k in keys) sb.AppendLine($"{seen[k].n,5}  {k}  e.g. {seen[k].ex}");
            return sb.ToString();
        }
    }

    public class ShopTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("shop-tools");
        public ShopTick(IntPtr ptr) : base(ptr) { }
        void Update()
        {
            if (!F.Ok) return; try { Shop.Tick(); } catch (Exception e) { Compat.Fail(F, e); }
        }
    }
}
