using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BrickPanic
{
    /// <summary>
    /// Start screen of Brick Panic (Wong, 2026-12-02). The island builds itself in the background while the
    /// camera circles it slowly, and a small Lego tower drops onto it brick by brick. PLAY breaks the tower
    /// with the signature brick break, then the brick wall (BrickTransition) closes the screen and the game loads.
    /// The scene is made by the menu "Brick Panic/Build Menu Scene"; this script only animates it.
    /// </summary>
    public class BPMainMenu : MonoBehaviour
    {
        [Tooltip("Big title text.")]
        public TMP_Text title;
        public Button play;
        public Button quit;
        [Tooltip("UI theme (brick sprite for the scene transition).")]
        public BPTheme theme;
        [Tooltip("Scene loaded by PLAY (must be in the build list). Default BrickPanic_Main.")]
        public string gameScene = "BrickPanic_Main";

        [Header("Background")]
        [Tooltip("The island generator (the tower is placed on it after it is built).")]
        public MapGenerator map;
        [Tooltip("Camera that circles the island.")]
        public Transform cameraRig;
        [Tooltip("Degrees per second the camera turns around the island. Default 4.")]
        public float orbitSpeed = 4f;
        [Tooltip("Camera distance and height as a share of the game camera's (closer = bigger island). Default 0.72.")]
        public float cameraZoom = 0.72f;
        [Tooltip("Shapes for the tower (big bricks look best).")]
        public ShapeDef[] towerShapes;
        [Tooltip("Material of the tower bricks (plastic, tinted per brick).")]
        public MaterialDef towerMaterial;
        [Tooltip("Number of brick layers in the tower. Default 9.")]
        public int towerLayers = 9;
        [Tooltip("Cell of the island where the tower stands, as a fraction of the island size (0-1). Default (0.5, 0.36).")]
        public Vector2 towerCell = new Vector2(0.5f, 0.36f);

        static readonly Color[] Lego =
        {
            new Color(0.9f, 0.2f, 0.18f), new Color(1f, 0.78f, 0.12f), new Color(0.18f, 0.48f, 0.95f),
            new Color(0.22f, 0.72f, 0.38f), new Color(1f, 0.5f, 0.15f), new Color(0.97f, 0.95f, 0.9f),
        };

        readonly List<Block> tower = new List<Block>();
        Vector3 pivot;
        float camDistance, camHeight, camAngle;
        bool leaving;

        void Start()
        {
            Time.timeScale = 1f;
            if (theme != null) BrickTransition.BrickSprite = theme.button;
            if (play != null) play.onClick.AddListener(Play);
            if (quit != null) quit.onClick.AddListener(Quit);
            // a web page can not close itself: no QUIT in the browser build
            if (quit != null && Application.platform == RuntimePlatform.WebGLPlayer) { quit.gameObject.SetActive(false); quit = null; }
            if (!BrickTransition.Busy) BrickTransition.Reveal();

            if (cameraRig != null)
            {
                Vector3 p = cameraRig.position;
                pivot = map != null ? map.transform.position : Vector3.zero;
                Vector3 flat = new Vector3(p.x - pivot.x, 0f, p.z - pivot.z);
                camDistance = flat.magnitude * cameraZoom;
                camHeight = (p.y - pivot.y) * cameraZoom;
                camAngle = Mathf.Atan2(flat.z, flat.x) * Mathf.Rad2Deg;
            }

            // intro: the title drops in with a squash, then the buttons pop in
            if (title != null)
            {
                var rt = title.rectTransform;
                Vector2 home = rt.anchoredPosition;
                rt.anchoredPosition = home + new Vector2(0f, 500f);
                DOTween.To(() => rt.anchoredPosition.y, y => rt.anchoredPosition = new Vector2(home.x, y), home.y, 0.7f)
                    .SetDelay(0.5f).SetEase(Ease.OutBounce).SetLink(title.gameObject);
                rt.DOPunchScale(new Vector3(0.12f, -0.12f, 0f), 0.35f, 6, 0.5f).SetDelay(0.95f).SetLink(title.gameObject);
            }
            int i = 0;
            foreach (var b in new[] { play, quit })
            {
                if (b == null) continue;
                b.transform.localScale = Vector3.zero;
                b.transform.DOScale(1f, 0.4f).SetDelay(1.1f + 0.12f * i++).SetEase(Ease.OutBack).SetLink(b.gameObject);
            }
            StartCoroutine(BuildTower());
        }

        void Update()
        {
            if (cameraRig == null || leaving) return;
            camAngle += orbitSpeed * Time.deltaTime;
            float a = camAngle * Mathf.Deg2Rad;
            cameraRig.position = pivot + new Vector3(Mathf.Cos(a) * camDistance, camHeight, Mathf.Sin(a) * camDistance);
            cameraRig.LookAt(pivot + Vector3.up * 2f);
        }

        /// <summary>Waits for the island build-in, then drops the tower bricks one by one (running bond, random colours).</summary>
        IEnumerator BuildTower()
        {
            if (map == null || towerShapes == null || towerShapes.Length == 0 || towerMaterial == null) yield break;
            while (map.Layers == null) yield return null;
            yield return null;
            while (MapBuildIn.Busy) yield return null;
            int ci = Mathf.Clamp(Mathf.RoundToInt(map.size * towerCell.x), 0, map.size - 1);
            int cj = Mathf.Clamp(Mathf.RoundToInt(map.size * towerCell.y), 0, map.size - 1);
            Vector3 c = map.CellCentre(ci, cj);
            float y = map.TopY(ci, cj);
            var parent = new GameObject("MenuTower").transform;
            int colour = Random.Range(0, Lego.Length);
            for (int layer = 0; layer < towerLayers && !leaving; layer++)
            {
                // two 2x4 bricks side by side make a 4x4 layer; the next layer turns 90 degrees (like a real Lego tower)
                var shape = towerShapes[layer % towerShapes.Length];
                int turns = layer % 2;
                Vector3 side = (turns == 0 ? Vector3.right : Vector3.forward) * shape.BodySize.x * 0.5f;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 at = new Vector3(c.x, y, c.z) + (k == 0 ? -side : side);
                    var b = BlockFactory.Create(shape, towerMaterial, at + Vector3.up * 14f, turns, parent, Lego[colour++ % Lego.Length]);
                    tower.Add(b);
                    b.transform.DOMove(at, 0.35f).SetEase(Ease.InQuad).SetLink(b.gameObject)
                        .OnComplete(() => { BrickFx.Land(at, 2f); b.transform.DOPunchScale(new Vector3(0.15f, -0.2f, 0.15f), 0.25f, 5, 0.5f).SetLink(b.gameObject); });
                    yield return new WaitForSeconds(0.12f);
                }
                y += shape.Height;
            }
        }

        void Play()
        {
            if (leaving || BrickTransition.Busy) return;
            StartCoroutine(Leave());
        }

        /// <summary>The tower breaks from the top down (the game's brick break), the title shakes, then the wall closes.</summary>
        IEnumerator Leave()
        {
            leaving = true;
            if (play != null) play.interactable = false;
            if (quit != null) quit.interactable = false;
            if (title != null) title.rectTransform.DOShakeAnchorPos(0.6f, new Vector2(18f, 12f), 20);
            for (int i = tower.Count - 1; i >= 0; i--)
            {
                var b = tower[i];
                if (b == null) continue;
                b.transform.DOKill();
                BrickFx.Break(b, 1.3f);
                Destroy(b.gameObject);
                yield return new WaitForSeconds(0.07f);
            }
            yield return new WaitForSeconds(0.25f);
            BrickTransition.Load(gameScene);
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
