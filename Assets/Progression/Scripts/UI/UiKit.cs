using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerTD.UI
{
    /// <summary>
    /// Shared look for the Poker TD UI: fonts, sprites, colours, button style and one tooltip.
    /// Fonts: Action Comics for titles and buttons (capitals only, so labels are upper case),
    /// Super Chips for numbers and small text. Sprites are made by Desktop/GameSystem/progress/patches/make_ui_art.py.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Cream = new Color(0.98f, 0.95f, 0.88f);
        public static readonly Color Ink = new Color(0.18f, 0.18f, 0.18f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        public static readonly Color Orange = new Color(0.96f, 0.55f, 0.16f);
        public static readonly Color Red = new Color(0.86f, 0.25f, 0.22f);
        public static readonly Color Blue = new Color(0.25f, 0.5f, 0.9f);
        public static readonly Color Green = new Color(0.3f, 0.72f, 0.4f);
        public static readonly Color Wood = new Color(0.45f, 0.27f, 0.16f);

        static TMP_FontAsset title, body, number;
        public static TMP_FontAsset Title => title != null ? title : title = Resources.Load<TMP_FontAsset>("Fonts/Action Comics Black SDF");
        public static TMP_FontAsset Body => body != null ? body : body = Resources.Load<TMP_FontAsset>("Fonts/Action Comics SDF");
        public static TMP_FontAsset Number => number != null ? number : number = Resources.Load<TMP_FontAsset>("Fonts/Super Chips SDF");

        // Vietnamese (Wong 2026-11-26): Action Comics and Super Chips have no Vietnamese letters.
        // Translated titles use Bangers, translated text uses Potta One (Wong 2026-11-26, was Pacifico). Titles that stay English keep their font.
        static TMP_FontAsset viTitle, viText;
        public static TMP_FontAsset ViTitle => viTitle != null ? viTitle : viTitle = Resources.Load<TMP_FontAsset>("Fonts/Bangers SDF");
        public static TMP_FontAsset ViText => viText != null ? viText : viText = Resources.Load<TMP_FontAsset>("Fonts/Potta One SDF");
        public static bool Vietnamese => Loc.Code == Loc.Vietnamese;

        /// <summary>The font a translated label uses now: its own font in English; in Vietnamese Bangers for a title font
        /// (Action Comics) and Potta One for a text font (Super Chips).</summary>
        public static TMP_FontAsset ForLanguage(TMP_FontAsset own)
        {
            if (!Vietnamese || own == null) return own;
            return own.name.StartsWith("Action Comics") ? ViTitle : ViText;
        }

        /// <summary>Shared outline material for a font (Resources/Fonts/&lt;font&gt; Outline, made by the HUD builder),
        /// so labels do not each make their own material instance. Null if it does not exist.</summary>
        public static Material OutlineMaterial(TMP_FontAsset font)
        {
            if (font == null) return null;
            return Resources.Load<Material>("Fonts/" + font.name + " Outline");
        }

        /// <summary>Gives a label its font with the dark outline (shared material, or a per-label outline as fallback).</summary>
        public static void SetFont(TMP_Text t, TMP_FontAsset font, float outline = 0.2f)
        {
            t.font = font;
            var mat = OutlineMaterial(font);
            if (mat != null) t.fontSharedMaterial = mat;
            else { t.outlineWidth = outline; t.outlineColor = new Color32(40, 30, 25, 255); }
        }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static Sprite Sprite(string path)
        {
            if (!sprites.TryGetValue(path, out Sprite s) || s == null)
            {
                s = Resources.Load<Sprite>(path);
                if (s == null) Debug.LogWarning($"[PokerTD] Missing UI sprite: Resources/{path}");
                sprites[path] = s;
            }
            return s;
        }
        public static Sprite Button => Sprite("UI/Button9");
        public static Sprite Panel => Sprite("UI/Panel9");
        public static Sprite Pill => Sprite("UI/Pill9");
        public static Sprite Icon(string name) => Sprite("UI/Icons/" + name);

        /// <summary>Card face for a tower type, a machine (index in config.buffs) or an item.</summary>
        public static Sprite TowerFace(string towerName)
        {
            var s = Resources.Load<Sprite>("BuildCards/Tower_" + towerName);
            return s != null ? s : Sprite("BuildCards/Machine");
        }
        public static Sprite MachineFace(int buffIndex)
        {
            var s = Resources.Load<Sprite>("BuildCards/Machine_" + buffIndex);
            return s != null ? s : Sprite("BuildCards/Machine");
        }
        public static Sprite ItemFace => Sprite("BuildCards/Item");

        /// <summary>Chunky coloured button with Wong's hover/press animation (PolishButton).</summary>
        public static void StyleButton(Button b, Color color, float fontSize, float hoverScale = 1.1f)
        {
            var pb = b.GetComponent<PolishButton>();
            if (pb == null) pb = b.gameObject.AddComponent<PolishButton>();
            pb.hoverScale = hoverScale;
            var img = pb.VisualImage;
            img.sprite = Button;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.6f;
            img.color = Color.white;
            var colors = b.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
            colors.selectedColor = color;
            colors.disabledColor = Color.Lerp(color, new Color(0.5f, 0.5f, 0.5f), 0.7f) * new Color(1f, 1f, 1f, 0.8f);
            colors.colorMultiplier = 1f;
            b.colors = colors;
            b.transition = Selectable.Transition.ColorTint;
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) StyleLabel(t, fontSize);
        }

        /// <summary>How far a button label sits below the old position, as a part of the button height.</summary>
        public const float LabelDrop = 0.085f;

        public static void StyleLabel(TMP_Text t, float fontSize)
        {
            SetFont(t, Title, 0.22f);
            // Action Comics draws far bigger than its size, so let TMP shrink it to fit the button
            t.enableAutoSizing = true;
            t.fontSizeMax = fontSize * 0.62f;
            t.fontSizeMin = 8f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.fontStyle = FontStyles.UpperCase;
            t.color = Color.white;
            t.alignment = TextAlignmentOptions.Center;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            // Wong 2026-11-25: the Action Comics capitals looked too high on the button, so the label sits a bit
            // lower than the middle (about 8.5% of the button height; 7 px on the 86 px Start Wave button)
            float h = rt.parent is RectTransform prt && prt.rect.height > 1f ? prt.rect.height : 86f;
            float down = Mathf.Round(h * LabelDrop);
            rt.offsetMin = new Vector2(6f, 8f - down); rt.offsetMax = new Vector2(-6f, -2f - down);
        }

        public static TextMeshProUGUI NewText(Transform parent, string name, TMP_FontAsset font, float size, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        public static Image NewImage(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f; }
            return img;
        }

        // ---- one shared tooltip on the HUD canvas ----
        static RectTransform tip;
        static TextMeshProUGUI tipText;
        static int tipFrame = -1;   // frame of the last ShowTip
        static TDHud tipHud;

        /// <summary>Shows a dark tooltip above the given screen point (call every frame while hovering).</summary>
        public static void ShowTip(string text, Vector2 screen)
        {
            if (tip == null) BuildTip();
            if (tip == null) return;
            tipFrame = Time.frameCount;
            bool vi = Vietnamese;
            var f = vi ? ViText : Number;   // tooltips are text: Potta One in Vietnamese
            if (tipHud != null && (vi ? tipHud.tipFontVietnamese : tipHud.tipFontEnglish) != null)
                f = vi ? tipHud.tipFontVietnamese : tipHud.tipFontEnglish;   // font chosen on the HUD (TDHud)
            if (tipText.font != f && f != null) tipText.font = f;
            if (tipHud != null)   // sizes per language, set on the HUD (TDHud, Tooltip text)
            {
                tipText.fontSize = vi ? tipHud.tipSizeVietnamese : tipHud.tipSizeEnglish;
                tipText.characterSpacing = vi ? tipHud.tipSpacingVietnamese : 0f;
            }
            tipText.text = text;
            Vector2 size = tipText.GetPreferredValues(text);
            tip.sizeDelta = new Vector2(Mathf.Min(size.x, 420f) + 28f, tipText.GetPreferredValues(text, Mathf.Min(size.x, 420f), 0f).y + 22f);
            var canvas = tip.GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float w = tip.sizeDelta.x * scale, h = tip.sizeDelta.y * scale;
            float x = Mathf.Clamp(screen.x - w * 0.5f, 8f, Screen.width - w - 8f);
            float y = Mathf.Clamp(screen.y + 20f, 8f, Screen.height - h - 8f);
            tip.position = new Vector2(x, y);
            if (!tip.gameObject.activeSelf) tip.gameObject.SetActive(true);
            tip.SetAsLastSibling();
        }

        /// <summary>Hides the tooltip, unless another script showed it this frame (one tooltip for the whole game:
        /// build cards, items, combos and towers all use it).</summary>
        public static void HideTip()
        {
            if (Time.frameCount == tipFrame) return;
            if (tip != null && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
        }

        static void BuildTip()
        {
            var hud = Object.FindFirstObjectByType<TDHud>();
            if (hud == null) return;
            tipHud = hud;
            var img = NewImage(hud.transform, "UiTip", Panel, new Color(0.12f, 0.1f, 0.1f, 0.95f), true);
            tip = img.rectTransform;
            tip.anchorMin = tip.anchorMax = Vector2.zero;
            tip.pivot = Vector2.zero;
            tipText = NewText(tip, "Text", Number, 22f, Cream);
            tipText.alignment = TextAlignmentOptions.TopLeft;
            tipText.textWrappingMode = TextWrappingModes.Normal;
            var r = tipText.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(14f, 10f); r.offsetMax = new Vector2(-14f, -10f);
            tip.gameObject.AddComponent<TipWatch>();   // hides a tip nobody shows any more
            tip.gameObject.SetActive(false);
        }

        /// <summary>Frame of the last ShowTip (read by TipWatch).</summary>
        public static int TipFrame => tipFrame;
    }
}
