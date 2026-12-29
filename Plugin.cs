using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Runebook
{
    [BepInPlugin("melih.runebook", "Runebook", "1.5.0")]
    public class Plugin : BaseUnityPlugin
    {
        const string MarkKey = "runebook.mark", MarksKey = "runebook.marks";
        const int Capacity = 16;
        const float BookScale = 0.5f, TabletScale = 0.7f; // pencere boyutları

        static readonly Color Ink = new Color(0.20f, 0.11f, 0.05f), Faded = new Color(0.42f, 0.28f, 0.15f), Red = new Color(0.60f, 0.10f, 0.05f),
            Blue = new Color(0.08f, 0.25f, 0.62f), Chalk = new Color(0.90f, 0.87f, 0.80f), Glow = new Color(0.45f, 0.78f, 1f), Warning = new Color(1f, 0.55f, 0.40f);

        internal static ManualLogSource Log;
        static Plugin _instance;

        ItemDrop.ItemData _open;
        bool _casting;
        string _name = "";
        int _selected;
        Vector2 _scroll;
        GUIStyle _title, _heading, _text, _field, _message;
        float _scale;
        ConfigEntry<Vector2> _savedCenter;
        Vector2 _center; // pencerenin ortası, ekranın oranı olarak (0-1)
        bool _dragging, _rightDown;
        float _openedAt;
        string _notice;
        float _noticeUntil;

        void Awake()
        {
            Log = Logger;
            _instance = this;
            _savedCenter = Config.Bind("Window", "Position", new Vector2(0.5f, 0.5f), "Window centre (0-1). Saved automatically when you drag the window.");
            _center = _savedCenter.Value;
            new Harmony(Info.Metadata.GUID).PatchAll();
        }

        void Open(ItemDrop.ItemData item)
        {
            _open = item;
            _notice = null;
            _dragging = _rightDown = false;
            _openedAt = Time.unscaledTime;
            var mark = Mark.Load(Data(item, MarkKey));
            _name = mark == null ? "" : mark.Name;
            // 1.0.0'da işaretlenen tabletler de parlayan ikonu alsın.
            foreach (var t in Tablets(Player.m_localPlayer)) t.m_variant = Data(t, MarkKey) == null ? 0 : 1;
            InventoryGui.instance.Hide();
        }

        static List<ItemDrop.ItemData> Tablets(Player p) { return p.GetInventory().GetAllItems().Where(i => Items.Is(i, Items.Tablet)).ToList(); }

        static string Data(ItemDrop.ItemData item, string key)
        {
            string value;
            return item.m_customData.TryGetValue(key, out value) ? value : null;
        }

        internal static void Notice(string text)
        {
            _instance._notice = Localization.instance.Localize(text);
            _instance._noticeUntil = Time.time + 4f;
        }

        internal static void SetMark(ItemDrop.ItemData tablet, Mark mark)
        {
            tablet.m_customData[MarkKey] = mark.Save();
            tablet.m_variant = 1;
        }

        // Önce güç sözleri söylenir, büyü kısa bir süre sonra gerçekleşir.
        internal static void Cast(Player p, string words, Action spell)
        {
            if (!_instance._casting) _instance.StartCoroutine(_instance.CastRoutine(p, words, spell));
        }

        IEnumerator CastRoutine(Player p, string words, Action spell)
        {
            _casting = true;
            PlayCastAnimation(p);
            Chat.instance.SetNpcText(p.gameObject, Vector3.up * 2.2f, 20f, Spells.CastSeconds + 1f, "", words, false);
            yield return new WaitForSeconds(Spells.CastSeconds);
            _casting = false;
            if (p != null && !p.IsDead() && !p.IsTeleporting()) spell();
        }

        // Kalkan asasının hazır büyü hareketi; saldırı başlatılmadığı için asanın etkisi oluşmaz.
        static void PlayCastAnimation(Player p)
        {
            var staff = ObjectDB.instance.GetItemPrefab("StaffShield");
            if (staff == null) { Log.LogWarning("StaffShield not found, casting without animation."); return; }
            var attack = staff.GetComponent<ItemDrop>().m_itemData.m_shared.m_attack;
            bool numbered = attack.m_attackChainLevels > 1 || attack.m_attackRandomAnimations >= 2;
            string trigger = attack.m_attackAnimation + (numbered ? "0" : "");
            Log.LogInfo("Cast animation: " + trigger);
            p.GetZAnim().SetTrigger(trigger);
        }

        // Büyük taş portalın sesi hem kalkışta hem varışta çalar.
        internal static void PlayTravel(Player p) { _instance.StartCoroutine(TravelRoutine(p)); }

        static IEnumerator TravelRoutine(Player p)
        {
            PlayPortalSound(p);
            yield return new WaitWhile(() => p != null && p.IsTeleporting());
            if (p != null) PlayPortalSound(p);
        }

        static void PlayPortalSound(Player p)
        {
            var portal = ZNetScene.instance.GetPrefab("portal_stone");
            if (portal == null) { Log.LogWarning("portal_stone not found, no travel sound."); return; }
            portal.GetComponent<TeleportWorld>().m_connected.Create(p.transform.position, p.transform.rotation);
        }

        void Update()
        {
            var p = Player.m_localPlayer;
            if (_open != null && (p == null || p.IsDead() || p.IsTeleporting() || !p.GetInventory().ContainsItem(_open))) _open = null;
        }

        void OnGUI()
        {
            if (_open == null || Player.m_localPlayer == null) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { _open = null; Event.current.Use(); return; }
            if (RightClicked()) { _open = null; return; }
            bool book = Items.Is(_open, Items.Book);
            float scale = Screen.height / 1080f * (book ? BookScale : TabletScale);
            if (scale != _scale) CreateStyles(scale);

            var image = Art.Texture(book ? "book_open" : "panel_stone");
            var size = new Vector2(image.width, image.height) * scale;
            var corner = new Vector2(
                Mathf.Round(Mathf.Clamp(_center.x * Screen.width - size.x / 2, 0, Screen.width - size.x)),
                Mathf.Round(Mathf.Clamp(_center.y * Screen.height - size.y / 2, 0, Screen.height - size.y)));
            GUI.matrix = Matrix4x4.Translate(corner);
            var area = new Rect(0, 0, size.x, size.y);
            GUI.DrawTexture(area, image);
            if (book) DrawBook(Player.m_localPlayer, _open); else DrawTablet(Player.m_localPlayer, _open);
            if (_notice != null && Time.time < _noticeUntil) DrawNotice(size, corner);
            Drag(area, corner + size / 2);
        }

        // Bırakınca kapanır: basınca kapansaydı karakter kalkan kaldırırdı. Kitabı açan sağ tık sayılmaz.
        bool RightClicked()
        {
            var e = Event.current;
            if (!e.isMouse || e.button != 1) return false;
            bool closed = e.type == EventType.MouseUp && _rightDown;
            if (e.type == EventType.MouseDown) _rightDown = Time.unscaledTime - _openedAt > 0.2f;
            e.Use(); // sağ tık düğmelere basmasın
            return closed;
        }

        void DrawNotice(Vector2 size, Vector2 corner)
        {
            float height = 44f * Screen.height / 1080f;
            bool below = corner.y + size.y + height <= Screen.height;
            var r = new Rect(0, below ? size.y : -height, size.x, height);
            GUI.color = new Color(0.08f, 0.05f, 0.03f, 0.92f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            Write(r, _notice, _message, Warning, TextAnchor.MiddleCenter);
        }

        // Yazı ve düğmelerden sonra çağrılır; onların kullandığı tıklamalar buraya gelmez.
        void Drag(Rect area, Vector2 shownCenter)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            {
                _dragging = true;
                _center = new Vector2(shownCenter.x / Screen.width, shownCenter.y / Screen.height);
                e.Use();
            }
            else if (_dragging && e.type == EventType.MouseDrag)
            {
                _center += new Vector2(e.delta.x / Screen.width, e.delta.y / Screen.height);
                e.Use();
            }
            else if (_dragging && e.rawType == EventType.MouseUp)
            {
                _dragging = false;
                _savedCenter.Value = _center;
            }
        }

        // Ölçek matrisle değil burada uygulanır: küçük pencerede yazılar bulanıklaşmasın.
        Rect R(float x, float y, float width, float height) { return new Rect(x * _scale, y * _scale, width * _scale, height * _scale); }

        void CreateStyles(float scale)
        {
            _scale = scale;
            // Oyunun kendi fontları
            Font norse = Resources.Load<Font>("fonts/norse/norsebold"), serif = Resources.Load<Font>("fonts/averia_serif_libre/averiaseriflibre-regular"),
                bold = Resources.Load<Font>("fonts/averia_serif_libre/averiaseriflibre-bold");
            if (norse == null || serif == null || bold == null) Log.LogWarning("Game fonts not found, using the default font.");
            _title = new GUIStyle { font = norse, fontSize = Mathf.RoundToInt(52 * scale), richText = false };
            _heading = new GUIStyle { font = bold, fontSize = Mathf.RoundToInt(29 * scale), richText = false, clipping = TextClipping.Clip };
            _text = new GUIStyle(_heading) { font = serif, fontSize = Mathf.RoundToInt(26 * scale) };
            _message = new GUIStyle { font = bold, fontSize = Mathf.RoundToInt(18f * Screen.height / 1080f), richText = false, wordWrap = true };
            _field = new GUIStyle(GUI.skin.textField) { font = serif, fontSize = Mathf.RoundToInt(26 * scale), alignment = TextAnchor.MiddleLeft };
        }

        static void Write(Rect r, string text, GUIStyle style, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            style.normal.textColor = color;
            style.alignment = align;
            GUI.Label(r, text, style);
        }

        // Çerçevesiz, üzerine gelince renk değiştiren yazı.
        static bool Link(Rect r, string text, GUIStyle style, Color color, Color hover, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Write(r, text, style, r.Contains(Event.current.mousePosition) ? hover : color, align);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawTablet(Player p, ItemDrop.ItemData tablet)
        {
            var mark = Mark.Load(Data(tablet, MarkKey));
            Write(R(150, 44, 440, 46), Items.Tablet, _title, Chalk, TextAnchor.MiddleCenter);
            Write(R(160, 96, 430, 30), mark == null ? "No place is marked on this stone yet." : "Marked place: " + mark.Name, _text, Chalk);
            _name = GUI.TextField(R(160, 134, 420, 38), _name, 30, _field);
            if (Link(R(160, 184, 420, 34), "Mark  -  " + Spells.MarkWords, _heading, Glow, Color.white)
                && Spells.CastMark(p, tablet, _name.Trim() == "" ? "Unnamed place" : _name.Trim())) _open = null;
            Write(R(160, 218, 420, 28), CostLine(p, Spells.MarkCost), _text, Spells.MarkCost.Enough(p) ? Chalk * 0.8f : Warning);
            if (Link(R(160, 262, 420, 32), "Close", _text, Chalk, Glow, TextAnchor.MiddleRight)) _open = null;
        }

        void DrawBook(Player p, ItemDrop.ItemData book)
        {
            var marks = Mark.LoadAll(Data(book, MarksKey));
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, marks.Count - 1));

            // Sol sayfa: içindekiler
            Write(R(80, 64, 450, 50), Items.Book, _title, Ink, TextAnchor.MiddleCenter);
            for (int i = 0; i < marks.Count; i++)
            {
                var row = R(96, 146 + i * 30, 430, 30);
                if (Link(row, (i + 1) + ".  " + marks[i].Name, _text, i == _selected ? Red : Ink, Blue)) _selected = i;
            }
            Write(R(80, 634, 450, 28), marks.Count + " / " + Capacity, _text, Faded, TextAnchor.MiddleCenter);

            // Sağ sayfa: seçili yer ve büyüler
            if (marks.Count == 0)
            {
                Write(R(590, 90, 440, 50), "The pages are empty", _heading, Ink, TextAnchor.MiddleCenter);
                Write(R(590, 190, 440, 30), "First mark a Mark of Book,", _text, Faded, TextAnchor.MiddleCenter);
                Write(R(590, 220, 440, 30), "then add it to the book here.", _text, Faded, TextAnchor.MiddleCenter);
            }
            else
            {
                var mark = marks[_selected];
                Write(R(590, 90, 440, 50), mark.Name, _heading, Ink, TextAnchor.MiddleCenter);
                Write(R(590, 172, 440, 30), Where(p, mark), _text, Faded, TextAnchor.MiddleCenter);
                if (Spell(p, 224, "Teleport", Spells.TeleportWords, Spells.TeleportCost) && Spells.CastTeleport(p, mark)) _open = null;
                if (Spell(p, 296, "Portal", Spells.PortalWords, Spells.PortalCost) && Spells.CastPortal(p, mark)) _open = null;
                if (Link(R(620, 372, 400, 32), "Take tablet out", _text, Red, Blue)) TakeOut(p, book, marks, mark);
            }

            var tablets = Tablets(p).Where(t => Mark.Load(Data(t, MarkKey)) != null).ToList();
            Write(R(620, 432, 400, 32), "Your marked tablets", _heading, Ink);
            if (tablets.Count == 0) Write(R(620, 468, 400, 28), "None", _text, Faded);
            _scroll = GUI.BeginScrollView(R(620, 468, 410, 156), _scroll, R(0, 0, 385, tablets.Count * 30));
            for (int i = 0; i < tablets.Count; i++)
            {
                var mark = Mark.Load(Data(tablets[i], MarkKey));
                if (!Link(R(0, i * 30, 385, 30), "+  " + mark.Name, _text, Ink, Blue)) continue;
                if (marks.Count >= Capacity) Spells.Say(p, "The book is full.");
                else if (p.GetInventory().RemoveItem(tablets[i])) { marks.Add(mark); SaveMarks(book, marks); _selected = marks.Count - 1; }
            }
            GUI.EndScrollView();
            if (Link(R(900, 634, 130, 28), "Close", _text, Faded, Blue, TextAnchor.MiddleRight)) _open = null;
        }

        static string CostLine(Player p, Cost cost) { return cost + "   (you have " + cost.Owned(p) + ")"; }

        bool Spell(Player p, float y, string name, string words, Cost cost)
        {
            bool clicked = Link(R(620, y, 410, 36), name + "  -  " + words, _heading, Ink, Blue);
            Write(R(620, y + 35, 410, 32), CostLine(p, cost), _text, cost.Enough(p) ? Faded : Red);
            return clicked;
        }

        static string Where(Player p, Mark m)
        {
            if (m.World != ZNet.instance.GetWorldUID()) return "In another world";
            float distance = Vector3.Distance(p.transform.position, new Vector3(m.X, m.Y, m.Z));
            return Mathf.Abs(Mathf.RoundToInt(m.Z)) + (m.Z >= 0 ? " North, " : " South, ") + Mathf.Abs(Mathf.RoundToInt(m.X)) + (m.X >= 0 ? " East" : " West")
                + "   (" + Mathf.RoundToInt(distance) + " m)";
        }

        static void TakeOut(Player p, ItemDrop.ItemData book, List<Mark> marks, Mark mark)
        {
            var tablet = Items.NewTablet();
            SetMark(tablet, mark);
            if (!p.GetInventory().HaveEmptySlot() || !p.GetInventory().AddItem(tablet)) { Spells.Say(p, "No room in your inventory."); return; }
            marks.Remove(mark);
            SaveMarks(book, marks);
        }

        static void SaveMarks(ItemDrop.ItemData book, List<Mark> marks) { book.m_customData[MarksKey] = Mark.SaveAll(marks); }

        [HarmonyPatch(typeof(Humanoid), "UseItem")]
        static class OpenOnUse
        {
            static bool Prefix(Humanoid __instance, ItemDrop.ItemData item)
            {
                if (__instance != Player.m_localPlayer || !(Items.Is(item, Items.Book) || Items.Is(item, Items.Tablet))
                    || !__instance.GetInventory().ContainsItem(item)) return true;
                if (!_instance._casting) _instance.Open(item);
                return false;
            }
        }

        // Oyun, metin kutusu açık sanınca imleci serbest bırakır ve karakter tuşlarını keser.
        [HarmonyPatch(typeof(TextInput), "IsVisible")]
        static class BlockGameInput
        {
            static void Postfix(ref bool __result) { __result |= _instance._open != null; }
        }

        // BepInEx oyunu "modlu" işaretler, oyun da bunu hile sayıp başarımları kapatır. Yalnız bu sorguda işareti yok sayarız:
        // konsol hileleri, hileli dünya ve hileli eşya kontrolleri ile menüdeki "modlu" yazısı aynen kalır.
        [HarmonyPatch(typeof(Achievements), "IsCheatedAtAll")]
        static class KeepAchievements
        {
            static void Prefix(out bool __state) { __state = Game.isModded; Game.isModded = false; }
            static void Finalizer(bool __state) { Game.isModded = __state; }
        }
    }
}
