using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WindPet.UI;

namespace WindPet.EditorTools
{
    /// <summary>
    /// Menu "Wind Pet/Build Menu Scene" (Wong, 2026-12-02): makes Scenes/VirtualPet_Menu.unity from a copy of the
    /// VirtualPet scene (same lab, light and pet look) without the game systems, the status UI and every game
    /// script, then adds the start screen (title, PLAY, QUIT, version line). It also adds the version line to the
    /// game's StatusCanvas. Safe to run again.
    /// </summary>
    public static class WindPetMenuBuilder
    {
        const string Game = "Assets/VirtualPet/Scenes/VirtualPet.unity";
        const string MenuScene = "Assets/VirtualPet/Scenes/VirtualPet_Menu.unity";
        const string ButtonSprite = "Assets/BrickPanic/Art/UI/Button9.png";   // shared chunky button (also Poker TD / Brick Panic)
        const string BubbleSprite = "Assets/VirtualPet/UI/Shapes/SoftCircle.png";

        static readonly Color Ink = new Color(0.1f, 0.42f, 0.45f);       // the lab's line colour, a bit darker
        static readonly Color Coral = new Color(1f, 0.52f, 0.42f);
        static readonly Color Teal = new Color(0.2f, 0.66f, 0.68f);
        static readonly Color Cream = new Color(1f, 0.94f, 0.8f);
        static TMP_FontAsset font;

        [MenuItem("Wind Pet/Build Menu Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            AddVersionToGame();

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene) != null) AssetDatabase.DeleteAsset(MenuScene);
            AssetDatabase.CopyAsset(Game, MenuScene);
            var scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);

            Transform pet = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                switch (root.name)
                {
                    case "PetSystems": case "StatusCanvas": case "Interaction": case "Economy":
                        Object.DestroyImmediate(root);
                        continue;
                }
                if (root.name == "WindPet") pet = root.transform;
                // the menu is only a picture: remove every game script (the wind visuals stay)
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    string ns = mb.GetType().Namespace ?? "";
                    if (!ns.StartsWith("WindPet")) continue;
                    if (mb is WindVortex || mb is WindArcs) continue;
                    Object.DestroyImmediate(mb);
                }
                foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            }

            // ---- UI
            var canvasGo = new GameObject("Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var ui = (RectTransform)canvasGo.transform;

            // dark wooden plate behind the title, so it reads over the busy lab
            var plate = new GameObject("TitlePlate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.rectTransform.SetParent(ui, false);
            plate.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/BrickPanic/Art/UI/Panel9.png");
            if (plate.sprite != null) { plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = 1.2f; }
            plate.color = new Color(0.16f, 0.1f, 0.07f, 0.72f);
            plate.raycastTarget = false;
            Place(plate.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1180f, 330f));

            var title = Txt(ui, "Title", 200f, Cream, TextAlignmentOptions.Center);
            title.text = "WIND PET";
            title.fontStyle = FontStyles.Bold;
            title.outlineWidth = 0.25f;
            title.outlineColor = Ink;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1500f, 240f));

            var sub = Txt(ui, "Tagline", 44f, new Color(0.62f, 0.9f, 0.88f), TextAlignmentOptions.Center);
            sub.text = "A little wind creature lives in your lab. Keep it happy!";
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(1100f, 70f));

            var play = Btn(ui, "PlayButton", Coral, "PLAY", 70f, 0f);
            Place((RectTransform)play.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(380f, 130f));
            var quit = Btn(ui, "QuitButton", Teal, "QUIT", 50f, 0.3f);
            Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(260f, 100f));

            Version(ui);

            var menu = canvasGo.AddComponent<PetMainMenu>();
            menu.title = title;
            menu.play = play;
            menu.quit = quit;
            menu.pet = pet;
            menu.bubble = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleSprite);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Wind Pet: menu scene built at " + MenuScene);
        }

        /// <summary>Version line at the bottom centre of the game's StatusCanvas.</summary>
        static void AddVersionToGame()
        {
            var scene = EditorSceneManager.OpenScene(Game, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "StatusCanvas") continue;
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
            var t = Txt(parent, "Version", 28f, new Color(Cream.r, Cream.g, Cream.b, 0.85f), TextAlignmentOptions.BottomLeft);
            Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(24f, 14f), new Vector2(700f, 40f));
            t.enableAutoSizing = false;
            t.gameObject.AddComponent<PetVersionLabel>();
            return t;
        }

        // ---------------- helpers

        static Button Btn(Transform parent, string name, Color color, string label, float fontSize, float idleDelay)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            root.rectTransform.SetParent(parent, false);
            root.color = new Color(1f, 1f, 1f, 0f);
            root.raycastTarget = true;
            var b = root.gameObject.AddComponent<Button>();
            var vis = new GameObject("Visual", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            vis.rectTransform.SetParent(root.rectTransform, false);
            vis.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSprite);
            if (vis.sprite != null) { vis.type = Image.Type.Sliced; vis.pixelsPerUnitMultiplier = 1.6f; }
            vis.raycastTarget = false;
            Stretch(vis.rectTransform, Vector2.zero, Vector2.zero);
            b.targetGraphic = vis;
            var colors = b.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
            colors.selectedColor = color;
            colors.disabledColor = Color.Lerp(color, Color.gray, 0.6f);
            b.colors = colors;
            var shadow = vis.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.6f);
            shadow.effectDistance = new Vector2(5f, -5f);
            var t = Txt(vis.rectTransform, "Label", fontSize, Color.white, TextAlignmentOptions.Center);
            t.fontStyle = FontStyles.Bold;
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color(0f, 0f, 0f, 0.35f);
            Stretch(t.rectTransform, new Vector2(16f, 16f), new Vector2(-16f, -10f));
            t.text = label;
            var pb = root.gameObject.AddComponent<PetBounceButton>();
            pb.visual = vis.rectTransform;
            pb.idleDelay = idleDelay;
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

        static TextMeshProUGUI Txt(Transform parent, string name, float size, Color color, TextAlignmentOptions align)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = font;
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
