using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PokerTD.UI
{
    /// <summary>
    /// Scene change with the game's dissolve (Wong, 2026-11-25): a dark screen burns in over the old scene
    /// (UI dissolve, Resources/M_UIDissolve), the new scene loads behind it, then the screen burns away.
    /// Lives on its own canvas above everything and survives the scene load. Unscaled time.
    /// Without the material it simply fades.
    /// </summary>
    public class SceneFader : MonoBehaviour
    {
        public static bool Busy { get; private set; }

        const float CoverTime = 0.5f, RevealTime = 0.7f;
        static readonly Color Cover = new Color(0.1f, 0.06f, 0.05f, 1f);   // dark ink, like the backdrop of the game
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        Image image;
        Material mat;

        /// <summary>Burns the screen in, loads the scene, burns the screen away.</summary>
        public static void Load(string scene)
        {
            if (Busy) return;
            Make().StartCoroutine(Make_Load(scene));
        }

        /// <summary>Only the second half: the screen starts covered and burns away (first scene of the game).</summary>
        public static void Reveal()
        {
            var f = Make();
            f.StartCoroutine(f.Burn(0f, 1f, RevealTime, true));
        }

        static SceneFader instance;

        static SceneFader Make()
        {
            if (instance != null) return instance;
            var go = new GameObject("SceneFader", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var f = go.AddComponent<SceneFader>();
            var img = new GameObject("Cover", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(go.transform, false);
            img.rectTransform.anchorMin = Vector2.zero; img.rectTransform.anchorMax = Vector2.one;
            img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;
            img.color = Cover;
            img.raycastTarget = true;   // no clicks during the change
            var src = Resources.Load<Material>("M_UIDissolve");
            if (src != null) { f.mat = new Material(src); img.material = f.mat; }
            f.image = img;
            instance = f;
            return f;
        }

        static IEnumerator Make_Load(string scene)
        {
            Busy = true;
            var f = instance;
            yield return f.Burn(1f, 0f, CoverTime, false);   // burn in: the screen is covered
            DOTween.KillAll();                               // old scene tweens must not run on destroyed objects
            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone) yield return null;
            yield return null;                               // one frame for the new scene's Start
            yield return f.Burn(0f, 1f, RevealTime, true);
            Busy = false;
        }

        /// <summary>from/to: 0 = covered, 1 = gone. 'end' destroys the fader at the end.</summary>
        IEnumerator Burn(float from, float to, float time, bool end)
        {
            image.gameObject.SetActive(true);
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                Set(Mathf.Lerp(from, to, Ease(t / time, to > from)));
                yield return null;
            }
            Set(to);
            if (end) { instance = null; Destroy(gameObject); }
        }

        static float Ease(float x, bool outward) => outward ? x * x : 1f - (1f - x) * (1f - x);

        void Set(float d)
        {
            if (mat != null) mat.SetFloat(DissolveId, d);
            else { var c = Cover; c.a = 1f - d; image.color = c; }
        }
    }
}
