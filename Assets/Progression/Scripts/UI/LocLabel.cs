using TMPro;
using UnityEngine;

namespace PokerTD.UI
{
    /// <summary>
    /// A fixed label that is translated (Wong 2026-11-26). Text comes from the string table (PokerTD_Design.xlsx,
    /// sheet Tooltips, key below). Each language has its own look, because the fonts differ a lot in size:
    /// English keeps the label's own font; Vietnamese uses Bangers for titles and Potta One for text by default.
    /// Wong tunes the Vietnamese look in the Inspector: press "Preview VI" (works in Edit mode), change the
    /// Vietnamese size / margin / spacing and see it at once. English values are the label as it was built.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocLabel : MonoBehaviour
    {
        [System.Serializable]
        public class Look
        {
            [Tooltip("Font of this language. Empty = default (Vietnamese: Bangers for titles, Potta One for text).")]
            public TMP_FontAsset font;
            [Tooltip("Material (outline). Empty = the font's shared outline material (Resources/Fonts/<font> Outline).")]
            public Material material;
            [Tooltip("Font size when Auto Size is off.")]
            public float size = 36f;
            [Tooltip("Auto Size: smallest and largest size. The label picks the biggest size that fits.")]
            public float sizeMin = 8f, sizeMax = 36f;
            [Tooltip("Space inside the label box: left, top, right, bottom (pixels). Use it to move the text up/down.")]
            public Vector4 margin;
            [Tooltip("Extra space between letters (TMP character spacing). 0 = normal.")]
            public float characterSpacing;
        }

        [Tooltip("Key in the string table PokerTD_UI (sheet Tooltips), e.g. ui.settings.title. Empty = the code writes the text; only the font and size change per language.")]
        public string key;
        [Tooltip("English text (fallback when the key is missing).")]
        public string english;
        [Tooltip("Off: only the text changes; font and size stay (for labels that never need Vietnamese letters).")]
        public bool swapFont = true;

        [Header("English look (the label as it was built)")]
        public Look en = new Look();
        [Header("Vietnamese look (tune here; Preview VI to see it in Edit mode)")]
        public Look vi = new Look();
        [SerializeField, HideInInspector] bool filled;

        /// <summary>Edit mode preview language ("en" / "vi"), set by the editor tool. Not saved.</summary>
        public static string PreviewCode = "en";

        TMP_Text label;
        TMP_Text Label => label != null ? label : label = GetComponent<TMP_Text>();

        void Reset() => Fill(true);

        /// <summary>Copies the English look from the label and makes a first Vietnamese look (same letter height).</summary>
        public void Fill(bool force = false)
        {
            var t = Label;
            if (t == null || (filled && !force)) return;
            if (string.IsNullOrEmpty(english)) english = t.text;
            en.font = t.font; en.material = t.fontSharedMaterial;
            en.size = t.fontSize; en.sizeMin = t.fontSizeMin; en.sizeMax = t.fontSizeMax;
            en.margin = t.margin; en.characterSpacing = t.characterSpacing;
            var vf = DefaultViFont(en.font);
            float k = CapRatio(en.font, vf);
            vi.font = vf; vi.material = null;
            vi.size = en.size * k; vi.sizeMin = en.sizeMin * k; vi.sizeMax = en.sizeMax * k;
            vi.margin = en.margin; vi.characterSpacing = en.characterSpacing;
            filled = true;
        }

        void Awake() { if (!filled) Fill(); }
        void OnEnable() { Loc.Changed += Refresh; Refresh(); }
        void OnDisable() => Loc.Changed -= Refresh;

        /// <summary>Play mode: text and look of the chosen language.</summary>
        public void Refresh()
        {
            if (!Application.isPlaying) return;
            Apply(Loc.Code, string.IsNullOrEmpty(key) ? null : Loc.T(key, english));   // no key: the code writes the text
        }

        /// <summary>Adds a LocLabel at run time to a label made in code (Wong 2026-11-26). With a key the label shows that
        /// text; without a key only the font and size follow the language and the code writes the text (Loc.T).
        /// Call it after the label has its English font and size.</summary>
        public static LocLabel Ensure(TMP_Text t, string key = null, string english = null)
        {
            if (t == null) return null;
            var l = t.GetComponent<LocLabel>();
            if (l == null) l = t.gameObject.AddComponent<LocLabel>();
            if (key != null) { l.key = key; l.english = english ?? t.text; }
            l.Refresh();
            return l;
        }

        /// <summary>Sets the text and the look of a language (also used by the Edit mode preview).</summary>
        public void Apply(string code, string text)
        {
            var t = Label;
            if (t == null) return;
            if (text != null) t.text = text;
            if (!swapFont) return;
            var look = code == Loc.Vietnamese ? vi : en;
            var font = look.font != null ? look.font : (code == Loc.Vietnamese ? DefaultViFont(en.font) : en.font);
            if (font == null) return;
            t.font = font;
            var mat = look.material != null ? look.material : Outline(font);
            if (mat != null) t.fontSharedMaterial = mat;
            t.fontSize = look.size; t.fontSizeMin = look.sizeMin; t.fontSizeMax = look.sizeMax;
            t.margin = look.margin; t.characterSpacing = look.characterSpacing;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (Application.isPlaying || Label == null) return;
            if (!filled) { Fill(); return; }
            Apply(PreviewCode, null);   // a change in the Inspector shows at once in the preview language
        }
#endif

        static TMP_FontAsset DefaultViFont(TMP_FontAsset own) =>
            own != null && own.name.StartsWith("Action Comics") ? Resources.Load<TMP_FontAsset>("Fonts/Bangers SDF") : Resources.Load<TMP_FontAsset>("Fonts/Potta One SDF");

        static Material Outline(TMP_FontAsset f) => f != null ? Resources.Load<Material>("Fonts/" + f.name + " Outline") : null;

        /// <summary>How much bigger the new font must be set to get the same capital letter height.</summary>
        public static float CapRatio(TMP_FontAsset from, TMP_FontAsset to)
        {
            if (from == null || to == null) return 1f;
            float a = from.faceInfo.capLine / Mathf.Max(1f, from.faceInfo.pointSize);
            float b = to.faceInfo.capLine / Mathf.Max(1f, to.faceInfo.pointSize);
            return a > 0.01f && b > 0.01f ? Mathf.Clamp(a / b, 0.5f, 3f) : 1f;
        }
    }
}
