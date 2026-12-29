using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Runebook
{
    static class Items
    {
        public const string Book = "Runebook", Tablet = "Mark of Book";
        const string BookPrefab = "Runebook", TabletPrefab = "MarkOfBook";

        static GameObject _holder, _book, _tablet;

        public static bool Is(ItemDrop.ItemData item, string name) { return item != null && item.m_shared.m_name == name; }

        public static ItemDrop.ItemData NewTablet()
        {
            var item = _tablet.GetComponent<ItemDrop>().m_itemData.Clone();
            item.m_dropPrefab = _tablet;
            item.m_stack = 1;
            item.m_variant = 1; // işaretli tablet ikonu
            return item;
        }

        static void CreatePrefabs(GameObject stone)
        {
            // Kapalı bir nesnenin altında kopyalanınca Awake çalışmaz, yani prefab dünyaya kaydolmaz.
            _holder = new GameObject("RunebookPrefabs");
            _holder.SetActive(false);
            Object.DontDestroyOnLoad(_holder);

            _book = Create(stone, BookPrefab, Book, "A book that keeps places marked with runes. Right-click to open.", 1f, "icon_book");
            var board = Art.Slab(Art.Rectangle(0.32f, 0.40f), 0.016f, 0.98f);
            Part(_book, board, "tex_leather", Vector3.zero);
            Part(_book, Art.Slab(Art.Rectangle(0.29f, 0.37f), 0.065f, 1f), "tex_pages", new Vector3(0.005f, 0.014f, 0));
            Part(_book, board, "tex_cover", new Vector3(0, 0.077f, 0));
            Part(_book, Art.Slab(Art.Rectangle(0.022f, 0.40f), 0.095f, 0.8f), "tex_leather", new Vector3(-0.16f, 0, 0));

            _tablet = Create(stone, TabletPrefab, Tablet, "A small rune stone. Mark a place on it, then add it to a Runebook. Right-click to mark.", 0.3f, "icon_tablet", "icon_tablet_lit");
            var radii = new[] { 1f, 0.95f, 1.02f, 0.93f, 0.99f, 1.04f, 0.94f, 1f, 0.92f, 1.03f, 0.97f, 0.94f };
            var outline = radii.Select((r, i) => new Vector2(Mathf.Cos(i * Mathf.PI / 6) * 0.105f, Mathf.Sin(i * Mathf.PI / 6) * 0.12f) * r).ToArray();
            Part(_tablet, Art.Slab(outline, 0.045f, 0.85f), "tex_stone", Vector3.zero);
        }

        static GameObject Create(GameObject source, string prefab, string name, string description, float weight, params string[] icons)
        {
            var go = Object.Instantiate(source, _holder.transform);
            go.name = prefab;
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var item = go.GetComponent<ItemDrop>().m_itemData;
            item.m_dropPrefab = go;
            var s = item.m_shared;
            s.m_name = name;
            s.m_description = description;
            s.m_icons = icons.Select(i => Art.Sprite(i)).ToArray();
            s.m_itemType = ItemDrop.ItemData.ItemType.Material;
            s.m_maxStackSize = 1;
            s.m_maxQuality = 1;
            s.m_weight = weight;
            s.m_value = 0;
            s.m_teleportable = true;
            return go;
        }

        static void Part(GameObject parent, Mesh mesh, string texture, Vector3 pos)
        {
            var source = parent.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            var part = new GameObject(texture) { layer = parent.layer };
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(source) { mainTexture = Art.Texture(texture), color = Color.white };
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", null); // taşın kabartması kitapta görünmesin
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void AddRecipe(ObjectDB db, GameObject result, CraftingStation station, params object[] needs)
        {
            var recipe = ScriptableObject.CreateInstance<Recipe>();
            recipe.name = "Recipe_" + result.name;
            recipe.m_item = result.GetComponent<ItemDrop>();
            recipe.m_amount = 1;
            recipe.m_enabled = true;
            recipe.m_craftingStation = station;
            recipe.m_minStationLevel = 1;
            recipe.m_resources = Enumerable.Range(0, needs.Length / 2).Select(i => new Piece.Requirement
            {
                m_resItem = db.m_items.First(g => g.name == (string)needs[i * 2]).GetComponent<ItemDrop>(),
                m_amount = (int)needs[i * 2 + 1],
                m_amountPerLevel = 0
            }).ToArray();
            db.m_recipes.Add(recipe);
        }

        // Hem ana menüdeki hem oyundaki eşya veritabanı buradan geçer; menüde de kayıt şart, yoksa eşya kayıttan yüklenmez.
        [HarmonyPatch(typeof(ObjectDB), "UpdateRegisters")]
        static class RegisterItems
        {
            static void Prefix(ObjectDB __instance)
            {
                var stone = __instance.m_items.FirstOrDefault(g => g != null && g.name == "Stone");
                if (stone == null) return;
                if (_book == null) CreatePrefabs(stone);
                if (!__instance.m_items.Contains(_book)) { __instance.m_items.Add(_book); __instance.m_items.Add(_tablet); }
                if (__instance.m_recipes.Any(r => r != null && r.name == "Recipe_" + BookPrefab)) return;

                var station = __instance.m_recipes.Where(r => r != null && r.m_craftingStation != null)
                    .Select(r => r.m_craftingStation).FirstOrDefault(c => c.name == "piece_workbench");
                if (station == null) { Plugin.Log.LogError("Workbench not found, recipes not added."); return; }
                AddRecipe(__instance, _book, station, "LeatherScraps", 6, "Wood", 5, "SurtlingCore", 1);
                AddRecipe(__instance, _tablet, station, "Stone", 2, "GreydwarfEye", 1);
                Plugin.Log.LogInfo("Items and recipes added.");
            }
        }

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        static class RegisterPrefabs
        {
            static void Prefix(ZNetScene __instance)
            {
                if (_book == null) { Plugin.Log.LogError("Items not ready, could not register them in the world."); return; }
                if (__instance.m_prefabs.Contains(_book)) return;
                __instance.m_prefabs.Add(_book);
                __instance.m_prefabs.Add(_tablet);
            }
        }
    }
}
