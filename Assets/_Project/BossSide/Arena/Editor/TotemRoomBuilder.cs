using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Hollow.BossSide.Arena.EditorTools
{
    /// <summary>
    /// Tools > Hollow Warden > Build Totem Room
    /// Opens the end of the exit tunnel into a tall room with a floating platform that only a
    /// double jump reaches, and puts the upgrade totem on it. Works on the arena already in the
    /// scene (your hand edits stay); running it again replaces the previous "Totem Room".
    /// Also keeps the left gate shut after a kill and widens the camera limits.
    ///
    /// Layout (world units, floor at y = 0), right of the exit tunnel (x 46..58):
    ///   totem room   x 58..86   height 18
    ///   platform     x 70..78   top at 7 (one jump rises about 4.7, a double jump about 9)
    /// </summary>
    public static class TotemRoomBuilder
    {
        const string ArtPath = "Assets/_Project/BossSide/Arena/Art/";
        const string MenuArtPath = "Assets/_Project/PlayerSide/GameFlow/MenuArt.asset";
        // The totem's script lives on the player side (it uses the menus), so it is added by name.
        const string TotemScript = "Hollow.PlayerSide.GameFlow.UpgradeTotem, Game.PlayerSide";

        const float RoomLeft = 58f, RoomRight = 86f, RoomTop = 18f, RightWallEnd = 94f;
        const float PlatformLeft = 70f, PlatformRight = 78f, PlatformTop = 7f;
        const float TotemX = 75f;
        const float TotemHeight = 3.6f;

        static readonly Color SolidColour = new Color(0.02f, 0.02f, 0.035f);
        static int groundLayer;

        [MenuItem("Tools/Hollow Warden/Build Totem Room")]
        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            var arena = GameObject.Find("Arena");
            if (arena == null) { Debug.LogError("No 'Arena' object in the open scene. Open the Arena scene first."); return; }
            if (!EditorUtility.DisplayDialog("Build Totem Room",
                    $"Add the totem room to '{scene.name}'?\n\nThe exit tunnel's end wall is opened, the camera limits are widened " +
                    "and the left gate stays shut after a kill. An existing 'Totem Room' is replaced.",
                    "Build", "Cancel"))
                return;

            groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) { Debug.LogError("No 'Ground' layer."); return; }
            if (System.Type.GetType(TotemScript) == null)
            {
                Debug.LogError("UpgradeTotem script not found. Wait for Unity to finish compiling, then run this again.");
                return;
            }

            var old = arena.transform.Find("Totem Room");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            OpenTunnelEnd(arena.transform);

            var room = new GameObject("Totem Room").transform;
            room.SetParent(arena.transform, false);
            Undo.RegisterCreatedObjectUndo(room.gameObject, "Build Totem Room");

            BuildWalls(room);
            BuildBackground(room);
            BuildDecor(room);
            BuildPlatform(room);
            BuildTotem(room);
            WidenCameraBounds(arena.transform);
            KeepLeftGateShut();

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = room.gameObject;
            Debug.Log("Totem room built. Beat the boss, go right through the open gate and double jump to the totem.");
        }

        // ---------- Opening the exit tunnel ----------

        static void OpenTunnelEnd(Transform arena)
        {
            // The tunnel ceiling used to run on to x 64; now it stops where the room starts.
            Reshape(arena.Find("Solids/Exit Ceiling"), 46f, 6f, RoomLeft, 30f);
            Reshape(arena.Find("Solids/Ground"), -40f, -10f, RightWallEnd, 0f);
            Hide(arena.Find("Solids/Far Right Wall"));

            // The rock that capped the tunnel's end.
            var edges = arena.Find("Edges");
            if (edges != null)
                foreach (Transform t in edges)
                    if (t.name == "bone_deep_0010_Layer-134" && t.position.x > 50f) Hide(t);
        }

        static void Reshape(Transform t, float x0, float y0, float x1, float y1)
        {
            if (t == null) { Debug.LogWarning("TotemRoomBuilder: a solid is missing, the room may be blocked."); return; }
            Undo.RecordObject(t, "Reshape solid");
            t.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
            var size = new Vector2(x1 - x0, y1 - y0);
            if (t.TryGetComponent(out BoxCollider2D box)) { Undo.RecordObject(box, "Reshape solid"); box.size = size; box.offset = Vector2.zero; }
            if (t.TryGetComponent(out SpriteRenderer sr)) { Undo.RecordObject(sr, "Reshape solid"); sr.size = size; }
        }

        static void Hide(Transform t)
        {
            if (t == null) return;
            Undo.RecordObject(t.gameObject, "Open tunnel end");
            t.gameObject.SetActive(false);
        }

        // ---------- The room ----------

        static void BuildWalls(Transform room)
        {
            var solids = Group(room, "Solids");
            Solid(solids, "Room Ceiling", RoomLeft, RoomTop, RightWallEnd, 30f);
            Solid(solids, "Room Right Wall", RoomRight, 0f, RightWallEnd, RoomTop);

            var edges = Group(room, "Edges");
            bool flip = false;
            for (float x = 62.6f; x <= RoomRight; x += 7.2f, flip = !flip)
                PlaceTop(edges, "bone_deep_0000_Layer-124", x, 0.35f, "Midground", 12, 1f, flip);

            int i = 0;
            for (float x = 61.5f; x <= RoomRight; x += 7f, i++)
                PlaceTop(edges, i % 2 == 0 ? "bone_deep_0002_Layer-126" : "bone_deep_0001_Layer-125", x, 18.6f, "Midground", 12, 1f, i % 3 == 1);

            // Wall faces: above the tunnel opening and down the far wall.
            Place(edges, "bone_deep_0008_Layer-132", RoomLeft + 0.4f, 9.8f, "Midground", 11);
            Place(edges, "bone_deep_0008_Layer-132", RoomLeft + 0.4f, 15.6f, "Midground", 11, 1f, true);
            Place(edges, "bone_deep_0008_Layer-132", RoomRight - 0.4f, 3.4f, "Midground", 11, 1f, true);
            Place(edges, "bone_deep_0008_Layer-132", RoomRight - 0.4f, 9.8f, "Midground", 11);
            Place(edges, "bone_deep_0008_Layer-132", RoomRight - 0.4f, 15.6f, "Midground", 11, 1f, true);
        }

        static void BuildBackground(Transform room)
        {
            var bg = Group(room, "Background");
            var fill = Place(bg, "deepnest_black_solid", 76f, 10f, "Background", -100);
            fill.drawMode = SpriteDrawMode.Sliced;
            fill.size = new Vector2(44f, 44f);
            fill.color = new Color(0.09f, 0.1f, 0.15f);

            var far = Parallax(bg, "Far (0.3)", 0.3f);
            Place(far, "deep_spider_back", 71f, 11f, "Background", -62, 1.4f, true, new Color(0.32f, 0.36f, 0.5f));
            Color midTint = new Color(0.45f, 0.5f, 0.62f);
            PlaceBottom(far, "deepnest_cornifer_mound", 63f, -0.2f, "Background", -40, 1f, true, midTint);
            PlaceBottom(far, "deepnest_Mid_eggs_BGs", 82f, 0f, "Background", -42, 1f, false, midTint);

            // A shaft of pale light falling on the totem.
            Place(bg, "deepnest_spider_pieces_0047_a", TotemX, 12f, "Background", -58, 1f, false, new Color(0.6f, 0.65f, 0.8f, 0.3f));
        }

        static void BuildDecor(Transform room)
        {
            var decor = Group(room, "Decor");
            // The platform hangs from the ceiling by two strands of web.
            Color web = new Color(0.85f, 0.9f, 1f, 0.75f);
            PlaceTop(decor, "cut_webs_0000_1", PlatformLeft + 1.2f, 18.5f, "Midground", 2, 1.22f, false, web);
            PlaceTop(decor, "cut_webs_0000_1", PlatformRight - 1.2f, 18.5f, "Midground", 2, 1.22f, true, web);
            PlaceTop(decor, "deep_nest_webs_0000_Layer-1", RoomRight - 3.3f, 18.3f, "Midground", 3, 1f, true, web);

            Mushroom(decor, 63.5f, false);
            Mushroom(decor, 82.5f, true);
        }

        static void Mushroom(Transform parent, float x, bool flip)
        {
            var m = PlaceBottom(parent, "mush_set_010000", x, 0f, "Midground", 2, 1f, flip);
            PointLight(m.transform, "Glow", 3.5f, 0.7f, new Color(0.75f, 0.85f, 1f));
        }

        static void BuildPlatform(Transform room)
        {
            var go = new GameObject("Totem Platform");
            go.transform.SetParent(room, false);
            go.layer = groundLayer;
            const float bottom = PlatformTop - 1.6f;
            go.transform.position = new Vector3((PlatformLeft + PlatformRight) * 0.5f, (bottom + PlatformTop) * 0.5f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(PlatformRight - PlatformLeft, PlatformTop - bottom);

            var core = go.AddComponent<SpriteRenderer>();
            core.sprite = Load("deepnest_black_solid");
            core.drawMode = SpriteDrawMode.Sliced;
            core.size = new Vector2(PlatformRight - PlatformLeft - 0.6f, PlatformTop - bottom - 0.3f);
            core.color = SolidColour;
            core.sortingLayerName = "Midground";
            core.sortingOrder = 10;

            // The same dripping ledge as the floor, its top being the surface.
            PlaceTop(go.transform, "bone_deep_0000_Layer-124", (PlatformLeft + PlatformRight) * 0.5f, PlatformTop + 0.35f, "Midground", 12, 1.05f);
        }

        // ---------- The totem ----------

        static void BuildTotem(Transform room)
        {
            var totemSprite = LoadWhole("core_extras_0009_wp");
            var go = new GameObject("Totem");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(TotemX, PlatformTop, 0f);   // its base: the bubble and the reach are measured from here

            float height = TotemHeight;
            if (totemSprite != null)
            {
                var visual = new GameObject("Visual");
                visual.transform.SetParent(go.transform, false);
                float scale = TotemHeight / totemSprite.bounds.size.y;
                visual.transform.localScale = new Vector3(scale, scale, 1f);
                // Sunk a little into the ledge, which is drawn in front of it.
                float pivotToBottom = (totemSprite.pivot.y / totemSprite.pixelsPerUnit) * scale;
                visual.transform.position = new Vector3(TotemX, PlatformTop - 0.15f + pivotToBottom, 0f);
                var sr = visual.AddComponent<SpriteRenderer>();
                sr.sprite = totemSprite;
                sr.sortingLayerName = "Midground";
                sr.sortingOrder = 9;
            }

            PointLight(go.transform, "Totem Light", 6f, 0.9f, new Color(0.8f, 0.86f, 1f));
            go.transform.Find("Totem Light").localPosition = new Vector3(0f, height * 0.6f, 0f);

            var totem = Undo.AddComponent(go, System.Type.GetType(TotemScript));
            var so = new SerializedObject(totem);
            so.FindProperty("art").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScriptableObject>(MenuArtPath);
            so.FindProperty("maskIcon").objectReferenceValue = LoadWhole("HP_UI_040004");
            var nails = so.FindProperty("nailIcons");
            string[] nailArt =
            {
                "nail_upgrade_0002_sharpened_nail", "nail_upgrade_0001_channel-nail",
                "nail_upgrade_03_coil_nail", "nail_upgrade_0000_pure-nail",
            };
            nails.arraySize = nailArt.Length;
            for (int i = 0; i < nailArt.Length; i++)
                nails.GetArrayElementAtIndex(i).objectReferenceValue = LoadWhole(nailArt[i]);
            so.FindProperty("bubbleHeight").floatValue = height + 0.6f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The whole picture as one sprite. Pictures imported as Sprite Mode: Multiple and cut
        /// into several pieces are switched to Single first.
        /// </summary>
        static Sprite LoadWhole(string art)
        {
            string path = ArtPath + art + ".png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            if (sprites.Length == 1) return sprites[0];

            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"Picture not found: {path}");
                return null;
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ---------- Gates and camera ----------

        static void KeepLeftGateShut()
        {
            var gates = Object.FindObjectsByType<ArenaGate>();
            if (gates.Length == 0) { Debug.LogWarning("No ArenaGate found."); return; }
            float leftX = gates.Min(g => g.transform.position.x);
            foreach (var gate in gates)
            {
                var so = new SerializedObject(gate);
                so.FindProperty("openWhenBossDies").boolValue = gate.transform.position.x > leftX + 0.01f;
                so.ApplyModifiedProperties();
            }
        }

        static void WidenCameraBounds(Transform arena)
        {
            var t = arena.Find("Camera Bounds");
            if (t == null || !t.TryGetComponent(out PolygonCollider2D poly))
            {
                Debug.LogWarning("No 'Camera Bounds' found: the camera won't follow into the totem room.");
                return;
            }
            Undo.RecordObject(poly, "Widen camera bounds");
            // Every part must stay taller than the view (15 units) and the room wider than it (about 27).
            poly.pathCount = 1;
            poly.SetPath(0, new[]
            {
                new Vector2(-32f, -3f), new Vector2(RoomRight, -3f), new Vector2(RoomRight, 20f), new Vector2(RoomLeft, 20f),
                new Vector2(RoomLeft, 14f), new Vector2(46f, 14f), new Vector2(46f, 20f), new Vector2(0f, 20f),
                new Vector2(0f, 14f), new Vector2(-32f, 14f),
            });
        }

        // ---------- Helpers (same look as the arena builder) ----------

        static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Transform Parallax(Transform parent, string name, float factor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<ParallaxLayer>().Setup(factor, new Vector2(72f, 9f));
            return go.transform;
        }

        static void Solid(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = groundLayer;
            go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, y1 - y0);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Load("deepnest_black_solid");
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(x1 - x0, y1 - y0);
            sr.color = SolidColour;
            sr.sortingLayerName = "Midground";
            sr.sortingOrder = 10;
        }

        static void PointLight(Transform parent, string name, float radius, float intensity, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.pointLightOuterRadius = radius;
            l.pointLightInnerRadius = radius * 0.1f;
            l.intensity = intensity;
            l.color = colour;

            var so = new SerializedObject(l);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop == null) return;
            var layers = SortingLayer.layers;
            prop.arraySize = layers.Length;
            for (int i = 0; i < layers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = layers[i].id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Sprite Load(string art)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + art + ".png");
            if (s == null) Debug.LogWarning($"Sprite not found: {ArtPath}{art}.png");
            return s;
        }

        static SpriteRenderer Place(Transform parent, string art, float x, float y, string sortingLayer, int order,
                                    float scale = 1f, bool flipX = false, Color? tint = null)
        {
            var go = new GameObject(art);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, 0f);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Load(art);
            sr.flipX = flipX;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            if (tint.HasValue) sr.color = tint.Value;
            return sr;
        }

        static float Height(string art, float scale)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + art + ".png");
            return s != null ? s.bounds.size.y * scale : 0f;
        }

        static SpriteRenderer PlaceTop(Transform parent, string art, float x, float topY, string sortingLayer, int order,
                                       float scale = 1f, bool flipX = false, Color? tint = null)
            => Place(parent, art, x, topY - Height(art, scale) * 0.5f, sortingLayer, order, scale, flipX, tint);

        static SpriteRenderer PlaceBottom(Transform parent, string art, float x, float bottomY, string sortingLayer, int order,
                                          float scale = 1f, bool flipX = false, Color? tint = null)
            => Place(parent, art, x, bottomY + Height(art, scale) * 0.5f, sortingLayer, order, scale, flipX, tint);
    }
}
