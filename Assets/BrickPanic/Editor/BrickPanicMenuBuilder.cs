using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BrickPanic.EditorTools
{
    /// <summary>
    /// Menu "Brick Panic/Build Menu Scene" (Wong, 2026-12-02): makes Scenes/BrickPanic_Menu.unity from a copy of
    /// BrickPanic_Main (same island, sky, light and brick effects) without the game systems and HUD, and adds the
    /// start screen UI (title, PLAY, QUIT, version line). It also adds the version line to the game HUD.
    /// Safe to run again: the menu scene is rebuilt, the game HUD only gets the version line once.
    /// </summary>
    public static class BrickPanicMenuBuilder
    {
        const string Main = "Assets/BrickPanic/Scenes/BrickPanic_Main.unity";
        const string MenuScene = "Assets/BrickPanic/Scenes/BrickPanic_Menu.unity";
        static BPTheme theme;

        [MenuItem("Brick Panic/Build Menu Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            theme = AssetDatabase.LoadAssetAtPath<BPTheme>("Assets/BrickPanic/Data/BP_UITheme.asset");

            AddVersionToGame();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene) != null) AssetDatabase.DeleteAsset(MenuScene);
            AssetDatabase.CopyAsset(Main, MenuScene);
            var scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);

            MapGenerator map = null;
            Transform cam = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                switch (root.name)
                {
                    case "Systems": case "PlayerBricks": case "People": case "HUD": case "Cube":
                        Object.DestroyImmediate(root);
                        continue;
                }
                if (root.GetComponent<Camera>() != null)
                {
                    cam = root.transform;
                    foreach (var fly in root.GetComponents<FlyCamera>()) Object.DestroyImmediate(fly);
                }
                var quake = root.GetComponent<Earthquake>();
                if (quake != null) Object.DestroyImmediate(quake);
                if (map == null) map = root.GetComponent<MapGenerator>();
            }

            // ---- UI
            var canvasGo = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root2 = (RectTransform)canvasGo.transform;

            var title = Txt(root2, "Title", true, 190f, theme.yellow, TextAlignmentOptions.Center);
            title.text = "BRICK PANIC";
            title.enableWordWrapping = false;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1700f, 230f));

            var sub = Txt(root2, "Tagline", false, 44f, theme.cream, TextAlignmentOptions.Center);
            sub.text = "Build it. Watch it fall. Build it again.";
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(1400f, 70f));

            var play = Btn(root2, "PlayButton", theme.orange, "PLAY", 64f, true);
            Place((RectTransform)play.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(380f, 130f));
            var quit = Btn(root2, "QuitButton", theme.red, "QUIT", 46f, false);
            Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(260f, 96f));

            Version(root2);

            var menu = canvasGo.AddComponent<BPMainMenu>();
            menu.title = title;
            menu.play = play;
            menu.quit = quit;
            menu.theme = theme;
            menu.map = map;
            menu.cameraRig = cam;
            menu.towerMaterial = AssetDatabase.LoadAssetAtPath<MaterialDef>("Assets/BrickPanic/Data/Materials/MAT_Plastic.asset");
            var big = AssetDatabase.LoadAssetAtPath<ShapeDef>("Assets/BrickPanic/Data/Shapes/SHP_brick-2x4.asset");
            menu.towerShapes = new[] { big };

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Brick Panic: menu scene built at " + MenuScene);
        }

        /// <summary>Version line in the bottom-right corner of the game HUD (bottom-left holds the tool panel).</summary>
        static void AddVersionToGame()
        {
            var scene = EditorSceneManager.OpenScene(Main, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "HUD") continue;
                var old = root.transform.Find("Version");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var t = Version((RectTransform)root.transform);
                Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(700f, 40f));
                t.alignment = TextAlignmentOptions.Bottom;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return;
            }
        }

        static TextMeshProUGUI Version(RectTransform parent)
        {
            var t = Txt(parent, "Version", false, 30f, new Color(theme.cream.r, theme.cream.g, theme.cream.b, 0.85f), TextAlignmentOptions.BottomLeft);
            Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(24f, 14f), new Vector2(700f, 40f));
            t.enableAutoSizing = false;
            t.raycastTarget = false;
            t.gameObject.AddComponent<BPVersionLabel>();
            return t;
        }

        // ---------------- helpers (same look as the HUD builder)

        static Button Btn(Transform parent, string name, Color color, string label, float fontSize, bool breathe)
        {
            var root = Img(parent, name, null, new Color(1f, 1f, 1f, 0f), false, true);
            var b = root.gameObject.AddComponent<Button>();
            var vis = Img(root.rectTransform, "Visual", theme.button, Color.white, true);
            Stretch(vis.rectTransform, Vector2.zero, Vector2.zero);
            b.targetGraphic = vis;
            var colors = b.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
            colors.selectedColor = color;
            colors.disabledColor = Color.Lerp(color, Color.gray, 0.7f);
            b.colors = colors;
            var t = Txt(vis.rectTransform, "Label", true, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, new Vector2(16f, 16f), new Vector2(-16f, -10f));
            t.text = label;
            var pb = root.gameObject.AddComponent<BPButton>();
            pb.visual = vis.rectTransform;
            pb.breathe = breathe;
            var shadow = vis.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(theme.ink.r, theme.ink.g, theme.ink.b, 0.8f);
            shadow.effectDistance = new Vector2(5f, -5f);
            return b;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static void Stretch(RectTransform r, Vector2 min, Vector2 max)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = min; r.offsetMax = max;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced, bool raycast = false)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sliced && sprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f; }
            return img;
        }

        /// <summary>title = Action Comics (upper case), else Super Chips; both with the dark outline (text over the 3D world).</summary>
        static TextMeshProUGUI Txt(Transform parent, string name, bool title, float size, Color color, TextAlignmentOptions align)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = title ? theme.title : theme.number;
            var m = title ? theme.titleOutline : theme.numberOutline;
            if (m != null) t.fontSharedMaterial = m;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.4f;
            t.fontSizeMax = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
