using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FairyGUI;
using HarmonyLib;
using PixelCrushers.DialogueSystem;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// Travel markers: an icon over the head of every person who can take the Player to other places (the relay
    /// station keepers with their bird carts, ferrymen), and the same icon on the local map.
    ///
    /// How the game makes such a person: nothing in the game names them. Every person who talks has a
    /// DialogueSystemTrigger with a conversation and the entry to start at; travel is the story command
    /// GoOtherMap("place") in the script of the entries the talk leads to. So a person is a travel person when
    /// the talk that starts at their entry can lead to GoOtherMap for at least MinPlaces different places. One
    /// trip somewhere in a quest talk does not count. The talk is read from the game's own dialogue database,
    /// so every such person on every map is found, also ones added by the DLC.
    /// </summary>
    internal static class Relay
    {
        internal static bool On;
        internal const int MinPlaces = 3;
        internal static int Made, Live;
        internal static string Last = "";

        static readonly Regex Go = new Regex("GoOtherMap\\s*\\(\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        static readonly Dictionary<string, List<string>> Talks = new Dictionary<string, List<string>>();   // "conv|entry" -> places
        static readonly Dictionary<IntPtr, Mark> Marks = new Dictionary<IntPtr, Mark>();

        internal sealed class Mark
        {
            public DialogueSystemTrigger Trigger; public Transform Who; public GameObject Go; public SpriteRenderer R;
            public List<string> Places; public float Head; public string Name, Path;
        }

        internal static void Begin(Plugin plugin, Harmony h)
        {
            // the local map: catch the map page when the game fills it, to put the icons on it
            foreach (var n in new[] { "InitData", "RefreshData" })
            {
                var m = AccessTools.Method(typeof(MapUILogicResident.CMapBase), n);
                if (m == null) throw new MissingMethodException("MapUILogicResident.CMapBase." + n);
                h.Patch(m, postfix: new HarmonyMethod(typeof(Relay).GetMethod(nameof(MapPostfix), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            }
            if (typeof(DialogueSystemTrigger).GetProperty("startConversationEntryID") == null) throw new MissingMemberException("DialogueSystemTrigger.startConversationEntryID");
            plugin.AddComponent<RelayTick>();
        }

        // ---------------------------------------------------------------- the talk

        static readonly Regex Set = new Regex("Variable\\s*\\[\\s*\"([^\"]+)\"\\s*\\]\\s*=(?!=)\\s*([^;\\r\\n]+)", RegexOptions.Compiled);
        static readonly Regex Test = new Regex("Variable\\s*\\[\\s*\"([^\"]+)\"\\s*\\]\\s*(==|~=)\\s*([^\\s\\)]+)", RegexOptions.Compiled);

        static string Plain(string v) => v.Trim().Trim('"', '\'').Trim();

        /// <summary>Whether an entry's condition can hold, as far as the variables the trigger sets tell: the town
        /// talks (City_临州 ...) are one conversation for all the people of a town, each person's trigger sets
        /// Variable["City_临州"] = n first, and the first entries test that number.</summary>
        static bool CanHold(string cond, Dictionary<string, string> vars)
        {
            if (string.IsNullOrEmpty(cond) || vars.Count == 0) return true;
            foreach (Match m in Test.Matches(cond))
            {
                if (!vars.TryGetValue(m.Groups[1].Value, out var have)) continue;
                bool same = have == Plain(m.Groups[3].Value);
                if (m.Groups[2].Value == "==" ? !same : same) return false;
            }
            return true;
        }

        /// <summary>The places the talk of a trigger can send the Player to from a choice of places: an entry
        /// whose answers (the Player's lines) lead to GoOtherMap("place") for at least MinPlaces different places.
        /// Read once per conversation and set of variables.</summary>
        internal static List<string> PlacesOf(DialogueSystemTrigger t, out string why)
        {
            why = "";
            var conv = t.conversation;
            if (string.IsNullOrEmpty(conv)) return null;
            var vars = new Dictionary<string, string>();
            var lua = t.luaCode;
            if (!string.IsNullOrEmpty(lua)) foreach (Match m in Set.Matches(lua)) vars[m.Groups[1].Value] = Plain(m.Groups[2].Value);
            var vk = new List<string>(); foreach (var kv in vars) vk.Add(kv.Key + "=" + kv.Value); vk.Sort();
            string key = conv + "|" + t.startConversationEntryID + "|" + string.Join(";", vk);
            if (Talks.TryGetValue(key, out var have)) { Whys.TryGetValue(key, out why); return have; }
            var list = new List<string>();
            var db = DialogueManager.masterDatabase;
            if (db == null) return list;          // not cached: the database is not there yet
            Talks[key] = list;
            var c = db.GetConversation(conv);
            if (c == null) return list;
            var first = t.startConversationEntryID >= 0 ? c.GetDialogueEntry(t.startConversationEntryID) : c.GetFirstDialogueEntry();
            if (first == null) return list;
            var seen = new HashSet<long>();
            var todo = new Queue<DialogueEntry>();
            todo.Enqueue(first); seen.Add(Key(first));
            int steps = 0;
            var menu = new List<string>();
            while (todo.Count > 0 && steps++ < 3000)
            {
                var e = todo.Dequeue();
                menu.Clear();
                foreach (var kid in Kids(db, e))
                {
                    if (!CanHold(kid.conditionsString, vars)) continue;
                    if (!seen.Add(Key(kid))) { if (IsPlayer(db, kid)) Collect(db, kid, menu); continue; }
                    todo.Enqueue(kid);
                    if (IsPlayer(db, kid)) Collect(db, kid, menu);
                }
                if (menu.Count >= MinPlaces)
                {
                    foreach (var p in menu) if (!list.Contains(p)) list.Add(p);
                    if (why.Length == 0) why = "choice after entry " + e.id;
                }
            }
            Whys[key] = why;
            return list;
        }

        static readonly Dictionary<string, string> Whys = new Dictionary<string, string>();
        static long Key(DialogueEntry e) => ((long)e.conversationID << 32) | (uint)e.id;

        static IEnumerable<DialogueEntry> Kids(DialogueDatabase db, DialogueEntry e)
        {
            var links = e.outgoingLinks;
            if (links == null) yield break;
            for (int i = 0; i < links.Count; i++)
            {
                var l = links[i];
                var cc = db.GetConversation(l.destinationConversationID);
                var next = cc?.GetDialogueEntry(l.destinationDialogueID);
                if (next != null) yield return next;
            }
        }

        static readonly Dictionary<int, bool> Players = new Dictionary<int, bool>();
        static bool IsPlayer(DialogueDatabase db, DialogueEntry e)
        {
            int id = e.ActorID;
            if (!Players.TryGetValue(id, out var p)) { var a = db.GetActor(id); Players[id] = p = a != null && a.IsPlayer; }
            return p;
        }

        /// <summary>The first place an answer leads to: GoOtherMap in the answer or in the few lines after it.</summary>
        static void Collect(DialogueDatabase db, DialogueEntry answer, List<string> into)
        {
            var seen = new HashSet<long>();
            var level = new List<DialogueEntry> { answer };
            for (int depth = 0; depth < 5 && level.Count > 0; depth++)
            {
                var next = new List<DialogueEntry>();
                foreach (var e in level)
                {
                    if (!seen.Add(Key(e))) continue;
                    var s = e.userScript;
                    if (!string.IsNullOrEmpty(s) && s.Contains("GoOtherMap"))
                    {
                        var m = Go.Match(s);
                        if (m.Success) { if (!into.Contains(m.Groups[1].Value)) into.Add(m.Groups[1].Value); return; }
                    }
                    foreach (var k in Kids(db, e)) next.Add(k);
                }
                level = next;
            }
        }

        /// <summary>A trigger the Player talks to (the "use" key at a person), not one walked into.</summary>
        static bool Talking(DialogueSystemTrigger t) => t.trigger.ToString() == "OnUse";

        static bool IsTravel(List<string> places) => places != null && places.Count >= MinPlaces;

        // ---------------------------------------------------------------- finding the people

        static float _lookAt;
        static bool _warned;

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            Animate(now);
            MapTick(now);
            if (now < _lookAt) return;
            _lookAt = now + 1f;
            try { Scan(); }
            catch (Exception e)
            {
                if (!_warned) { _warned = true; Plugin.L.LogWarning("travel markers: " + e.GetType().Name + ": " + e.Message); }
                Compat.Fail("travel-markers", e);
            }
        }

        static void Scan()
        {
            List<IntPtr> gone = null;
            foreach (var kv in Marks)
                if (kv.Value == null || kv.Value.Trigger == null || (kv.Value.Go == null)) (gone ??= new List<IntPtr>()).Add(kv.Key);
            if (gone != null) foreach (var k in gone) Marks.Remove(k);
            if (!On) { foreach (var m in Marks.Values) if (m != null && m.Go.activeSelf) m.Go.SetActive(false); Live = 0; return; }
            int live = 0;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<DialogueSystemTrigger>())
            {
                if (t == null) continue;
                if (!Marks.TryGetValue(t.Pointer, out var m))
                {
                    if (!Talking(t)) { Marks[t.Pointer] = null; continue; }
                    var places = PlacesOf(t, out _);
                    if (places == null || (places.Count == 0 && DialogueManager.masterDatabase == null)) continue;
                    m = IsTravel(places) ? Make(t, places) : null;
                    Marks[t.Pointer] = m;
                }
                if (m == null) continue;
                bool show = t.enabled && t.gameObject.activeInHierarchy;
                if (m.Go.activeSelf != show) m.Go.SetActive(show);
                // the map shows where the person stands now; one switched off (a keeper who goes inside at
                // night, a person the story has sent away) is taken off it, one whose part of the town was
                // unloaded stays on it where last seen
                if (show) { live++; Seen[m.Path] = new Vector3(m.Who.position.x, m.Who.position.y + m.Head * 0.5f, 0f); }
                else Seen.Remove(m.Path);
            }
            foreach (var m in Marks.Values)
                if (m != null && m.Trigger != null && !m.Trigger.gameObject.activeInHierarchy && m.Go.activeSelf) { m.Go.SetActive(false); Seen.Remove(m.Path); }
            Live = live;
        }

        /// <summary>The person a trigger belongs to: the nearest object up the tree with the game's NPCComponent,
        /// else the trigger's own object.</summary>
        static Transform WhoOf(DialogueSystemTrigger t)
        {
            for (var p = t.transform; p != null; p = p.parent)
                if (p.GetComponent<NPCComponent>() != null) return p;
            return t.transform;
        }

        static float HeadOf(Transform who)
        {
            float top = float.MinValue;
            foreach (var r in who.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r.name.StartsWith("bs_", StringComparison.Ordinal)) continue;
                if (r.bounds.size.y > 6f) continue;            // a shadow or a big effect, not the person
                top = Mathf.Max(top, r.bounds.max.y);
            }
            return top == float.MinValue ? who.position.y + 1.6f : top;
        }

        static Mark Make(DialogueSystemTrigger t, List<string> places)
        {
            var m = new Mark { Trigger = t, Places = places, Who = WhoOf(t) };
            m.Name = m.Who.name;
            m.Path = t.gameObject.scene.name + ":" + PathOf(m.Who);
            var go = new GameObject("bs_travel_mark");
            go.transform.SetParent(m.Who, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = Icon.Sprite();
            var mat = Icon.Material(); if (mat != null) r.sharedMaterial = mat;
            Icon.Layer(r);
            m.Go = go; m.R = r;
            m.Head = HeadOf(m.Who) - m.Who.position.y;
            Made++;
            Last = "made " + m.Name + " (" + t.conversation + " " + t.luaCode + ": " + string.Join(", ", places) + ")";
            return m;
        }

        /// <summary>From the top of the head to the middle of the icon: clear of the name the game writes over a person.</summary>
        const float Lift = 1.0f;

        static Transform _player;
        static float _playerAt;

        static void Animate(float now)
        {
            if (!On || Marks.Count == 0) return;
            if (now > _playerAt) { var p = GameObject.Find("Player"); _player = p != null ? p.transform : null; _playerAt = now + 2f; }
            float bob = 0.06f * Mathf.Sin(now * 2.4f);
            foreach (var m in Marks.Values)
            {
                if (m == null || m.Go == null || !m.Go.activeInHierarchy) continue;
                var w = m.Who.position;
                var tr = m.Go.transform;
                tr.position = new Vector3(w.x, w.y + m.Head + Lift + bob, w.z);
                var ls = m.Who.lossyScale;
                tr.localScale = new Vector3(1f / (Mathf.Abs(ls.x) > 1e-4f ? ls.x : 1f), 1f / (Mathf.Abs(ls.y) > 1e-4f ? ls.y : 1f), 1f);
            }
        }

        // ---------------------------------------------------------------- the local map

        /// <summary>Every travel person seen this session, by scene and path: where they stand (the middle of
        /// the body). The map shows them also when their part of the town is not loaded around the Player now.</summary>
        static readonly Dictionary<string, Vector3> Seen = new Dictionary<string, Vector3>();
        static MapUILogicResident.CMapBase _map;
        static readonly List<GLoader> Pins = new List<GLoader>();
        static NTexture _ntex;
        internal static string MapLast = "";

        static void MapPostfix(MapUILogicResident.CMapBase __instance)
        {
            if (!Compat.IsOn("travel-markers")) return;
            try { if (__instance != null && __instance.isLocal) { _map = __instance; _pinsAt = 0f; FreshPins(); } } catch (Exception e) { Compat.Fail("travel-markers", e); }
        }

        /// <summary>When the page opens, before FairyGUI draws it: pins whose picture lost its materials (the game
        /// destroys them when it unloads a map) get a new picture, or FairyGUI fails on the first of them and draws
        /// nothing of the page after it: no frame, buttons or Quest Guide (GitHub issue 48).</summary>
        static void FreshPins()
        {
            if (_ntex != null && !Badge.Dead(_ntex)) return;
            Pictures.Free(_ntex);
            _ntex = new NTexture(Icon.Texture); try { _ntex.destroyMethod = DestroyMethod.None; } catch (Exception) { }
            foreach (var p in Pins) if (p != null && !p.isDisposed) p.texture = _ntex;
        }

        static float _pinsAt;
        static bool _mapWarned;

        /// <summary>Twice a second while the local map is open: one pin per travel person whose place falls on
        /// the map's picture, a child of the picture so it pans and zooms with it.</summary>
        static void MapTick(float now)
        {
            if (_map == null || now < _pinsAt) return;
            _pinsAt = now + 0.5f;
            try
            {
                GObject holder = null;
                var label = _map.ui_Map;
                if (label != null && !label.isDisposed && label.onStage) holder = label.GetChild("map") ?? label;
                if (holder == null || !On) { foreach (var p in Pins) if (p != null && !p.isDisposed) p.visible = false; if (holder == null && (label == null || label.isDisposed)) _map = null; return; }
                var comp = holder.asCom;
                if (comp == null) return;
                FreshPins();
                // people of the town loaded now, then the ones seen before
                Scan();
                int used = 0;
                var sb = new StringBuilder();
                foreach (var kv in Seen)
                {
                    var ui = _map.GetPositionToUI(kv.Value);
                    if (ui.x < 0f || ui.y < 0f || ui.x > comp.width || ui.y > comp.height) continue;
                    GLoader pin;
                    if (used < Pins.Count && Pins[used] != null && !Pins[used].isDisposed && Pins[used].parent == comp) pin = Pins[used];
                    else
                    {
                        pin = new GLoader { name = "bs_travel_pin", touchable = false, fill = FillType.ScaleFree };
                        pin.SetSize(PinSize, PinSize);
                        pin.SetPivot(0.5f, 0.5f, true);
                        comp.AddChild(pin);
                        if (used < Pins.Count) Pins[used] = pin; else Pins.Add(pin);
                    }
                    if (pin.texture == null || pin.texture.Pointer != _ntex.Pointer) pin.texture = _ntex;
                    // the game's own labels scale with the map; the pin keeps one size on screen
                    float sc = comp.scaleX > 0.01f ? 1f / comp.scaleX : 1f;
                    pin.SetScale(sc, sc);
                    pin.SetXY(ui.x, ui.y);
                    pin.visible = true;
                    // over the map picture, under the game's own place names and the Player's marker
                    var main = comp.GetChild("Main");
                    int under = main != null ? comp.GetChildIndex(main) + 1 : 0;
                    if (comp.GetChildIndex(pin) != under) comp.SetChildIndex(pin, under);
                    used++;
                    sb.Append(kv.Key.Substring(kv.Key.LastIndexOf('/') + 1)).Append(" at ").Append(F(ui.x)).Append(',').Append(F(ui.y)).Append("; ");
                }
                for (int i = used; i < Pins.Count; i++) if (Pins[i] != null && !Pins[i].isDisposed) Pins[i].visible = false;
                MapLast = $"{used} pins on the map ({comp.width:0}x{comp.height:0}, scale {comp.scaleX:0.00}): {sb}";
            }
            catch (Exception e)
            {
                if (!_mapWarned) { _mapWarned = true; Plugin.L.LogWarning("travel markers, map: " + e.GetType().Name + ": " + e.Message); }
                Compat.Fail("travel-markers", e);
                _map = null;
            }
        }

        const float PinSize = 44f;

        /// <summary>dev "relaymap": the map page and how world places land on it (the game's own jump points
        /// next to where GetPositionToUI puts their world places).</summary>
        internal static string MapDump()
        {
            var sb = new StringBuilder();
            sb.AppendLine(MapLast);
            if (_map == null) return sb.Append("no local map caught").ToString();
            var label = _map.ui_Map;
            sb.AppendLine($"ui_Map {(label == null ? "null" : label.name + " " + label.width + "x" + label.height + " onStage " + label.onStage)}");
            var holder = label?.GetChild("map")?.asCom;
            if (holder != null)
            {
                sb.AppendLine($"map {holder.width}x{holder.height} at {holder.x},{holder.y} scale {holder.scaleX} children {holder.numChildren}");
                for (int i = 0; i < holder.numChildren && i < 30; i++) { var c = holder.GetChildAt(i); sb.AppendLine($"  {c.name} {c.resourceURL} at {F(c.x)},{F(c.y)} size {F(c.width)}x{F(c.height)} pivot {c.pivotX},{c.pivotY} anchor {c.pivotAsAnchor} vis {c.visible}"); }
            }
            var jp = _map._JumpPoint;
            if (jp != null) sb.AppendLine("jump points " + jp.Count + (jp.Count > 0 && jp[0] != null ? " parent " + jp[0].parent?.name : ""));
            var player = GameObject.Find("Player");
            if (player != null) { var u = _map.GetPositionToUI(player.transform.position); sb.AppendLine($"player world {F(player.transform.position.x)},{F(player.transform.position.y)} -> ui {F(u.x)},{F(u.y)}; ui_MapPlayer at {(_map.ui_MapPlayer == null ? "-" : F(_map.ui_MapPlayer.x) + "," + F(_map.ui_MapPlayer.y) + " parent " + _map.ui_MapPlayer.parent?.name)}"); }
            foreach (var kv in Seen) sb.AppendLine("seen " + kv.Key + " at " + F(kv.Value.x) + "," + F(kv.Value.y));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- dev

        /// <summary>dev "loadobj part": makes the buildings of the map's LoadObj loaders whose building's name has
        /// the part (the game places some town houses only later in the story), to test with.</summary>
        internal static string LoadObjs(string part)
        {
            var sb = new StringBuilder();
            foreach (var l in Resources.FindObjectsOfTypeAll<LoadObj>())
            {
                if (l == null || l.gameObject.scene.name == null || l.LoadGameObj == null) continue;
                if (l.LoadGameObj.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0) continue;
                sb.Append($"{PathOf(l.transform)} at {F(l.transform.position.x)},{F(l.transform.position.y)} on={l.gameObject.activeInHierarchy} building={l.LoadGameObj.name} made={(l.Instance != null)}");
                if (l.Instance == null)
                {
                    var go = UnityEngine.Object.Instantiate(l.LoadGameObj, l.transform, false);
                    l.Instance = go;
                    if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
                    sb.Append(" -> made at " + F(go.transform.position.x) + "," + F(go.transform.position.y));
                }
                sb.AppendLine();
            }
            return sb.Length == 0 ? "no loader for " + part : sb.ToString();
        }

        /// <summary>dev "relaywake": switches on the objects above every travel person of the loaded maps
        /// (a keeper the game shows only by day, say), to test with.</summary>
        internal static string Wake()
        {
            var sb = new StringBuilder();
            foreach (var t in Resources.FindObjectsOfTypeAll<DialogueSystemTrigger>())
            {
                if (t == null || t.gameObject.scene.name == null || t.gameObject.activeInHierarchy) continue;
                if (!Talking(t) || !IsTravel(PlacesOf(t, out _))) continue;
                bool room = false; for (var p = t.transform; p != null; p = p.parent) if (p.name.IndexOf("shinei", StringComparison.OrdinalIgnoreCase) >= 0) room = true;
                if (room) continue;
                for (var p = t.transform; p != null; p = p.parent) if (!p.gameObject.activeSelf) { p.gameObject.SetActive(true); sb.AppendLine("on: " + PathOf(p)); }
            }
            return sb.Length == 0 ? "nothing to switch on" : sb.ToString();
        }

        internal static void Reset()
        {
            foreach (var m in Marks.Values) if (m != null && m.Go != null) UnityEngine.Object.Destroy(m.Go);
            Marks.Clear(); Talks.Clear(); _lookAt = 0f;
        }

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string PathOf(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }

        internal static string State => $"travel markers {(On ? "on" : "off")}: {Marks.Count} triggers looked at, {Live} shown, {Made} made; {Last}";

        /// <summary>dev "relay": the talking people on the map and what their talk can lead to. "relay all" also
        /// lists people whose talk leads nowhere; "relay comps" lists the parts of each travel person.</summary>
        internal static string Dump(string arg)
        {
            var sb = new StringBuilder();
            sb.AppendLine(State);
            var player = GameObject.Find("Player");
            if (player != null) sb.AppendLine("player " + F(player.transform.position.x) + "," + F(player.transform.position.y));
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<DialogueSystemTrigger>())
            {
                if (t == null) continue;
                bool asset = t.gameObject.scene.name == null;
                if (asset != (arg == "assets")) continue;
                var places = PlacesOf(t, out var why);
                bool travel = Talking(t) && IsTravel(places);
                if (arg != "all" && !(Talking(t) && IsTravel(places))) continue;
                n++;
                var who = WhoOf(t);
                sb.Append($"{(t.gameObject.activeInHierarchy ? "on " : "off")} {(travel ? "TRAVEL" : "      ")} {PathOf(t.transform)} at {F(t.transform.position.x)},{F(t.transform.position.y)} trig={t.trigger} conv='{t.conversation}' start={t.startConversationEntryID} lua='{t.luaCode}' who={who.name} {why}");
                if (places != null && places.Count > 0) sb.Append(" -> " + string.Join(", ", places));
                sb.AppendLine();
                if (arg == "comps" && travel)
                {
                    var names = new List<string>();
                    foreach (var c in who.GetComponents<Component>()) if (c != null) names.Add(c.GetIl2CppType().Name);
                    sb.AppendLine("   who parts: " + string.Join(", ", names) + " head " + F(HeadOf(who)) + " pos y " + F(who.position.y));
                    foreach (var r in who.GetComponentsInChildren<Renderer>())
                        sb.AppendLine($"   renderer {r.name} {r.GetIl2CppType().Name} {r.sortingLayerName}/{r.sortingOrder} min {F(r.bounds.min.y)} max {F(r.bounds.max.y)} on={r.enabled}");
                }
                if (n > 200) break;
            }
            sb.AppendLine(n + " listed");
            return sb.ToString();
        }
    }

    /// <summary>The travel icon, drawn once in code: a round gold badge with a dark ink edge and a dark arrow
    /// with speed lines, pointing right.</summary>
    internal static class Icon
    {
        static Sprite _sprite;
        static Material _material;
        static Texture2D _tex;
        internal static Texture2D Texture { get { Sprite(); return _tex; } }

        internal static Sprite Sprite()
        {
            if (_sprite != null) return _sprite;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "bs_travel_icon", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var ink = new Color(0.12f, 0.08f, 0.05f);
            var goldTop = new Color(0.99f, 0.88f, 0.58f);
            var goldLow = new Color(0.86f, 0.62f, 0.27f);
            var c0 = new Vector2(64f, 64f);
            const float R = 52f, Edge = 5.5f;
            // the glyph: an arrow pointing right (head triangle + short shaft) with three speed lines behind it
            var head = new[] { new Vector2(100f, 64f), new Vector2(72f, 90f), new Vector2(72f, 38f) };
            var shaft = new[] { new Vector2(48f, 72f), new Vector2(48f, 56f), new Vector2(76f, 56f), new Vector2(76f, 72f) };
            var lines = new[] { new Vector2(28f, 86f), new Vector2(44f, 86f), new Vector2(20f, 64f), new Vector2(38f, 64f), new Vector2(28f, 42f), new Vector2(44f, 42f) };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float dc = (p - c0).magnitude - R;                    // < 0 inside the badge
                float shadowD = (p + new Vector2(-3f, 4f) - c0).magnitude - R;
                float outer = Mathf.Clamp01(Edge + 0.5f - dc);
                float fill = Mathf.Clamp01(-dc + 0.5f);
                float t = Mathf.InverseLerp(12f, 116f, p.y);
                var gold = Color.Lerp(goldLow, goldTop, t);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(-dc - 4f) / 1.5f) * 0.35f;
                gold = Color.Lerp(gold, Color.white, rim * Mathf.Clamp01(t + 0.3f));
                // glyph coverage
                float dg = Mathf.Min(Poly(p, head), Poly(p, shaft));
                for (int i = 0; i < lines.Length; i += 2) dg = Mathf.Min(dg, Capsule(p, lines[i], lines[i + 1], 5f));
                float glyph = Mathf.Clamp01(-dg + 0.5f);
                var col = Color.Lerp(ink, gold, fill);
                col = Color.Lerp(col, ink, glyph * fill);
                float a = outer;
                float sa = 0.45f * Mathf.Clamp01((Edge + 8f - shadowD) / 8f) * (1f - a);
                float outA = a + sa;
                px[y * S + x] = outA > 0f ? new Color(col.r * a / outA, col.g * a / outA, col.b * a / outA, outA) : new Color(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            _tex = tex;
            // 160 texture pixels per unit: the badge is 0.8 units wide, a bit under half the height of a person
            _sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 160f);
            _sprite.name = "bs_travel_icon";
            _sprite.hideFlags = HideFlags.HideAndDontSave;
            return _sprite;
        }

        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var e = b - a; float h = Mathf.Clamp01(Vector2.Dot(p - a, e) / e.sqrMagnitude);
            return (p - a - e * h).magnitude - r;
        }

        static float Poly(Vector2 p, Vector2[] v)
        {
            float best = float.MaxValue; bool inside = true; float sign = 0f;
            for (int i = 0; i < v.Length; i++)
            {
                Vector2 a = v[i], b = v[(i + 1) % v.Length];
                var e = b - a; var w = p - a;
                float t = Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                best = Mathf.Min(best, (w - e * t).magnitude);
                float cr = e.x * w.y - e.y * w.x;
                if (sign == 0f) sign = Mathf.Sign(cr);
                else if (Mathf.Sign(cr) != sign && cr != 0f) inside = false;
            }
            return inside ? -best : best;
        }

        internal static Material Material()
        {
            if (_material != null) return _material;
            foreach (var n in new[] { "Universal Render Pipeline/2D/Sprite-Unlit-Default", "Sprites/Default", "Universal Render Pipeline/Unlit" })
            {
                var sh = Shader.Find(n);
                if (sh == null) continue;
                _material = new Material(sh) { name = "bs_travel_icon" };
                _material.hideFlags = HideFlags.HideAndDontSave;
                return _material;
            }
            return null;
        }

        static int _layerId = -1, _order;

        internal static void Layer(SpriteRenderer r)
        {
            if (_layerId == -1)
            {
                _layerId = SortingLayer.NameToID("Shinei9"); _order = 997;
                if (_layerId == 0 || !SortingLayer.IsValid(_layerId))
                {
                    var layers = SortingLayer.layers; if (layers != null && layers.Length > 0) _layerId = layers[layers.Length - 1].id;
                    _order = 32000;
                }
            }
            r.sortingLayerID = _layerId; r.sortingOrder = _order;
        }
    }

    public class RelayTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("travel-markers");
        public RelayTick(IntPtr ptr) : base(ptr) { }
        void Update()
        {
            if (!F.Ok) return; try { Relay.Tick(); } catch (Exception e) { Compat.Fail(F, e); }
        }
    }
}
