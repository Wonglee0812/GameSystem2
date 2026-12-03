using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using PokerTD.UI;

namespace PokerTD.EditorTools
{
    /// <summary>
    /// Builds the DECK and POKER HANDS overlays into the HUD of the open scene (Wong, 2026-11-25),
    /// in the Game Over style: dark backdrop, a panel window, Action Comics title, Super Chips info line
    /// and a BACK button copied from Start Wave. A panel that already exists is kept (Wong's layout).
    /// InfoPanels (on the HUD) fills them at runtime.
    /// </summary>
    public static class PokerTDPanelBuilder
    {
        const string Res = "Assets/Progression/Art/Resources/";

        [MenuItem("Poker TD/Rebuild Info Panels (resets their layout)")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            var hud = GameObject.Find("HUD");
            if (hud == null) return;
            foreach (var n in new[] { "DeckPanel", "HandsPanel" })
            {
                var t = hud.transform.Find(n);
                if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
            }
            Build();
        }

        [MenuItem("Poker TD/Build Info Panels")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            var hud = GameObject.Find("HUD");
            if (hud == null) { Debug.LogError("No HUD in the open scene."); return; }
            var panels = hud.GetComponent<InfoPanels>();
            if (panels == null) panels = Undo.AddComponent<InfoPanels>(hud);
            panels.deckPanel = Panel(hud.transform, "DeckPanel", new Vector2(1440f, 900f));
            panels.handsPanel = Panel(hud.transform, "HandsPanel", new Vector2(1100f, 860f));
            EditorUtility.SetDirty(panels);
            EditorSceneManager.MarkSceneDirty(hud.scene);
            Debug.Log("Poker TD: info panels built. Save the scene to keep them.");
        }

        static GameObject Panel(Transform hud, string name, Vector2 size)
        {
            var have = hud.Find(name);
            if (have != null) return have.gameObject;   // keep Wong's layout

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, "Build Info Panels");
            go.transform.SetParent(hud, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.03f, 0.03f, 0.6f);   // Wong 2026-11-25: only dim the table, the board must stay visible
            bg.raycastTarget = true;

            var win = new GameObject("Window", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            win.SetParent(rt, false);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = size;
            win.anchoredPosition = new Vector2(0f, 20f);
            var wi = win.GetComponent<Image>();
            wi.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Res + "UI/Panel9.png");
            wi.type = Image.Type.Sliced;
            wi.pixelsPerUnitMultiplier = 1.6f;
            wi.color = new Color(0.12f, 0.1f, 0.1f, 1f);   // tooltip colour, solid (the table showed through at 0.97)
            wi.raycastTarget = true;

            // layout from the top (Wong 2026-11-25: title smaller with room above it, count as a sub heading,
            // a clear gap between the info line and BACK)
            const float pad = 40f;
            var title = Text(win, "Title", "Action Comics Black SDF", 54f, new Color(1f, 0.78f, 0.25f), TextAlignmentOptions.Center);
            Top(title.rectTransform, pad, 30f, 70f);
            title.enableAutoSizing = true; title.fontSizeMin = 30f; title.fontSizeMax = 54f;   // Action Comics draws big
            title.text = name == "DeckPanel" ? "DECK" : "POKER HANDS";

            var sub = Text(win, "Sub", "Super Chips SDF", 30f, new Color(0.98f, 0.93f, 0.82f), TextAlignmentOptions.Center);
            Top(sub.rectTransform, pad, 104f, 40f);
            sub.text = "";

            var body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(win, false);
            body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(60f, 196f); body.offsetMax = new Vector2(-60f, -168f);

            var info = Text(win, "Info", "Super Chips SDF", 26f, new Color(0.98f, 0.93f, 0.82f), TextAlignmentOptions.Center);
            var irt = info.rectTransform;
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(1f, 0f); irt.pivot = new Vector2(0.5f, 0f);
            irt.offsetMin = new Vector2(pad, 136f); irt.offsetMax = new Vector2(-pad, 176f);
            info.text = "";
            info.textWrappingMode = TextWrappingModes.Normal;
            info.enableAutoSizing = true; info.fontSizeMin = 18f; info.fontSizeMax = 26f;

            var start = hud.Find("StartWave");
            if (start != null)
            {
                var back = Object.Instantiate(start.gameObject, win).transform;
                back.name = "Back";
                var brt = (RectTransform)back;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
                brt.anchoredPosition = new Vector2(0f, 30f);   // 30 px from the bottom, 20 px under the info line
                brt.localScale = Vector3.one;
                var btn = back.GetComponent<Button>();
                if (btn != null) { btn.onClick = new Button.ButtonClickedEvent(); btn.interactable = true; }
                foreach (var l in back.GetComponentsInChildren<TMP_Text>(true)) l.text = "BACK";
            }
            go.SetActive(false);
            return go;
        }

        /// <summary>Stretches a text across the window, 'top' px under the window top, 'height' px high.</summary>
        static void Top(RectTransform rt, float side, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(side, -top - height); rt.offsetMax = new Vector2(-side, -top);
        }

        static TextMeshProUGUI Text(Transform parent, string name, string font, float size, Color color, TextAlignmentOptions align)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Res + "Fonts/" + font + ".asset");
            var outline = AssetDatabase.LoadAssetAtPath<Material>(Res + "Fonts/" + font + " Outline.mat");
            if (outline != null) t.fontSharedMaterial = outline;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
