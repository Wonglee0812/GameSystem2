using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokerTD.UI
{
    /// <summary>
    /// A card in the DECK panel with the same feel as a card in the hand (CardView), Wong 2026-11-25:
    /// it pops in, floats a little (bob and sway), and on hover grows, punches, comes to the front and
    /// tilts towards the pointer (CardPerspective), with a soft shadow under it. Unscaled time, so it
    /// also moves while the game is paused during a wave.
    /// </summary>
    public class PanelCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Scale when the pointer is on the card. Default 1.18.")]
        public float hoverScale = 1.18f;
        [Tooltip("Idle float: pixels up/down and degrees of sway. Defaults 2 and 1.2.")]
        public float idleBob = 2f, idleSway = 1.2f;
        [Tooltip("Degrees of tilt per pixel between the pointer and the card centre, and the most tilt. Defaults 0.35 and 22.")]
        public float hoverTilt = 0.35f, maxTilt = 22f;

        RectTransform root, body, shadow;
        CardPerspective perspective;
        Vector2 tilt;
        float phase;
        bool hovering;
        int sibling;

        /// <summary>Makes a card under 'parent' at 'pos' (top-left anchor), size 'size'. tint grey = not in the pile.</summary>
        public static PanelCard Create(RectTransform parent, Sprite face, Color tint, Vector2 size, Vector2 pos, float delay)
        {
            var go = new GameObject(face != null ? face.name : "Card", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos + new Vector2(size.x * 0.5f, -size.y * 0.5f);
            var hit = go.GetComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);   // invisible hit box, so hovering works on the whole card
            var c = go.AddComponent<PanelCard>();
            c.Build(face, tint, size, delay);
            return c;
        }

        void Build(Sprite face, Color tint, Vector2 size, float delay)
        {
            root = (RectTransform)transform;
            phase = Random.value * 6.28f;
            shadow = UiKit.NewImage(root, "Shadow", face, new Color(0f, 0f, 0f, 0.35f)).rectTransform;
            shadow.sizeDelta = size;
            shadow.anchoredPosition = new Vector2(3f, -6f);
            ((Image)shadow.GetComponent<Image>()).preserveAspect = true;
            var img = UiKit.NewImage(root, "Face", face, tint);
            img.preserveAspect = true;
            body = img.rectTransform;
            body.sizeDelta = size;
            perspective = img.gameObject.AddComponent<CardPerspective>();
            // pop in, one after the other
            body.localScale = Vector3.zero;
            shadow.localScale = Vector3.zero;
            body.DOScale(1f, 0.3f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            shadow.DOScale(1f, 0.3f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        }

        public void OnPointerEnter(PointerEventData e) => Enter();
        public void OnPointerExit(PointerEventData e) => Exit();

        // Bug (Wong 2026-11-25): a card stayed big after the pointer left. The grow tween was still running
        // when the shrink tween started, so the grow won. Now every new tween kills the old one first,
        // and Update also checks that the pointer is really still on the card.
        void Enter()
        {
            if (hovering) return;
            hovering = true;
            sibling = root.GetSiblingIndex();
            root.SetAsLastSibling();
            body.DOKill(); shadow.DOKill();
            body.localRotation = Quaternion.identity;
            body.DOScale(hoverScale, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            body.DOPunchRotation(Vector3.forward * 6f, 0.2f, 18, 1f).SetUpdate(true).SetLink(gameObject);
            shadow.DOScale(hoverScale, 0.18f).SetUpdate(true).SetLink(gameObject);
        }

        void Exit()
        {
            if (!hovering) return;
            hovering = false;
            body.DOKill(); shadow.DOKill();
            if (sibling < root.parent.childCount) root.SetSiblingIndex(sibling);
            body.DOScale(1f, 0.15f).SetUpdate(true).SetLink(gameObject);
            shadow.DOScale(1f, 0.15f).SetUpdate(true).SetLink(gameObject);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime + phase;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (hovering && (mouse == null || !RectTransformUtility.RectangleContainsScreenPoint(root, mouse.position.ReadValue(), null))) Exit();
            Vector2 want;
            if (hovering && UnityEngine.InputSystem.Mouse.current != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, UnityEngine.InputSystem.Mouse.current.position.ReadValue(), null, out Vector2 local);
                want = new Vector2(Mathf.Clamp(-local.y * hoverTilt, -maxTilt, maxTilt), Mathf.Clamp(local.x * hoverTilt, -maxTilt, maxTilt));
            }
            else want = new Vector2(Mathf.Sin(t * 1.1f) * 4f, Mathf.Cos(t * 0.9f) * 4f);   // slow idle tilt
            tilt = Vector2.Lerp(tilt, want, 1f - Mathf.Exp(-14f * dt));
            perspective.SetTilt(tilt);
            float bob = hovering ? 8f : Mathf.Sin(t * 1.3f) * idleBob;
            body.anchoredPosition = new Vector2(0f, Mathf.Lerp(body.anchoredPosition.y, bob, 1f - Mathf.Exp(-10f * dt)));
            if (!hovering) body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * idleSway);
            shadow.anchoredPosition = hovering ? new Vector2(6f, -14f) : new Vector2(3f, -6f);
        }
    }
}
