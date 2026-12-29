using UnityEngine;

namespace Runebook
{
    class Cost
    {
        readonly string _prefab;
        readonly int _amount;
        public Cost(string prefab, int amount) { _prefab = prefab; _amount = amount; }

        string ItemName { get { return ObjectDB.instance.GetItemPrefab(_prefab).GetComponent<ItemDrop>().m_itemData.m_shared.m_name; } }
        public override string ToString() { return _amount + " " + Localization.instance.Localize(ItemName); }
        public void Pay(Player p) { p.GetInventory().RemoveItem(ItemName, _amount); }

        public int Owned(Player p) { return p.GetInventory().CountItems(ItemName); }
        public bool Enough(Player p) { return Owned(p) >= _amount; }

        public bool Check(Player p)
        {
            if (Enough(p)) return true;
            Spells.Say(p, "Not enough materials: " + this);
            return false;
        }
    }

    static class Spells
    {
        // Büyü bedelleri: dengeyi değiştirmek için sadece burayı düzenle.
        public static readonly Cost MarkCost = new Cost("GreydwarfEye", 3);
        public static readonly Cost TeleportCost = new Cost("GreydwarfEye", 2);
        public static readonly Cost PortalCost = new Cost("SurtlingCore", 1);
        public const float PortalSeconds = 60f, CastSeconds = 1.5f;
        public const string MarkWords = "Kal Por Ylem", TeleportWords = "Kal Ort Por", PortalWords = "Vas Rel Por";

        public static void Say(Player p, string text)
        {
            p.Message(MessageHud.MessageType.Center, text);
            Plugin.Notice(text); // oyunun mesajı açık pencerenin arkasında kalıyor
        }

        public static bool CastMark(Player p, ItemDrop.ItemData tablet, string name)
        {
            if (!CanMark(p, tablet)) return false;
            Plugin.Cast(p, MarkWords, () =>
            {
                if (!CanMark(p, tablet)) return;
                MarkCost.Pay(p);
                var pos = p.transform.position;
                Plugin.SetMark(tablet, new Mark { World = ZNet.instance.GetWorldUID(), X = pos.x, Y = pos.y, Z = pos.z, Yaw = p.transform.eulerAngles.y, Name = name });
                Say(p, "Place marked: " + name);
            });
            return true;
        }

        static bool CanMark(Player p, ItemDrop.ItemData tablet)
        {
            if (!p.GetInventory().ContainsItem(tablet)) return false;
            if (p.InInterior()) { Say(p, "You can't mark a place inside a dungeon."); return false; }
            return MarkCost.Check(p);
        }

        public static bool CastTeleport(Player p, Mark m)
        {
            if (!Allowed(p, m) || !TeleportCost.Check(p)) return false;
            Plugin.Cast(p, TeleportWords, () =>
            {
                if (Allowed(p, m) && TeleportCost.Check(p) && Go(p, Position(m), Rotation(m))) TeleportCost.Pay(p);
            });
            return true;
        }

        public static bool CastPortal(Player p, Mark m)
        {
            if (!Allowed(p, m) || !PortalCost.Check(p)) return false;
            Plugin.Cast(p, PortalWords, () =>
            {
                if (!Allowed(p, m) || !PortalCost.Check(p)) return;
                PortalCost.Pay(p);
                Gate.Open(p, Position(m), Rotation(m));
            });
            return true;
        }

        static Vector3 Position(Mark m) { return new Vector3(m.X, m.Y, m.Z); }
        static Quaternion Rotation(Mark m) { return Quaternion.Euler(0, m.Yaw, 0); }

        static bool Allowed(Player p, Mark m)
        {
            if (m.World == ZNet.instance.GetWorldUID()) return CanTeleport(p);
            Say(p, "This mark belongs to another world.");
            return false;
        }

        // TeleportWorld.Teleport ile aynı kurallar.
        static bool CanTeleport(Player p)
        {
            var zone = ZoneSystem.instance;
            float bosses;
            if (zone.GetGlobalKey(GlobalKeys.NoPortals)) { Say(p, "$msg_blocked"); return false; }
            if (zone.GetGlobalKey(GlobalKeys.NoBossPortals)
                && (RandEventSystem.instance.GetBossEvent() != null || (zone.GetGlobalKey(GlobalKeys.activeBosses, out bosses) && bosses > 0)))
            { Say(p, "$msg_blockedbyboss"); return false; }
            if (!p.IsTeleportable(false)) { Say(p, "$msg_noteleport"); return false; }
            return true;
        }

        public static bool Go(Player p, Vector3 pos, Quaternion rot)
        {
            if (!CanTeleport(p)) return false;
            if (p.TeleportTo(pos, rot, true)) { Plugin.PlayTravel(p); return true; }
            Say(p, "You can't teleport yet, wait a moment.");
            return false;
        }
    }

    // shortcut: kapı yalnızca açan oyuncuda var, çok oyunculuda başkaları da geçecekse ZNetView'li prefab yap.
    class Gate : MonoBehaviour
    {
        const float EnterRadius = 1.2f, ArmRadius = 2f;

        Vector3 _exit;
        Quaternion _exitRot;
        Gate _other;
        bool _armed; // oyuncu kapıdan uzaklaşmadan tetiklenmez, yoksa iki kapı arasında gidip gelir

        public static void Open(Player p, Vector3 target, Quaternion targetRot)
        {
            Vector3 here = p.transform.position;
            Quaternion facing = Quaternion.Euler(0, p.transform.eulerAngles.y, 0);
            var a = Create(here + facing * Vector3.forward * 2.5f, facing, target, targetRot);
            var b = Create(target, targetRot, here, facing);
            a._other = b;
            b._other = a;
        }

        static Gate Create(Vector3 pos, Quaternion rot, Vector3 exit, Quaternion exitRot)
        {
            var go = new GameObject("RunebookGate");
            go.transform.position = pos;
            go.transform.rotation = rot;
            var gate = go.AddComponent<Gate>();
            gate._exit = exit;
            gate._exitRot = exitRot;

            AddVanillaEffect(go);
            Destroy(go, Spells.PortalSeconds);
            return gate;
        }

        static void AddVanillaEffect(GameObject go)
        {
            var prefab = ZNetScene.instance.GetPrefab("portal_wood");
            var portal = prefab == null ? null : prefab.GetComponent<TeleportWorld>();
            if (portal == null || portal.m_target_found == null) { Plugin.Log.LogWarning("Portal effect not found, the gate will be invisible."); return; }
            var source = portal.m_target_found.transform;

            var root = new GameObject("Effect");
            root.SetActive(false); // Awake'ler ayıklamadan sonra çalışsın
            root.transform.SetParent(go.transform, false);
            var fx = Instantiate(source.gameObject, root.transform);
            fx.transform.localPosition = prefab.transform.InverseTransformPoint(source.position);
            fx.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * source.rotation;
            foreach (var t in fx.GetComponentsInChildren<TeleportWorldTrigger>(true)) DestroyImmediate(t);
            foreach (var c in fx.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            fx.SetActive(true);
            root.SetActive(true);
            fx.GetComponent<EffectFade>().SetActive(true);
        }

        void Update()
        {
            var p = Player.m_localPlayer;
            if (p == null || p.IsDead() || p.IsTeleporting()) return;
            float distance = Vector3.Distance(p.transform.position, transform.position);
            if (distance > ArmRadius) _armed = true;
            if (!_armed || distance > EnterRadius) return;
            _armed = false;
            if (Spells.Go(p, _exit, _exitRot) && _other != null) _other._armed = false;
        }
    }
}
