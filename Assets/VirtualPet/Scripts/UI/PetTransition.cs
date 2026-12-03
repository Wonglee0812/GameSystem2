using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WindPet.UI
{
    /// <summary>
    /// Scene change for Wind Pet (Wong, 2026-12-02), in the same bouncy style as the buttons: a big soft bubble
    /// in the lab's teal grows from the middle with a bounce until it covers the screen, the scene loads behind it,
    /// then the bubble shrinks away with a small bounce. Own canvas above everything; survives the scene load.
    /// </summary>
    public class PetTransition : MonoBehaviour
    {
        public static bool Busy { get; private set; }
        /// <summary>Round sprite for the bubble. Set by the menu; empty = a square (still covers the screen).</summary>
        public static Sprite Bubble;
        static readonly Color Cover = new Color(0.62f, 0.9f, 0.88f, 1f);

        const float GrowTime = 0.6f, ShrinkTime = 0.7f, Full = 3000f;
        static PetTransition instance;
        RectTransform circle;

        public static void Load(string scene)
        {
            if (Busy) return;
            var t = Make(0f);
            t.StartCoroutine(t.LoadRoutine(scene));
        }

        /// <summary>Only the second half (the first scene of the game opens out of the bubble).</summary>
        public static void Reveal()
        {
            if (Busy) return;
            var t = Make(Full);
            t.StartCoroutine(t.Shrink(0.15f));
        }

        static PetTransition Make(float size)
        {
            if (instance != null) return instance;
            var go = new GameObject("PetTransition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var img = new GameObject("Bubble", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(go.transform, false);
            img.sprite = Bubble;
            img.color = Cover;
            img.raycastTarget = true;   // no clicks during the change
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = Vector2.one * size;
            var t = go.AddComponent<PetTransition>();
            t.circle = img.rectTransform;
            instance = t;
            return t;
        }

        IEnumerator LoadRoutine(string scene)
        {
            Busy = true;
            for (float t = 0f; t < GrowTime; t += Time.unscaledDeltaTime)
            {
                circle.sizeDelta = Vector2.one * Full * OutBack(t / GrowTime);
                yield return null;
            }
            circle.sizeDelta = Vector2.one * Full;
            DG.Tweening.DOTween.KillAll();
            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone) yield return null;
            yield return null;
            yield return Shrink(0f);
        }

        IEnumerator Shrink(float wait)
        {
            Busy = true;
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            for (float t = 0f; t < ShrinkTime; t += Time.unscaledDeltaTime)
            {
                circle.sizeDelta = Vector2.one * Full * (1f - InBack(t / ShrinkTime));
                yield return null;
            }
            instance = null;
            Busy = false;
            Destroy(gameObject);
        }

        static float OutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; x -= 1f; return 1f + c3 * x * x * x + c1 * x * x; }
        // dips below 0 first: the bubble swells a little before it shrinks (the bounce)
        static float InBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; return c3 * x * x * x - c1 * x * x; }
    }
}
