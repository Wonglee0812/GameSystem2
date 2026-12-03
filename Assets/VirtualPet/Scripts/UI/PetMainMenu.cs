using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WindPet.UI
{
    /// <summary>
    /// Start screen of Wind Pet (Wong, 2026-12-02): the lab in the background, the pet floating in the middle,
    /// the title and the PLAY / QUIT buttons. Everything bounces (title drops in with a bounce, buttons pop in,
    /// PetBounceButton keeps them bouncing). PLAY opens the game with the bubble transition (PetTransition).
    /// The scene is made by the menu "Wind Pet/Build Menu Scene"; this script only animates it.
    /// </summary>
    public class PetMainMenu : MonoBehaviour
    {
        public TMP_Text title;
        public Button play;
        public Button quit;
        [Tooltip("Pet model shown in the menu (only its visuals, no game scripts).")]
        public Transform pet;
        [Tooltip("Round sprite for the scene transition bubble.")]
        public Sprite bubble;
        [Tooltip("Scene loaded by PLAY (must be in the build list). Default VirtualPet.")]
        public string gameScene = "VirtualPet";
        [Tooltip("Pet float: metres up/down and seconds per cycle. Defaults 0.12 and 2.6.")]
        public float petBob = 0.12f, petCycle = 2.6f;

        Vector3 petHome;

        void Start()
        {
            Time.timeScale = 1f;
            if (bubble != null) PetTransition.Bubble = bubble;
            if (play != null) play.onClick.AddListener(Play);
            if (quit != null) quit.onClick.AddListener(Quit);
            // a web page can not close itself: no QUIT in the browser build
            if (quit != null && Application.platform == RuntimePlatform.WebGLPlayer) { quit.gameObject.SetActive(false); quit = null; }
            if (!PetTransition.Busy) PetTransition.Reveal();
            if (pet != null) petHome = pet.position;

            // intro: the title drops in and bounces, then squashes softly in a loop; the buttons pop in after it
            if (title != null)
            {
                var rt = title.rectTransform;
                Vector2 home = rt.anchoredPosition;
                rt.anchoredPosition = home + new Vector2(0f, 450f);
                DOTween.To(() => rt.anchoredPosition.y, y => rt.anchoredPosition = new Vector2(home.x, y), home.y, 0.9f)
                    .SetDelay(0.4f).SetEase(Ease.OutBounce).SetLink(title.gameObject);
                DOTween.Sequence()
                    .Append(rt.DOScale(new Vector3(1.06f, 0.94f, 1f), 0.5f).SetEase(Ease.InOutSine))
                    .Append(rt.DOScale(Vector3.one, 0.7f).SetEase(Ease.OutBounce))
                    .AppendInterval(0.8f)
                    .SetDelay(1.6f).SetLoops(-1).SetLink(title.gameObject);
            }
            int i = 0;
            foreach (var b in new[] { play, quit })
            {
                if (b == null) continue;
                b.transform.localScale = Vector3.zero;
                b.transform.DOScale(1f, 0.6f).SetDelay(1f + 0.15f * i++).SetEase(Ease.OutElastic).SetLink(b.gameObject);
            }
        }

        void Update()
        {
            if (pet == null) return;
            float t = Time.time * Mathf.PI * 2f / petCycle;
            pet.position = petHome + Vector3.up * Mathf.Sin(t) * petBob;
            pet.rotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.5f) * 12f, Mathf.Sin(t) * 3f);
        }

        void Play()
        {
            if (PetTransition.Busy) return;
            if (play != null) play.interactable = false;
            if (pet != null) pet.DOPunchScale(Vector3.one * 0.25f, 0.4f, 6, 0.6f);
            PetTransition.Load(gameScene);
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
