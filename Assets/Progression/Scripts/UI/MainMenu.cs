using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PokerTD.UI
{
    /// <summary>
    /// Start screen for the playtest build (Wong, 2026-11-25): the game's ink background, the title,
    /// PLAY and QUIT. PLAY goes to the game with the dissolve (SceneFader). The scene is made by
    /// "Poker TD/Build Menu Scene"; this script only styles and animates it.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public TMP_Text title;
        public Button play;
        public Button quit;
        [Tooltip("Scene loaded by PLAY (must be in the build list). Default PokerTD.")]
        public string gameScene = "PokerTD";
        [Tooltip("Title float: pixels up/down and seconds per cycle. Defaults 10 and 2.4.")]
        public float titleBob = 10f, titleCycle = 2.4f;

        void Start()
        {
            if (play != null) { UiKit.StyleButton(play, UiKit.Orange, 40f, 1.1f); play.onClick.AddListener(Play); }
            if (quit != null) { UiKit.StyleButton(quit, UiKit.Red, 32f, 1.1f); quit.onClick.AddListener(Quit); }
            // a web page can not close itself: no QUIT in the browser build
            if (quit != null && Application.platform == RuntimePlatform.WebGLPlayer) { quit.gameObject.SetActive(false); quit = null; }
            // Vietnamese (Wong 2026-11-26): the language chosen in game is saved and used here too
            if (play != null) LocLabel.Ensure(play.GetComponentInChildren<TMP_Text>(true), "menu.play", "PLAY");
            if (quit != null) LocLabel.Ensure(quit.GetComponentInChildren<TMP_Text>(true), "ui.quit", "QUIT");
            if (!SceneFader.Busy) SceneFader.Reveal();   // the first screen also burns in

            // intro: the title drops in, the buttons pop in after it
            if (title != null)
            {
                var rt = title.rectTransform;
                Vector2 home = rt.anchoredPosition;
                rt.localScale = Vector3.one * 1.6f;
                rt.DOScale(1f, 0.6f).SetDelay(0.25f).SetEase(Ease.OutBack).SetLink(title.gameObject);
                DOTween.To(() => rt.anchoredPosition.y, y => rt.anchoredPosition = new Vector2(home.x, y), home.y + titleBob, titleCycle * 0.5f).SetDelay(0.9f).SetEase(Ease.InOutSine)
                  .SetLoops(-1, LoopType.Yoyo).SetLink(title.gameObject);
            }
            int i = 0;
            foreach (var b in new[] { play, quit })
            {
                if (b == null) continue;
                b.transform.localScale = Vector3.zero;
                b.transform.DOScale(1f, 0.4f).SetDelay(0.6f + 0.12f * i++).SetEase(Ease.OutBack).SetLink(b.gameObject);
            }
        }

        void Play()
        {
            if (SceneFader.Busy) return;
            SceneFader.Load(gameScene);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
