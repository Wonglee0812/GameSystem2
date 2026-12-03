using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace PokerTD
{
    /// <summary>
    /// Small round number badges that burn in (the game's dissolve) above towers or machines to show the buff order (Wong, 2026-11-25).
    /// Hover or place a machine: each tower in its rings gets a badge with the step at which this machine
    /// buffs it. Hover a tower: each machine that reaches it gets a badge with its step (1 = applied first).
    /// The ring tiles stay on the ground, but a tower on a tile hid the tile number, so the order now
    /// floats above the object itself.
    /// BuildManager calls Show() every frame with the wanted badges; only changes animate.
    /// </summary>
    public class OrderBadges : MonoBehaviour
    {
        public struct Entry { public Transform target; public int number; public Color color; }

        [Tooltip("Gap between the top of the object (or its label) and the bottom of the badge (metres). Default 0.15.")]
        public float heightAbove = 0.15f;
        [Tooltip("Diameter of the badge disc (metres). Default 1.25.")]
        public float size = 1.25f;
        [Tooltip("Font size of the number (TextMeshPro world units). Default 7.")]
        public float fontSize = 7f;
        [Tooltip("Seconds for one badge to burn in with the game's dissolve (M_CardDissolve). Burning out takes 70% of it. Default 0.35.")]
        public float popTime = 0.35f;
        [Tooltip("Delay between two badges burning in, so they appear in order 1, 2, 3... (seconds). Default 0.08.")]
        public float stagger = 0.08f;
        [Tooltip("Up and down bob of the badges (metres). 0 = no bob. Default 0.06.")]
        public float bob = 0.06f;
        // note: the badge centre is placed heightAbove + size / 2 above the top, along the camera's up direction
        [Tooltip("Colour of the number (cream like the HUD buttons; it has the dark game outline).")]
        public Color numberColor = new Color(0.98f, 0.95f, 0.88f);

        class Badge
        {
            public Transform root, scaler;
            public SpriteRenderer chip;   // UI/Badge sprite tinted with the machine colour, drawn with M_CardDissolve
            public MaterialPropertyBlock block;
            public float dissolve = 1f;   // 0 = whole, 1 = burnt away
            public float flash;           // white flash when the number changes
            public TextMeshPro text;
            public Transform target;
            public int number;
            public float top;      // world height of the badge (above the object)
            public bool leaving;
        }

        readonly Dictionary<Transform, Badge> active = new Dictionary<Transform, Badge>();
        readonly List<Badge> pool = new List<Badge>();
        readonly HashSet<Transform> wanted = new HashSet<Transform>();
        readonly List<Transform> drop = new List<Transform>();
        static Sprite circle;
        static Material dissolveMat;
        static Material DissolveMat => dissolveMat != null ? dissolveMat : dissolveMat = Resources.Load<Material>("M_CardDissolve");

        public static OrderBadges I { get; private set; }
        void Awake() => I = this;

        /// <summary>Shows exactly these badges (an empty list hides all). New ones burn in, gone ones burn out.</summary>
        public void Show(List<Entry> entries)
        {
            wanted.Clear();
            int fresh = 0;
            entries.Sort((a, b) => a.number.CompareTo(b.number));
            foreach (var e in entries)
            {
                if (e.target == null) continue;
                wanted.Add(e.target);
                if (!active.TryGetValue(e.target, out Badge b) || b.leaving)
                {
                    if (b == null) { b = Take(); active[e.target] = b; }
                    b.leaving = false;
                    b.target = e.target;
                    b.top = TopOf(e.target);
                    b.root.gameObject.SetActive(true);
                    Set(b, e.number, e.color);
                    // burn in with the signature dissolve (Wong, 2026-11-25: dissolve, not a bounce)
                    DOTween.Kill(b);
                    b.dissolve = 1f; b.flash = 0f; Apply(b);
                    DOTween.To(() => b.dissolve, v => { b.dissolve = v; Apply(b); }, 0f, popTime)
                        .SetEase(Ease.OutQuad).SetDelay(fresh++ * stagger).SetTarget(b);
                }
                else if (b.number != e.number || b.chip.color != Tint(e.color))
                {
                    Set(b, e.number, e.color);
                    // new number: a short white flash (same _Flash as the world cards)
                    DOTween.Kill(b);
                    b.dissolve = 0f; b.flash = 1f; Apply(b);
                    DOTween.To(() => b.flash, v => { b.flash = v; Apply(b); }, 0f, popTime).SetEase(Ease.OutQuad).SetTarget(b);
                }
            }
            drop.Clear();
            foreach (var kv in active) if (!wanted.Contains(kv.Key) && !kv.Value.leaving) drop.Add(kv.Key);
            foreach (var t in drop) Hide(active[t], t);
        }

        void Hide(Badge b, Transform key)
        {
            b.leaving = true;
            DOTween.Kill(b);
            DOTween.To(() => b.dissolve, v => { b.dissolve = v; Apply(b); }, 1f, popTime * 0.7f).SetEase(Ease.InQuad).SetTarget(b).OnComplete(() =>
            {
                if (!b.leaving) return;   // shown again before it finished
                b.root.gameObject.SetActive(false);
                active.Remove(key);
                pool.Add(b);
            });
        }

        void Set(Badge b, int number, Color color)
        {
            b.number = number;
            b.text.text = number.ToString();
            b.chip.color = Tint(color);
        }

        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        /// <summary>Pushes dissolve and flash to the chip; the number fades with the burn (TMP cannot use the dissolve shader).</summary>
        static void Apply(Badge b)
        {
            b.chip.GetPropertyBlock(b.block);
            b.block.SetFloat(DissolveId, b.dissolve);
            b.block.SetFloat(FlashId, b.flash);
            b.chip.SetPropertyBlock(b.block);
            b.text.alpha = Mathf.Clamp01(1f - b.dissolve * 1.6f);   // the number goes first when burning out, comes last when burning in
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            foreach (var b in active.Values)
            {
                if (b.target == null) { b.root.gameObject.SetActive(false); continue; }
                Vector3 p = b.target.position;
                p.y = b.top;
                // offset along the camera's up, so on screen the badge's bottom edge stays above the label
                // even with the tilted camera (a world-up offset looks shorter from above)
                Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                p += up * (heightAbove + size * 0.5f + Mathf.Sin(Time.time * 4f + b.number) * bob);
                b.root.position = p;
                if (cam != null) b.root.rotation = cam.transform.rotation;
            }
        }

        Badge Take()
        {
            if (pool.Count > 0) { var p = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); return p; }
            var b = new Badge();
            b.root = new GameObject("OrderBadge").transform;
            b.root.SetParent(transform, false);
            b.scaler = new GameObject("Scale").transform;
            b.scaler.SetParent(b.root, false);
            b.chip = Disc(b.scaler, "Chip", Chip, size, 40);
            if (DissolveMat != null) b.chip.sharedMaterial = DissolveMat;
            b.block = new MaterialPropertyBlock();
            b.text = new GameObject("Number").AddComponent<TextMeshPro>();
            b.text.transform.SetParent(b.scaler, false);
            b.text.transform.localPosition = new Vector3(0f, size * 0.05f, -0.01f);   // a bit up: the bevel takes the bottom of the chip
            UI.UiKit.SetFont(b.text, UI.UiKit.Number, 0.2f);
            b.text.fontSize = fontSize;
            b.text.color = numberColor;
            b.text.alignment = TextAlignmentOptions.Center;
            b.text.textWrappingMode = TextWrappingModes.NoWrap;
            b.text.rectTransform.sizeDelta = new Vector2(size, size);
            b.text.sortingOrder = 42;
            return b;
        }

        static SpriteRenderer Disc(Transform parent, string name, Sprite sprite, float diameter, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * diameter;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Highest point of the object's models, cards and name labels (empty texts and ground rings are ignored),
        /// so the badge never covers a label such as "X1.5 MULT".</summary>
        static float TopOf(Transform t)
        {
            float top = t.position.y + 1f;
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.GetComponentInParent<RangeRing>() != null) continue;
                var txt = r.GetComponent<TMP_Text>();
                if (txt != null && (string.IsNullOrEmpty(txt.text) || !txt.enabled)) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                top = any ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                any = true;
            }
            return top;
        }

        /// <summary>Machine colour, fully opaque (the sprite's ink outline and grey bevel darken it, like the tinted HUD buttons).</summary>
        static Color Tint(Color c) { c.a = 1f; return c; }

        /// <summary>Round badge in the game's button style (white face, ink outline, bevel; Desktop/GameSystem/progress/patches/make_badge_art.py).
        /// Falls back to a plain disc made in code when the sprite is missing.</summary>
        static Sprite Chip
        {
            get
            {
                if (circle != null) return circle;
                circle = UI.UiKit.Sprite("UI/Badge");
                if (circle == null) circle = MakeCircle();
                return circle;
            }
        }

        /// <summary>A soft-edged white disc, 1 unit wide (made in code, so no extra art file is needed).</summary>
        static Sprite MakeCircle()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f, rOut = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(rOut - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}
