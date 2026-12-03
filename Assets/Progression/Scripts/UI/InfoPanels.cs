using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PokerTD.UI
{
    /// <summary>
    /// Two info screens like Balatro's "Run info" and deck view (Wong, 2026-11-25):
    /// - DECK: click the deck pile. All cards you own this run, one row per suit, A high first.
    ///   Cards in your hand or on a tower are grey; the white ones can still be drawn this turn.
    /// - POKER HANDS: click the COMBOS title. Level, chips x mult and lock of every hand.
    /// Same look as the Game Over screen: dark overlay, Action Comics title, Super Chips text,
    /// a BACK button in the Start Wave style. BACK (or Esc) closes it; a click outside does nothing
    /// (Wong 2026-11-25: only one way to close by mouse). The backdrop only dims the table.
    /// The overlays are built into the scene by "Poker TD/Build Info Panels"; this script fills them.
    /// The game pauses while a panel is open during a wave.
    /// </summary>
    public class InfoPanels : MonoBehaviour
    {
        public static InfoPanels Instance { get; private set; }

        [Tooltip("Overlay with the deck view (children: Window/Title, Window/Sub, Window/Body, Window/Info, Window/Back).")]
        public GameObject deckPanel;
        [Tooltip("Overlay with the poker hands table (same children).")]
        public GameObject handsPanel;
        [Tooltip("Settings overlay (Wong 2026-11-26): Window/Language/EN, Window/Language/VI, Window/Restart, Window/Menu, Window/Quit, Window/Back.")]
        public GameObject settingsPanel;
        [Tooltip("Gear button in the top right corner of the HUD that opens the settings.")]
        public Button settingsButton;
        [Tooltip("Scene for MAIN MENU (must be in the build list). Default PokerTD_Menu.")]
        public string menuScene = "PokerTD_Menu";

        [Header("Deck view")]
        [Tooltip("Card size in the deck view (canvas pixels at 1920x1080). Default 86 x 130.")]
        public Vector2 cardSize = new Vector2(86f, 130f);
        [Tooltip("Most width of one suit row; more cards overlap more. Default 1120.")]
        public float rowWidth = 1120f;
        [Tooltip("Gap between two suit rows. Default 14.")]
        public float rowGap = 14f;
        [Tooltip("Colour of a card that is in the hand or on a tower (grey, like Balatro).")]
        public Color usedCard = new Color(0.45f, 0.45f, 0.45f, 0.55f);
        [Tooltip("Seconds for the panel to fade in. Default 0.25.")]
        public float fadeTime = 0.25f;

        GameObject open;
        float timeScaleBefore = 1f;
        bool paused;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; Loc.Changed -= OnLanguage; }

        [Tooltip("Sorting order of the panels' own canvas, so they cover the hand and the build cards (other canvases). Default 500.")]
        public int sortingOrder = 500;

        void Start()
        {
            OnTop(deckPanel);
            OnTop(handsPanel);
            OnTop(settingsPanel);
            Hook(deckPanel);
            Hook(handsPanel);
            Hook(settingsPanel);
            HookSettings();
            if (deckPanel != null) deckPanel.SetActive(false);
            if (handsPanel != null) handsPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        /// <summary>The hand and the build cards live on other canvases: the panel gets its own canvas on top.</summary>
        void OnTop(GameObject panel)
        {
            if (panel == null) return;
            var c = panel.GetComponent<Canvas>();
            if (c == null) c = panel.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = sortingOrder;
            if (panel.GetComponent<GraphicRaycaster>() == null) panel.AddComponent<GraphicRaycaster>();
        }

        /// <summary>The BACK button closes the panel. The backdrop only blocks clicks to the table.</summary>
        void Hook(GameObject panel)
        {
            if (panel == null) return;
            var back = panel.transform.Find("Window/Back")?.GetComponent<Button>();
            if (back != null) { back.onClick.RemoveAllListeners(); back.onClick.AddListener(Close); }
            var bg = panel.GetComponent<Button>();
            if (bg != null) Destroy(bg);   // old builds closed on a backdrop click
            var img = panel.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
        }

        public bool IsOpen => open != null;

        public void ToggleDeck() { if (open == deckPanel) Close(); else Show(deckPanel, FillDeck); }
        public void ToggleHands() { if (open == handsPanel) Close(); else Show(handsPanel, FillHands); }
        public void ToggleSettings() { if (open == settingsPanel) Close(); else Show(settingsPanel, FillSettings); }

        // ---------- settings (Wong 2026-11-26): language, restart, main menu, quit ----------
        void HookSettings()
        {
            if (settingsButton != null)
            {
                UiKit.StyleButton(settingsButton, new Color(0.22f, 0.18f, 0.18f), 30f, 1.12f);
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(ToggleSettings);
                foreach (var img in settingsButton.GetComponentsInChildren<Image>(true))
                    if (img.name == "Icon") { img.sprite = UiKit.Icon("gear"); img.color = UiKit.Cream; img.transform.SetAsLastSibling(); }
                foreach (var t in settingsButton.GetComponentsInChildren<TMP_Text>(true)) t.gameObject.SetActive(false);   // icon only
            }
            if (settingsPanel == null) return;
            var w = settingsPanel.transform.Find("Window");
            Wire(w, "Language/EN", UiKit.Blue, () => Loc.Set(Loc.English));
            Wire(w, "Language/VI", UiKit.Blue, () => Loc.Set(Loc.Vietnamese));
            Wire(w, "Restart", UiKit.Orange, Restart);
            Wire(w, "Menu", UiKit.Orange, MainMenu);
            Wire(w, "Quit", UiKit.Red, Quit);
            // a web page can not close itself: no QUIT in the browser build (same as the start menu)
            if (Application.platform == RuntimePlatform.WebGLPlayer) w.Find("Quit")?.gameObject.SetActive(false);
            Loc.Changed += OnLanguage;
        }

        void Wire(Transform w, string path, Color color, UnityEngine.Events.UnityAction act)
        {
            var b = w != null ? w.Find(path)?.GetComponent<Button>() : null;
            if (b == null) return;
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(act);
            b.interactable = true;
            var colors = b.colors; colors.normalColor = color; colors.selectedColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f); colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
            b.colors = colors;
        }

        void OnLanguage() { if (open == settingsPanel) FillSettings(settingsPanel.transform.Find("Window")); }

        /// <summary>The button of the chosen language is gold; the other one is dark.</summary>
        void FillSettings(Transform win)
        {
            if (win == null) return;
            foreach (var code in new[] { Loc.English, Loc.Vietnamese })
            {
                var b = win.Find("Language/" + code.ToUpper())?.GetComponent<Button>();
                if (b == null) continue;
                bool on = Loc.Code == code;
                var c = on ? UiKit.Gold : new Color(0.3f, 0.26f, 0.26f);
                var colors = b.colors; colors.normalColor = colors.selectedColor = c;
                colors.highlightedColor = Color.Lerp(c, Color.white, 0.15f); colors.pressedColor = Color.Lerp(c, Color.black, 0.15f);
                b.colors = colors;
            }
        }

        void LeaveScene(string scene)
        {
            if (SceneFader.Busy) return;
            if (paused) { Time.timeScale = timeScaleBefore; paused = false; }
            Time.timeScale = 1f;
            Enemy.All.Clear(); Tower.All.Clear(); BuffMachine.ResetAll();
            SceneFader.Load(scene);
        }

        void Restart() => LeaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        void MainMenu() => LeaveScene(menuScene);

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        [Header("Dissolve (open / close)")]
        [Tooltip("Seconds for a panel to burn in when it opens. Default 0.45.")]
        public float dissolveIn = 0.45f;
        [Tooltip("Seconds for a panel to burn away when it closes. Default 0.35.")]
        public float dissolveOut = 0.35f;

        Material dissolveMat;
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        Tween dissolveTween;
        GameObject closing;

        /// <summary>The game's dissolve for UI (Resources/M_UIDissolve, shader PokerTD/UIDissolve). One material for
        /// all images of the open panel, so they burn as one piece. Null when the asset is missing (then: fade).</summary>
        Material DissolveMat
        {
            get
            {
                if (dissolveMat == null)
                {
                    var src = Resources.Load<Material>("M_UIDissolve");
                    if (src != null) dissolveMat = new Material(src);
                }
                return dissolveMat;
            }
        }

        void Show(GameObject panel, System.Action<Transform> fill)
        {
            var game = TDGame.Instance;
            if (panel == null || game == null || game.Current == TDGame.Phase.GameOver) return;
            if (open != null) Close();
            FinishClosing();
            if (combosPivot != null && combosHover) { combosHover = false; combosPivot.DOKill(true); combosPivot.localScale = combosScale; }
            open = panel;
            panel.SetActive(true);
            OnTop(panel);   // Unity drops overrideSorting set while the canvas was inactive: set it again
            panel.transform.SetAsLastSibling();
            var win = panel.transform.Find("Window");
            fill(win);
            UiKit.HideTip();
            if (game.Current == TDGame.Phase.Wave && !paused) { timeScaleBefore = Time.timeScale; Time.timeScale = 0f; paused = true; }
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = group.blocksRaycasts = true;
            Burn(panel, 1f, 0f, dissolveIn, null);
            if (win != null)
            {
                win.localScale = Vector3.one * 0.94f;
                win.DOScale(1f, dissolveIn).SetEase(Ease.OutBack).SetUpdate(true).SetLink(panel);
            }
        }

        public void Close()
        {
            if (open == null) return;
            var panel = open;
            open = null;
            if (paused) { Time.timeScale = timeScaleBefore; paused = false; }
            var group = panel.GetComponent<CanvasGroup>();
            if (group != null) group.interactable = group.blocksRaycasts = false;   // no clicks while it burns away
            closing = panel;
            Burn(panel, 0f, 1f, dissolveOut, () => { panel.SetActive(false); if (closing == panel) closing = null; });
        }

        /// <summary>A panel that is still burning away is hidden at once (another panel opens).</summary>
        void FinishClosing()
        {
            if (closing == null) return;
            dissolveTween?.Kill();
            closing.SetActive(false);
            closing = null;
        }

        /// <summary>The dissolve: every image in the window burns along one screen-space noise; the texts fade
        /// with it (TMP has its own shader) and the backdrop fades. from/to: 0 = whole, 1 = gone.</summary>
        void Burn(GameObject panel, float from, float to, float time, System.Action done)
        {
            dissolveTween?.Kill();
            var mat = DissolveMat;
            var win = panel.transform.Find("Window");
            if (mat != null && win != null)
                foreach (var img in win.GetComponentsInChildren<Image>(true))
                    if (img.material != mat && img.color.a > 0.001f) img.material = mat;   // skip invisible hit boxes
            var texts = win != null ? win.GetComponentsInChildren<TMP_Text>(true) : new TMP_Text[0];
            var bg = panel.GetComponent<Image>();
            if (bg != null && backdropAlpha < 0f) backdropAlpha = bg.color.a;
            float d = from;
            System.Action<float> apply = v =>
            {
                d = v;
                if (mat != null) mat.SetFloat(DissolveId, v);
                else { var g = panel.GetComponent<CanvasGroup>(); if (g != null) g.alpha = 1f - v; }
                foreach (var t in texts) if (t != null) t.alpha = Mathf.Clamp01(1f - v * 1.4f);
                if (bg != null) { var c = bg.color; c.a = backdropAlpha * (1f - v); bg.color = c; }
            };
            apply(from);
            dissolveTween = DOTween.To(() => d, apply.Invoke, to, time).SetEase(to > from ? Ease.InQuad : Ease.OutQuad)
                .SetUpdate(true).SetLink(panel).OnComplete(() => done?.Invoke());
        }

        float backdropAlpha = -1f;

        void Update()
        {
            var game = TDGame.Instance;
            if (game == null) return;
            if (open != null)
            {
                if (game.Current == TDGame.Phase.GameOver) { Close(); return; }
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
                return;
            }
            ClickCombosTitle();
        }

        // ---------- COMBOS title on the 3D HUD ----------
        WorldHud worldHud;
        TMP_Text combosTitle;

        bool combosHover;

        /// <summary>The COMBOS title works like a button: it grows and punches on hover (PolishButton feel,
        /// Wong 2026-11-25) and a click opens the POKER HANDS panel.</summary>
        void ClickCombosTitle()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (combosTitle == null)
            {
                if (worldHud == null) worldHud = FindFirstObjectByType<WorldHud>();
                if (worldHud == null || worldHud.combos == null) return;
                var t = worldHud.combos.transform.parent.Find("COMBOS");
                combosTitle = t != null ? t.GetComponent<TMP_Text>() : null;
                if (combosTitle == null) return;
                // the label is left-aligned in a wide box: grow it around the middle of the word, not the box
                combosTitle.ForceMeshUpdate();
                var pivot = new GameObject("ComboTitleHover").transform;
                pivot.SetParent(t.parent, false);
                pivot.position = t.TransformPoint(combosTitle.textBounds.center);
                pivot.rotation = t.rotation;
                t.SetParent(pivot, true);
                combosPivot = pivot;
                combosScale = pivot.localScale;
            }
            var cam = Camera.main;
            bool over = cam != null && TMP_TextUtilities.IsIntersectingRectTransform(combosTitle.rectTransform, mouse.position.ReadValue(), cam);
            var tr = combosPivot;
            if (over != combosHover)
            {
                combosHover = over;
                tr.DOKill(true);
                if (over)
                {
                    tr.DOScale(combosScale * hoverScale, 0.2f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(tr.gameObject);
                    tr.DOPunchRotation(Vector3.forward * 5f, 0.15f, 20, 1f).SetUpdate(true).SetLink(tr.gameObject);
                }
                else tr.DOScale(combosScale, 0.15f).SetUpdate(true).SetLink(tr.gameObject);
            }
            if (over && mouse.leftButton.wasReleasedThisFrame)
            {
                tr.DOKill(true);
                tr.DOPunchScale(combosScale * -0.12f, 0.2f, 6, 0.6f).SetUpdate(true).SetLink(tr.gameObject);
                ToggleHands();
            }
        }

        Vector3 combosScale = Vector3.one;
        Transform combosPivot;
        [Header("COMBOS title (3D HUD)")]
        [Tooltip("Scale of the COMBOS title on hover, like the buttons (PolishButton 1.1). Default 1.1.")]
        public float hoverScale = 1.1f;

        // ---------- deck ----------
        static readonly Suit[] SuitRows = { Suit.Spades, Suit.Hearts, Suit.Clubs, Suit.Diamonds };   // Balatro's order

        void FillDeck(Transform win)
        {
            var game = TDGame.Instance;
            var deck = game.Hand.Deck;
            var title = win.Find("Title")?.GetComponent<TMP_Text>();
            var sub = win.Find("Sub")?.GetComponent<TMP_Text>();
            var body = win.Find("Body") as RectTransform;
            var info = win.Find("Info")?.GetComponent<TMP_Text>();
            if (title != null) title.text = Loc.T("ui.deck.title", "DECK");
            if (sub != null) sub.text = Loc.T("deck.left", "{0} of {1} cards left to draw", $"<color=#FFC640>{deck.Count}</color>", deck.Size);
            if (body == null) return;
            for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);

            // what is left to draw: count each card (a dyed deck can hold two of the same card)
            var left = new Dictionary<Card, int>();
            foreach (var c in deck.Pile) left[c] = left.TryGetValue(c, out int n) ? n + 1 : 1;

            // the 4 suit rows always fit the body, centred in it
            float h = Mathf.Min(cardSize.y, (body.rect.height - rowGap * 3f) / 4f);
            var size = new Vector2(h * cardSize.x / cardSize.y, h);
            const float labelW = 170f;
            float width = Mathf.Min(rowWidth, body.rect.width - labelW);
            float top = -(body.rect.height - (h * 4f + rowGap * 3f)) * 0.5f;
            float y = top;
            int aces = 0, faces = 0, numbers = 0, k = 0;
            foreach (var suit in SuitRows)
            {
                var row = new List<Card>();
                foreach (var c in deck.Owned) if (c.suit == suit) row.Add(c);
                row.Sort((a, b) => b.rank.CompareTo(a.rank));
                int inPile = 0;
                foreach (var c in row) if (left.TryGetValue(c, out int n) && n > 0) inPile++;
                var label = UiKit.NewText(body, suit + "Count", UiKit.Number, 30f, IsRed(suit) ? new Color(1f, 0.45f, 0.4f) : UiKit.Cream);
                UiKit.SetFont(label, UiKit.ForLanguage(UiKit.Number), 0.2f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0f, 1f);
                label.rectTransform.anchoredPosition = new Vector2(0f, y);
                label.rectTransform.sizeDelta = new Vector2(labelW - 10f, h);
                label.text = $"{Loc.T("suit.name." + (int)suit, suit.ToString()).ToUpper()}\n<size=80%><color=#FFFFFF>{inPile}</color> / {row.Count}</size>";

                float step = row.Count > 1 ? Mathf.Min(size.x + 6f, (width - size.x) / (row.Count - 1)) : 0f;
                float x0 = labelW + (width - (step * (row.Count - 1) + size.x)) * 0.5f;   // centre the row
                for (int i = 0; i < row.Count; i++)
                {
                    var c = row[i];
                    bool drawable = left.TryGetValue(c, out int n) && n > 0;
                    if (drawable) left[c] = n - 1;
                    PanelCard.Create(body, CardArt.Face(c), drawable ? Color.white : usedCard, size, new Vector2(x0 + i * step, y), 0.05f + k++ * 0.008f);
                    if (c.rank == 14) aces++; else if (c.rank >= 11) faces++; else numbers++;
                }
                y -= size.y + rowGap;
            }
            if (info != null)
                info.text = $"<color=#BBA88F>{Loc.T("deck.grey", "Grey = in your hand or on a tower.")}</color>     {Loc.T("deck.aces", "Aces")} <color=#FFFFFF>{aces}</color>     {Loc.T("deck.faces", "Face cards")} <color=#FFFFFF>{faces}</color>     {Loc.T("deck.numbers", "Numbers")} <color=#FFFFFF>{numbers}</color>";
        }

        static bool IsRed(Suit s) => s == Suit.Hearts || s == Suit.Diamonds;

        // ---------- poker hands ----------
        [Header("Poker hands table")]
        [Tooltip("Column centres / edges as parts of the body width: name (left edge), level, chips (right edge), x, mult (left edge), status.")]
        public float colName = 0.03f, colLevel = 0.44f, colChips = 0.66f, colTimes = 0.69f, colMult = 0.72f, colStatus = 0.89f;
        [Tooltip("Font size of a table row. Default 32.")]
        public float rowFont = 32f;
        [Tooltip("Gap between two rows (pixels). Default 6.")]
        public float rowSpacing = 6f;

        void FillHands(Transform win)
        {
            var game = TDGame.Instance;
            var title = win.Find("Title")?.GetComponent<TMP_Text>();
            var sub = win.Find("Sub")?.GetComponent<TMP_Text>();
            var body = win.Find("Body") as RectTransform;
            var info = win.Find("Info")?.GetComponent<TMP_Text>();
            if (title != null) title.text = Loc.T("ui.hands.title", "POKER HANDS");
            if (sub != null) sub.text = Loc.T("hands.sub", "Level, chips and mult of every hand");
            if (body == null) return;
            for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);

            bool cardsOnTowers = Tower.All.Exists(x => x != null && x.HasCard);
            var best = cardsOnTowers && (game.Current == TDGame.Phase.Deploy || game.Current == TDGame.Phase.Wave) ? game.BestReachableHand : (HandType)(-1);
            // 1 header + 9 hands, spread over the whole body height (no empty space at the bottom)
            int rows = 10;
            float rh = (body.rect.height - rowSpacing * (rows - 1)) / rows;
            float y = 0f;
            Row(body, y, rh, -1, false, false);
            Cell(body, "Header", Loc.T("hands.col.hand", "HAND"), colName, y, rh, TextAlignmentOptions.MidlineLeft, 0.8f, new Color(0.73f, 0.66f, 0.56f));
            Cell(body, "Header", Loc.T("hands.col.level", "LEVEL"), colLevel, y, rh, TextAlignmentOptions.Midline, 0.8f, new Color(0.73f, 0.66f, 0.56f));
            Cell(body, "Header", "CHIPS  X  MULT", colTimes, y, rh, TextAlignmentOptions.Midline, 0.8f, new Color(0.73f, 0.66f, 0.56f));
            y -= rh + rowSpacing;
            int r = 0;
            for (int h = (int)HandType.StraightFlush; h >= 0; h--, r++)
            {
                var hand = (HandType)h;
                var s = game.config.Stats(hand);
                int lvl = game.Level(hand);
                float chips = s.chips * (1f + s.chipsPerLevel * (lvl - 1));
                bool locked = !game.IsUnlocked(hand);
                bool isBest = !locked && hand == best;
                Row(body, y, rh, r, locked, isBest);
                Color dim = new Color(0.54f, 0.5f, 0.45f);
                Cell(body, hand + "Name", HandEvaluator.Name(hand), colName, y, rh, TextAlignmentOptions.MidlineLeft, 1f, locked ? dim : UiKit.Cream);
                Cell(body, hand + "Level", Loc.T("combo.level", "lvl {0}", lvl), colLevel, y, rh, TextAlignmentOptions.Midline, 1f, locked ? dim : UiKit.Gold);
                Cell(body, hand + "Chips", $"{chips:0}", colChips, y, rh, TextAlignmentOptions.MidlineRight, 1f, locked ? dim : new Color(0.31f, 0.66f, 1f));
                Cell(body, hand + "X", "x", colTimes, y, rh, TextAlignmentOptions.Midline, 1f, locked ? dim : UiKit.Cream);
                Cell(body, hand + "Mult", $"{s.mult:0.#}", colMult, y, rh, TextAlignmentOptions.MidlineLeft, 1f, locked ? dim : new Color(1f, 0.35f, 0.31f));
                if (locked) Cell(body, hand + "Status", Loc.T("hands.locked", "LOCKED"), colStatus, y, rh, TextAlignmentOptions.Midline, 0.85f, new Color(1f, 0.44f, 0.38f));
                else if (isBest) Cell(body, hand + "Status", Loc.T("hands.best", "BEST NOW"), colStatus, y, rh, TextAlignmentOptions.Midline, 0.85f, new Color(0.49f, 0.88f, 0.54f));
                y -= rh + rowSpacing;
            }
            if (info != null)
                info.text = "<color=#BBA88F>" + Loc.T("hands.info", "Locked hands burst as High Card. Hand Level cards in the shop add chips. Buff machines come on top.") + "</color>";
        }

        /// <summary>Background strip of one table row (rounded pill, like Balatro's run info). r = -1: header (no strip).</summary>
        void Row(RectTransform body, float y, float h, int r, bool locked, bool best)
        {
            if (r < 0) return;
            Color c = best ? new Color(0.49f, 0.88f, 0.54f, 0.16f) : new Color(1f, 1f, 1f, r % 2 == 0 ? 0.07f : 0.035f);
            var img = UiKit.NewImage(body, "Row", UiKit.Pill, c, true);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, y - h); rt.offsetMax = new Vector2(0f, y);
            rt.localScale = new Vector3(1f, 0f, 1f);
            rt.DOScaleY(1f, 0.25f).SetDelay(0.03f * r).SetEase(Ease.OutBack).SetUpdate(true).SetLink(img.gameObject);
        }

        /// <summary>One text cell; x is a part of the body width (left edge, centre or right edge by 'align').</summary>
        void Cell(RectTransform body, string name, string text, float x, float y, float h, TextAlignmentOptions align, float scale, Color color)
        {
            var t = UiKit.NewText(body, name, UiKit.Number, rowFont * scale, color);
            UiKit.SetFont(t, UiKit.ForLanguage(UiKit.Number), 0.2f);   // Vietnamese letters (Potta One)
            t.alignment = align;
            t.text = text;
            var rt = t.rectTransform;
            float px = (align == TextAlignmentOptions.MidlineLeft) ? 0f : (align == TextAlignmentOptions.MidlineRight) ? 1f : 0.5f;
            rt.anchorMin = rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(px, 1f);
            rt.sizeDelta = new Vector2(360f, h);
            rt.anchoredPosition = new Vector2(0f, y);
        }
    }
}
