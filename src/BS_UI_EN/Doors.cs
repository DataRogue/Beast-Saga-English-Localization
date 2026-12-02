using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// Entrance arrows: a small gold arrow hanging over the door of every building or cave the player can
    /// walk into, pointing down at it, so a door can be found from behind or beside a building.
    ///
    /// How the game marks a way in: every door is a pair of EnterRoomTrigger components, one in the outside
    /// world ("Shiwai") with IsOutTrigger = true, one inside ("Shinei") that leads back out. Walking into the
    /// outside one swaps the outside picture for the room (ShowRoom / HideRoom). So the arrows go on exactly the
    /// EnterRoomTriggers that are switched on, whose trigger box is on, and that are outside ones; the ways
    /// on from inside a room (stairs, secret passages, the way back out) are not marked. Nothing of the game is
    /// hooked: the triggers are looked for once a second and each arrow is a child of its trigger, so it shows
    /// and goes with it (a map that unloads takes its arrows along).
    ///
    /// The arrow is drawn over roofs and walls (sorting layer Shinei9, just under the game's fade mask) without
    /// lights, so it reads the same by night. While the Player is in a room the game draws the Player on the
    /// room's "Shinei" layers and leaves the outside world unlit; the arrows of the outside are hidden then.
    /// </summary>
    internal static class Doors
    {
        /// <summary>0 off (the default), 1 Inspect Mode: only while the game's highlight key is held (Alt, or the
        /// key or pad button it is bound to: the game's own KeyCodeManager.PutKeyShowOutLine), 2 always on.</summary>
        internal static int Mode;
        static bool On => Mode != 0;
        internal static int Made, Live;
        internal static string Last = "";

        static Sprite _sprite;
        static Material _material;
        static readonly Dictionary<IntPtr, Arrow> Arrows = new Dictionary<IntPtr, Arrow>();

        internal sealed class Arrow
        {
            public EnterRoomTrigger Trigger; public Collider2D Box; public GameObject Go; public SpriteRenderer R;
            public Vector2 In; public float Back; public string How; public bool HomeInRoom;
        }

        internal static void Begin(Plugin plugin)
        {
            // What the arrows need from the game: fail here, with a line in the report, when it is gone.
            foreach (var p in new[] { "IsOutTrigger", "HideObjectName", "ShowRoomName" })
                if (typeof(EnterRoomTrigger).GetProperty(p) == null) throw new MissingMemberException("EnterRoomTrigger." + p);
            plugin.AddComponent<DoorsTick>();
        }

        // ---------------------------------------------------------------- the picture

        /// <summary>The arrow, drawn once in code: a warm gold arrow with a dark ink edge and a soft shadow, pointing up.</summary>
        static Sprite MakeSprite()
        {
            const int W = 96, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.name = "bs_entrance_arrow";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            // shape in pixels: head triangle and shaft, pointing up (+y)
            var tri = new[] { new Vector2(48f, 118f), new Vector2(10f, 70f), new Vector2(86f, 70f) };
            var rect = new[] { new Vector2(33f, 74f), new Vector2(33f, 16f), new Vector2(63f, 16f), new Vector2(63f, 74f) };
            var fillTop = new Color(0.98f, 0.86f, 0.55f);     // the gold of the game's place names, lighter at the tip
            var fillLow = new Color(0.85f, 0.63f, 0.28f);
            var ink = new Color(0.12f, 0.08f, 0.05f);
            const float Edge = 5.5f, Shadow = 9f;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Dist(p, tri, rect);                       // < 0 inside, > 0 outside
                var sp = p + new Vector2(-3f, 5f);                   // shadow falls down and right
                float ds = Dist(sp, tri, rect);
                float shadowA = 0.45f * Mathf.Clamp01((Edge + Shadow - ds) / Shadow);
                float outer = Mathf.Clamp01(Edge + 0.5f - d);        // coverage of shape + edge
                float fill = Mathf.Clamp01(-d + 0.5f);               // coverage of the gold
                float t = Mathf.InverseLerp(16f, 118f, p.y);
                var gold = Color.Lerp(fillLow, fillTop, t);
                // a thin light line just inside the edge, like the highlights of the game's frames
                float rim = Mathf.Clamp01(1f - Mathf.Abs(-d - 3f) / 1.5f) * 0.35f;
                gold = Color.Lerp(gold, Color.white, rim * Mathf.Clamp01(t + 0.3f));
                var c = Color.Lerp(ink, gold, fill);
                float a = outer;
                // shadow under everything
                var col = new Color(c.r, c.g, c.b, a);
                float sa = shadowA * (1f - a);
                float outA = a + sa;
                if (outA > 0f) col = new Color(col.r * a / outA, col.g * a / outA, col.b * a / outA, outA);
                else col = new Color(0f, 0f, 0f, 0f);
                px[y * W + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            // 128 texture pixels per world unit: the arrow is 0.75 x 1 units, about half the height of the Player
            var s = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 128f);
            s.name = "bs_entrance_arrow";
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        static float Dist(Vector2 p, Vector2[] a, Vector2[] b)
        {
            float da = PolyDist(p, a), db = PolyDist(p, b);
            return Mathf.Min(da, db);
        }

        /// <summary>Signed distance to a convex polygon: negative inside.</summary>
        static float PolyDist(Vector2 p, Vector2[] v)
        {
            float best = float.MaxValue; bool inside = true;
            int n = v.Length;
            float sign = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = v[i], b = v[(i + 1) % n];
                var e = b - a; var w = p - a;
                float t = Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                best = Mathf.Min(best, (w - e * t).magnitude);
                float cr = e.x * w.y - e.y * w.x;
                if (sign == 0f) sign = Mathf.Sign(cr);
                else if (Mathf.Sign(cr) != sign && cr != 0f) inside = false;
            }
            return inside ? -best : best;
        }

        static Material GetMaterial()
        {
            if (_material != null) return _material;
            // Unlit, so the arrow reads the same by night and in a dark cave.
            foreach (var n in new[] { "Universal Render Pipeline/2D/Sprite-Unlit-Default", "Sprites/Default", "Universal Render Pipeline/Unlit" })
            {
                var sh = Shader.Find(n);
                if (sh == null) continue;
                _material = new Material(sh) { name = "bs_entrance_arrow" };
                _material.hideFlags = HideFlags.HideAndDontSave;
                Last = "shader " + n;
                return _material;
            }
            return null;
        }

        // ---------------------------------------------------------------- finding the doors

        static float _lookAt;
        static bool _warned;
        static int _layerId, _order = 32000;

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            Animate(now);
            if (now < _lookAt) return;
            _lookAt = now + 1f;
            try { Scan(); }
            catch (Exception e)
            {
                if (!_warned) { _warned = true; Plugin.L.LogWarning("entrance arrows: " + e.GetType().Name + ": " + e.Message); }
                Compat.Fail("entrance-arrows", e);
            }
        }

        static void Scan()
        {
            // forget arrows whose trigger is gone (the map unloaded)
            List<IntPtr> gone = null;
            foreach (var kv in Arrows)
                if (kv.Value.Trigger == null || kv.Value.Go == null) (gone ??= new List<IntPtr>()).Add(kv.Key);
            if (gone != null) foreach (var k in gone) Arrows.Remove(k);
            if (!On) { foreach (var a in Arrows.Values) if (a.Go.activeSelf) a.Go.SetActive(false); Live = 0; return; }

            if (_sprite == null)
            {
                _sprite = MakeSprite();
                // Over every roof and wall, but under the game's fade mask (ParaManager/mapoutin_mask_fade,
                // layer Shinei9, order 999) that darkens the screen when the Player walks in or out of a room.
                _layerId = SortingLayer.NameToID("Shinei9");
                _order = 998;
                if (_layerId == 0 || !SortingLayer.IsValid(_layerId))
                {
                    var layers = SortingLayer.layers; if (layers != null && layers.Length > 0) _layerId = layers[layers.Length - 1].id;
                    _order = 32000;
                }
            }
            int live = 0;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<EnterRoomTrigger>())
            {
                if (t == null || !t.IsOutTrigger) continue;
                if (!Arrows.TryGetValue(t.Pointer, out var a))
                {
                    a = Make(t);
                    Arrows[t.Pointer] = a;
                    if (a == null) continue;
                }
                if (a == null) continue;
                bool show = a.Box != null && a.Box.enabled && t.enabled;
                if (a.Go.activeSelf != show) a.Go.SetActive(show);
                if (show) live++;
            }
            Live = live;
        }

        static Arrow Make(EnterRoomTrigger t)
        {
            Collider2D box = null;
            foreach (var c in t.GetComponents<Collider2D>()) if (c != null && c.isTrigger) { box = c; break; }
            if (box == null) return null;
            var a = new Arrow { Trigger = t, Box = box };
            Aim(a);
            a.HomeInRoom = InsideRoom(t.transform);
            var go = new GameObject("bs_entrance_arrow");
            go.transform.SetParent(t.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = _sprite;
            var m = GetMaterial(); if (m != null) r.sharedMaterial = m;
            r.sortingLayerID = _layerId;
            r.sortingOrder = _order;
            a.Go = go; a.R = r;
            Place(a, 0f);
            Made++;
            return a;
        }

        /// <summary>The arrow hangs over the doorway and points down at it, like a marker on the map: so it never
        /// needs to know which wall the door is in, and it shows over the roof when the door is on the far side.
        /// (Aiming it from the side the door is entered from was tried: the walkable ground does not tell, since
        /// the tops of cliffs and walls are walkable ground of their own in towns like Guanglin.)</summary>
        static void Aim(Arrow a)
        {
            var ext = a.Box.bounds.extents;
            a.In = Vector2.down;
            a.Back = ext.y * 0.25f + 0.55f;
            a.How = "over";
        }

        static void Place(Arrow a, float bob)
        {
            var c = (Vector2)a.Box.bounds.center;
            var at = c - a.In * (a.Back + bob);
            var tr = a.Go.transform;
            tr.position = new Vector3(at.x, at.y, a.Trigger.transform.position.z);
            tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-a.In.x, a.In.y) * Mathf.Rad2Deg);
            var ls = a.Trigger.transform.lossyScale;
            tr.localScale = new Vector3(1f / (Mathf.Abs(ls.x) > 1e-4f ? ls.x : 1f), 1f / (Mathf.Abs(ls.y) > 1e-4f ? ls.y : 1f), 1f);
        }

        static KeyCodeManager _keys;
        static float _keysAt;
        static bool _keysWarned;

        /// <summary>Whether the game is showing its outlines now: its own test for the highlight key, so a key
        /// the player bound to it in Key Bindings, or the pad button, works the same.</summary>
        static bool Inspecting()
        {
            if (Mode != 1) return false;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (_keys == null && now > _keysAt) { _keysAt = now + 2f; _keys = KeyCodeManager._Inst ?? UnityEngine.Object.FindObjectOfType<KeyCodeManager>(); }
                if (_keys != null) return _keys.PutKeyShowOutLine;
                return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            }
            catch (Exception e)
            {
                if (!_keysWarned) { _keysWarned = true; Plugin.L.LogWarning("entrance arrows: highlight key: " + e.Message); }
                Compat.Fail("entrance-arrows", e);
                _keys = null;
            }
            return false;
        }

        static Transform _player;
        static float _playerAt;
        static bool _playerInRoom;

        static bool InRoomLayer(string name) => name != null && name.StartsWith("Shinei", StringComparison.Ordinal);

        static Renderer _playerLook;

        /// <summary>The sorting layer the Player is drawn on: "Default" outside, "Shinei1".. in a room.</summary>
        static bool PlayerInRoom()
        {
            if (_player == null) return false;
            if (_playerLook == null || _playerLook.transform.parent != _player)
            {
                var front = _player.Find("Front");
                _playerLook = front != null ? front.GetComponent<Renderer>() : _player.GetComponentInChildren<Renderer>();
            }
            return _playerLook != null && InRoomLayer(_playerLook.sortingLayerName);
        }

        /// <summary>Whether a door is itself inside a room: the game keeps each place's outside under an object
        /// named "Shiwai" (outside) and its rooms under "Shinei" (inside).</summary>
        static bool InsideRoom(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
            {
                var n = p.name;
                if (n.IndexOf("shinei", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("shiwai", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }
            return false;
        }

        /// <summary>Every frame: a gentle nudge toward the door, and a fade when the Player stands at it.</summary>
        static void Animate(float now)
        {
            if (!On || Arrows.Count == 0) return;
            if (now > _playerAt) { var p = GameObject.Find("Player"); _player = p != null ? p.transform : null; _playerAt = now + 2f; }
            float bob = 0.09f * (0.5f + 0.5f * Mathf.Sin(now * 3.2f));
            // The world outside a room is not lit while the Player is in it (the room is drawn on its own
            // "Shinei" sorting layers), so an arrow shows only while the Player is on the same kind of layer.
            _playerInRoom = PlayerInRoom();
            bool wanted = Mode == 2 || Inspecting();
            foreach (var a in Arrows.Values)
            {
                if (a == null || a.Go == null || !a.Go.activeInHierarchy) continue;
                bool match = wanted && a.HomeInRoom == _playerInRoom;
                if (a.R.enabled != match) a.R.enabled = match;
                if (!match) continue;
                Place(a, bob);
                float alpha = 0.95f;
                if (_player != null)
                {
                    float d = Vector2.Distance(_player.position, a.Go.transform.position);
                    alpha = Mathf.Lerp(0.45f, 0.95f, Mathf.InverseLerp(0.5f, 1.5f, d));
                }
                var col = a.R.color; if (Mathf.Abs(col.a - alpha) > 0.01f) a.R.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        // ---------------------------------------------------------------- dev

        /// <summary>dev "doorsre": throw the arrows away so the next look makes and aims them again.</summary>
        internal static void Reset()
        {
            foreach (var a in Arrows.Values) if (a != null && a.Go != null) UnityEngine.Object.Destroy(a.Go);
            Arrows.Clear(); _lookAt = 0f;
        }

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => F(v.x) + "," + F(v.y);
        static string PathOf(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }
        static string Cols(GameObject g)
        {
            var sb = new StringBuilder();
            foreach (var c in g.GetComponents<Collider2D>())
                sb.Append(c.GetIl2CppType().Name).Append(c.enabled ? "" : "(off)").Append(c.isTrigger ? "T" : "").Append(" c=").Append(V(c.bounds.center)).Append(" s=").Append(V(c.bounds.size)).Append("; ");
            return sb.ToString();
        }

        internal static string State => $"arrows {(Mode == 0 ? "off" : Mode == 1 ? "inspect" + (Inspecting() ? " (key held)" : "") : "always")}: {Arrows.Count} doors known, {Live} shown, {Made} made; {Last}";

        /// <summary>dev "doors": the doors on the map. "doors all" also lists the triggers that are switched off; "doors long" prints the room names.</summary>
        internal static string Dump(string arg)
        {
            var sb = new StringBuilder();
            sb.AppendLine(State + "; player in a room: " + _playerInRoom);
            var player = GameObject.Find("Player");
            if (player != null) sb.AppendLine("player " + V(player.transform.position));
            foreach (var t in Resources.FindObjectsOfTypeAll<EnterRoomTrigger>())
            {
                if (t == null || t.gameObject.scene.name == null) continue;
                bool on = t.gameObject.activeInHierarchy;
                if (arg != "all" && !on) continue;
                Arrows.TryGetValue(t.Pointer, out var a);
                sb.Append($"{(on ? "on " : "off")} {(t.IsOutTrigger ? "OUT" : "in ")} {t.name} at {V(t.transform.position)} | {Cols(t.gameObject)}");
                if (a != null) sb.Append($" arrow in={V(a.In)} by {a.How} home={(a.HomeInRoom ? "room" : "world")} {(a.Go.activeInHierarchy ? "shown" : "hidden")}");
                if (arg == "long") sb.Append($" path={PathOf(t.transform)} hideObj='{t.HideObjectName}' showRoom='{t.ShowRoomName}' second={t.IsSecondTrigger} up='{t.UpTriggerName}'");
                sb.AppendLine();
            }
            if (arg == "layers")
            {
                foreach (var l in SortingLayer.layers) sb.AppendLine($"layer {l.id} {l.name} value {l.value}");
                var list = new List<(int, int, string)>();
                foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    list.Add((SortingLayer.GetLayerValueFromID(r.sortingLayerID), r.sortingOrder, $"{r.sortingLayerName}/{r.sortingOrder} {r.GetIl2CppType().Name} {PathOf(r.transform)} at {V(r.bounds.center)} size {V(r.bounds.size)} mat {(r.sharedMaterial != null ? r.sharedMaterial.name + "|" + (r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "") : "-")}"));
                }
                list.Sort((x, y) => x.Item1 != y.Item1 ? y.Item1.CompareTo(x.Item1) : y.Item2.CompareTo(x.Item2));
                for (int i = 0; i < list.Count && i < 40; i++) sb.AppendLine(list[i].Item3);
                var pl = GameObject.Find("Player");
                if (pl != null) foreach (var r in pl.GetComponentsInChildren<Renderer>()) sb.AppendLine("player renderer " + r.sortingLayerName + "/" + r.sortingOrder + " " + r.name);
                return sb.ToString();
            }
            foreach (var t in Resources.FindObjectsOfTypeAll<MapTransferTrriger>())
            {
                if (t == null || t.gameObject.scene.name == null) continue;
                bool on = t.gameObject.activeInHierarchy;
                if (arg != "all" && !on) continue;
                sb.AppendLine($"MTT {(on ? "on" : "off")} {PathOf(t.transform)} at {V(t.transform.position)} | {Cols(t.gameObject)}");
            }
            return sb.ToString();
        }
    }

    public class DoorsTick : MonoBehaviour
    {
        static readonly Feature F = Compat.Get("entrance-arrows");
        public DoorsTick(IntPtr ptr) : base(ptr) { }
        void Update()
        {
            if (!F.Ok) return; try { Doors.Tick(); } catch (Exception e) { Compat.Fail(F, e); }
        }
    }
}
