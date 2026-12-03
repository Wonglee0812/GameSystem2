using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using PokerTD.UI;

namespace PokerTD.EditorTools
{
    /// <summary>
    /// Builds the in-game settings (Wong 2026-11-26) into the HUD of the open game scene: a gear button in the
    /// top right corner and a SETTINGS overlay in the same style as DECK / POKER HANDS (PokerTDPanelBuilder):
    /// language (ENGLISH / TIẾNG VIỆT), RESTART, MAIN MENU, QUIT, BACK. Buttons are copies of Start Wave.
    /// Also puts LocLabel on the fixed labels that are translated. An existing panel is kept (Wong's layout).
    /// </summary>
    public static class PokerTDSettingsBuilder
    {
        const string Res = "Assets/Progression/Art/Resources/";

        [MenuItem("Poker TD/Build Settings (gear + panel)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            var hud = GameObject.Find("HUD");
            if (hud == null) { Debug.LogError("No HUD in the open scene (open Scenes/PokerTD)."); return; }
            var panels = hud.GetComponent<InfoPanels>();
            if (panels == null) { Debug.LogError("Build the info panels first."); return; }
            var start = hud.transform.Find("StartWave");
            if (start == null) { Debug.LogError("No StartWave button to copy."); return; }
            Undo.RecordObject(panels, "Build Settings");

            panels.settingsButton = Gear(hud.transform, start);
            panels.settingsPanel = Panel(hud.transform, start);

            // fixed labels that are translated
            Label(hud.transform, "DeckPanel/Window/Title", "ui.deck.title");
            Label(hud.transform, "HandsPanel/Window/Title", "ui.hands.title");
            foreach (var n in new[] { "DeckPanel", "HandsPanel", "SettingsPanel" }) ButtonLabel(hud.transform, n + "/Window/Back", "ui.back");
            if (panels.GetComponent<TDHud>() is TDHud th && th.gameOver != null) ButtonLabel(th.gameOver.transform, "Restart", "ui.restart", true);

            EditorUtility.SetDirty(panels);
            EditorSceneManager.MarkSceneDirty(hud.scene);
            Debug.Log("Poker TD: settings built. Save the scene to keep them.");
        }

        static Button Gear(Transform hud, Transform start)
        {
            var have = hud.Find("SettingsButton");
            if (have != null) return have.GetComponent<Button>();
            var go = new GameObject("SettingsButton", typeof(RectTransform), typeof(Image), typeof(Button));
            Undo.RegisterCreatedObjectUndo(go, "Build Settings");
            var rt = (RectTransform)go.transform;
            rt.SetParent(hud, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-28f, -24f);   // top right corner (Wong 2026-11-26)
            rt.sizeDelta = new Vector2(78f, 78f);
            var img = go.GetComponent<Image>();
            img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Res + "UI/Button9.png");
            img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f;
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(rt, false);
            icon.rectTransform.anchorMin = Vector2.zero; icon.rectTransform.anchorMax = Vector2.one;
            icon.rectTransform.offsetMin = new Vector2(14f, 16f); icon.rectTransform.offsetMax = new Vector2(-14f, -12f);
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Res + "UI/Icons/gear.png");
            icon.preserveAspect = true; icon.raycastTarget = false;
            return go.GetComponent<Button>();
        }

        static GameObject Panel(Transform hud, Transform start)
        {
            var have = hud.Find("SettingsPanel");
            if (have != null) return have.gameObject;

            var go = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, "Build Settings");
            go.transform.SetParent(hud, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.03f, 0.03f, 0.6f);   // same dim as DECK / POKER HANDS
            bg.raycastTarget = true;

            var win = new GameObject("Window", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            win.SetParent(rt, false);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(720f, 760f);
            win.anchoredPosition = new Vector2(0f, 20f);
            var wi = win.GetComponent<Image>();
            wi.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Res + "UI/Panel9.png");
            wi.type = Image.Type.Sliced; wi.pixelsPerUnitMultiplier = 1.6f;
            wi.color = new Color(0.12f, 0.1f, 0.1f, 1f);
            wi.raycastTarget = true;

            var title = Text(win, "Title", "Action Comics Black SDF", 54f, new Color(1f, 0.78f, 0.25f));
            Top(title.rectTransform, 40f, 30f, 70f);
            title.enableAutoSizing = true; title.fontSizeMin = 30f; title.fontSizeMax = 54f;
            title.text = "SETTINGS";
            AddLabel(title.gameObject, "ui.settings.title");

