using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BrickPanic
{
    /// <summary>
    /// Scene change with the Brick Panic signature effect (brick break, Wong 2026-12-02).
    /// Cover: a wall of Lego bricks drops in row by row, from the bottom up, until the screen is closed.
    /// Reveal: the new scene loads behind the wall, then every brick breaks: it jumps, spins, falls away
    /// and throws a few chips. Lives on its own canvas above everything and survives the scene load.
    /// Unscaled time, so it also works while the game is in slow motion or paused.
    /// </summary>
    public class BrickTransition : MonoBehaviour
    {
        public static bool Busy { get; private set; }

        /// <summary>Rounded brick face (9-slice). Set by the menu from the UI theme; empty = plain squares.</summary>
        public static Sprite BrickSprite;

        const int Cols = 8, Rows = 6;
        const float CoverTime = 0.55f, BreakTime = 0.9f;
        static readonly Color[] Palette =
        {
            new Color(0.93f, 0.22f, 0.2f),   // red
            new Color(1f, 0.78f, 0.15f),     // yellow
            new Color(0.2f, 0.5f, 0.95f),    // blue
            new Color(0.25f, 0.75f, 0.4f),   // green
            new Color(1f, 0.52f, 0.2f),      // orange
        };

        class Piece
        {
            public RectTransform rect;
            public Image image;
            public Vector2 home, velocity;
            public Color color;
            public float spin, delay;
        }

        static BrickTransition instance;
        readonly List<Piece> bricks = new List<Piece>();
        RectTransform root;

        /// <summary>Closes the screen with the brick wall, loads the scene, then breaks the wall.</summary>
        public static void Load(string scene)
        {
            if (Busy) return;
            var t = Make(false);
            t.StartCoroutine(t.LoadRoutine(scene));
        }

        /// <summary>Only the second half: the wall starts closed and breaks (first scene of the game).</summary>
        public static void Reveal()
        {
            if (Busy) return;
            var t = Make(true);
            t.StartCoroutine(t.Break(true));
        }

        static BrickTransition Make(bool closed)
        {
            if (instance != null) return instance;
            var go = new GameObject("BrickTransition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var t = go.AddComponent<BrickTransition>();
            t.root = (RectTransform)go.transform;
            t.Build(closed);
            instance = t;
            return t;
        }

        /// <summary>A running-bond wall (every second row shifted by half a brick), a little bigger than the screen.</summary>
        void Build(bool closed)
        {
            float w = 1920f / Cols, h = 1080f / Rows;
            for (int r = 0; r < Rows; r++)
            {
                float shift = r % 2 == 0 ? 0f : -w * 0.5f;
                int count = r % 2 == 0 ? Cols : Cols + 1;
                for (int c = 0; c < count; c++)
                {
                    var img = new GameObject("Brick", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    img.rectTransform.SetParent(transform, false);
                    img.sprite = BrickSprite;
                    if (BrickSprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.2f; }
                    img.color = Palette[(r * 3 + c * 2) % Palette.Length];
                    img.raycastTarget = true;   // no clicks during the change
                    var rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(w + 6f, h + 6f);   // small overlap, no gaps between bricks
                    var home = new Vector2(shift + w * (c + 0.5f), h * (r + 0.5f));
                    rt.anchoredPosition = closed ? home : home + new Vector2(0f, 1300f);
                    // two studs on top, like a real brick
                    for (int s = 0; s < 2; s++)
                    {
                        var stud = new GameObject("Stud", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                        stud.rectTransform.SetParent(rt, false);
                        stud.sprite = BrickSprite;
                        if (BrickSprite != null) stud.type = Image.Type.Sliced;
                        stud.color = Color.Lerp(img.color, Color.white, 0.25f);
                        stud.raycastTarget = false;
                        var sr = stud.rectTransform;
                        sr.anchorMin = sr.anchorMax = new Vector2(s == 0 ? 0.3f : 0.7f, 0.62f);
                        sr.sizeDelta = new Vector2(w * 0.22f, h * 0.22f);
                    }
                    bricks.Add(new Piece { rect = rt, image = img, color = img.color, home = home, delay = r * 0.06f + Random.Range(0f, 0.05f) });
                }
            }
        }

        IEnumerator LoadRoutine(string scene)
        {
            Busy = true;
            yield return Cover();
            DG.Tweening.DOTween.KillAll();   // old scene tweens must not run on destroyed objects
            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone) yield return null;
            yield return null;               // one frame for the new scene's Start
            yield return Break(false);
        }

        /// <summary>Bricks fall from above into the wall, bottom row first, with a small bounce.</summary>
        IEnumerator Cover()
        {
            float end = 0f;
            foreach (var b in bricks) end = Mathf.Max(end, b.delay);
            end += CoverTime;
            for (float t = 0f; t < end; t += Time.unscaledDeltaTime)
            {
                foreach (var b in bricks)
                {
                    float k = Mathf.Clamp01((t - b.delay) / CoverTime);
                    b.rect.anchoredPosition = b.home + new Vector2(0f, 1300f * (1f - OutBounce(k)));
                }
                yield return null;
            }
            foreach (var b in bricks) b.rect.anchoredPosition = b.home;
        }

        /// <summary>Every brick breaks: a white flash, a hop, a spin, then it falls off the screen. Top rows go first.</summary>
        IEnumerator Break(bool first)
        {
            Busy = true;
            if (first) yield return new WaitForSecondsRealtime(0.25f);   // let the first scene settle
            float maxY = 0f;
            foreach (var b in bricks) maxY = Mathf.Max(maxY, b.home.y);
            foreach (var b in bricks)
            {
                b.delay = (maxY - b.home.y) / 1080f * 0.35f + Random.Range(0f, 0.12f);
                b.velocity = new Vector2(Random.Range(-450f, 450f), Random.Range(350f, 750f));
                b.spin = Random.Range(-360f, 360f);
            }
            var chips = new List<Piece>();
            var broken = new bool[bricks.Count];
            for (float t = 0f; t < BreakTime + 0.5f; t += Time.unscaledDeltaTime)
            {
                float dt = Time.unscaledDeltaTime;
                for (int i = 0; i < bricks.Count; i++)
                {
                    var b = bricks[i];
                    if (t < b.delay) continue;
                    if (!broken[i]) { broken[i] = true; chips.AddRange(Chips(b)); b.rect.localScale = Vector3.one * 1.08f; }
                    b.velocity.y -= 2600f * dt;
                    b.rect.anchoredPosition += b.velocity * dt;
                    b.rect.Rotate(0f, 0f, b.spin * dt);
                    b.rect.localScale = Vector3.Lerp(b.rect.localScale, Vector3.one * 0.85f, dt * 4f);
                    float flash = Mathf.Clamp01(1f - (t - b.delay) / 0.08f);
                    b.image.color = Color.Lerp(b.color, Color.white, flash * 0.7f);
                }
                foreach (var c in chips)
                {
                    c.velocity.y -= 2600f * dt;
                    c.rect.anchoredPosition += c.velocity * dt;
                    c.rect.Rotate(0f, 0f, c.spin * dt);
                }
                yield return null;
            }
            instance = null;
            Busy = false;
            Destroy(gameObject);
        }

        /// <summary>Three small chips in the brick's own colour that fly out when it breaks.</summary>
        List<Piece> Chips(Piece b)
        {
            var list = new List<Piece>();
            for (int i = 0; i < 3; i++)
            {
                var img = new GameObject("Chip", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.rectTransform.SetParent(transform, false);
                img.sprite = BrickSprite;
                if (BrickSprite != null) img.type = Image.Type.Sliced;
                img.color = Color.Lerp(b.color, Color.black, Random.Range(0f, 0.25f));
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.sizeDelta = Vector2.one * Random.Range(26f, 44f);
                rt.anchoredPosition = b.rect.anchoredPosition + Random.insideUnitCircle * 60f;
                list.Add(new Piece { rect = rt, image = img, velocity = new Vector2(Random.Range(-700f, 700f), Random.Range(400f, 1000f)), spin = Random.Range(-720f, 720f) });
            }
            return list;
        }

        static float OutBounce(float x)
        {
            const float n = 7.5625f, d = 2.75f;
            if (x < 1f / d) return n * x * x;
            if (x < 2f / d) { x -= 1.5f / d; return n * x * x + 0.75f; }
            if (x < 2.5f / d) { x -= 2.25f / d; return n * x * x + 0.9375f; }
            x -= 2.625f / d; return n * x * x + 0.984375f;
        }
    }
}