            var lang = Text(win, "LanguageLabel", "Action Comics SDF", 30f, new Color(0.98f, 0.93f, 0.82f));
            Top(lang.rectTransform, 40f, 124f, 40f);
            lang.enableAutoSizing = true; lang.fontSizeMin = 18f; lang.fontSizeMax = 30f;
            lang.text = "LANGUAGE";
            AddLabel(lang.gameObject, "ui.settings.language");

            var row = new GameObject("Language", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(win, false);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, -176f); row.sizeDelta = new Vector2(600f, 90f);
            var en = Copy(start, row, "EN", "ENGLISH", new Vector2(-150f, 0f), new Vector2(0.5f, 0.5f));
            var vi = Copy(start, row, "VI", "TIẾNG VIỆT", new Vector2(150f, 0f), new Vector2(0.5f, 0.5f));
            foreach (var t in vi.GetComponentsInChildren<TMP_Text>(true))   // its own name: always Vietnamese letters, so always Bangers
            {
                t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Res + "Fonts/Bangers SDF.asset");
                var m = AssetDatabase.LoadAssetAtPath<Material>(Res + "Fonts/Bangers SDF Outline.mat");
                if (m != null) t.fontSharedMaterial = m;
                t.fontSizeMax *= 1.53f; t.fontSize *= 1.53f;   // Bangers draws smaller than Action Comics (cap height 0.73 vs 1.12)
            }
            Size(en, 270f); Size(vi, 270f);

            float y = 330f;
            foreach (var (name, text, key) in new[] { ("Restart", "RESTART", "ui.restart"), ("Menu", "MAIN MENU", "ui.mainmenu"), ("Quit", "QUIT", "ui.quit") })
            {
                var b = Copy(start, win, name, text, new Vector2(0f, -y), new Vector2(0.5f, 1f));
                Size(b, 420f);
                foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) AddLabel(t.gameObject, key);
                y += 104f;
            }
            var back = Copy(start, win, "Back", "BACK", new Vector2(0f, 30f), new Vector2(0.5f, 0f));
            foreach (var t in back.GetComponentsInChildren<TMP_Text>(true)) AddLabel(t.gameObject, "ui.back");
            go.SetActive(false);
            return go;
        }

        static RectTransform Copy(Transform start, Transform parent, string name, string text, Vector2 pos, Vector2 anchor)
        {
            var t = (RectTransform)Object.Instantiate(start.gameObject, parent).transform;
            t.name = name;
            t.anchorMin = t.anchorMax = t.pivot = anchor;
            t.anchoredPosition = pos;
            t.localScale = Vector3.one;
            var btn = t.GetComponent<Button>();
            if (btn != null) { btn.onClick = new Button.ButtonClickedEvent(); btn.interactable = true; }
            foreach (var l in t.GetComponentsInChildren<TMP_Text>(true)) l.text = text;
            foreach (var ll in t.GetComponentsInChildren<LocLabel>(true)) Object.DestroyImmediate(ll);
            return t;
        }

        static void Size(RectTransform t, float width) => t.sizeDelta = new Vector2(width, t.sizeDelta.y);

        static void AddLabel(GameObject go, string key)
        {
            var l = go.GetComponent<LocLabel>();
            if (l == null) l = Undo.AddComponent<LocLabel>(go);
            l.key = key;
            var t = go.GetComponent<TMP_Text>();
            l.english = t != null ? t.text : "";
        }

        static void Label(Transform root, string path, string key)
        {
            var t = root.Find(path);
            if (t != null && t.GetComponent<TMP_Text>() != null) AddLabel(t.gameObject, key);
        }

        static void ButtonLabel(Transform root, string path, string key, bool keepText = false)
        {
            var b = root.Find(path);
            if (b == null) return;
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) AddLabel(t.gameObject, key);
        }

        static void Top(RectTransform rt, float side, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(side, -top - height); rt.offsetMax = new Vector2(-side, -top);
        }

        static TextMeshProUGUI Text(Transform parent, string name, string font, float size, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Res + "Fonts/" + font + ".asset");
            var outline = AssetDatabase.LoadAssetAtPath<Material>(Res + "Fonts/" + font + " Outline.mat");
            if (outline != null) t.fontSharedMaterial = outline;
            t.fontSize = size; t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
