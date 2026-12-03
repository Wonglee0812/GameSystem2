using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WindPet.UI
{
    /// <summary>Bouncy button for the Wind Pet menu (Wong, 2026-12-02): it keeps bouncing softly in and out,
    /// jumps bigger on hover, squashes on press and springs back on release. Only the "Visual" child moves,
    /// so the click area stays still. Unscaled time.</summary>
    [RequireComponent(typeof(Button))]
    public class PetBounceButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("The child that scales (made by the menu builder).")]
        public RectTransform visual;
        [Tooltip("Size change of the idle bounce loop (0 = off). Default 0.06.")]
        public float idleAmount = 0.06f;
        [Tooltip("Seconds for one idle bounce (in and out). Default 0.9.")]
        public float idleTime = 0.9f;
        [Tooltip("Size on hover. Default 1.15.")]
        public float hoverScale = 1.15f;
        [Tooltip("Squash while pressed: x and y size. Default (1.12, 0.85).")]
        public Vector2 pressSquash = new Vector2(1.12f, 0.85f);
        [Tooltip("Delay before the idle loop starts, so several buttons do not bounce in step. Default 0.")]
        public float idleDelay;

        bool hovering;
        Tween idle;

        void OnEnable() { if (visual != null) { visual.localScale = Vector3.one; StartIdle(); } }
        void OnDisable() { idle?.Kill(); if (visual != null) visual.DOKill(); }

        void StartIdle()
        {
            idle?.Kill();
            if (visual == null || idleAmount <= 0f) return;
            idle = DOTween.Sequence()
                .Append(visual.DOScale(new Vector3(1f + idleAmount, 1f - idleAmount * 0.5f, 1f), idleTime * 0.3f).SetEase(Ease.OutQuad))
                .Append(visual.DOScale(Vector3.one, idleTime * 0.7f).SetEase(Ease.OutBounce))
                .SetDelay(idleDelay).SetLoops(-1).SetUpdate(true).SetLink(gameObject);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (visual == null || !GetComponent<Button>().interactable) return;
            hovering = true;
            idle?.Kill();
            visual.DOKill();
            visual.DOScale(hoverScale, 0.45f).SetEase(Ease.OutElastic).SetUpdate(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovering = false;
            if (visual == null) return;
            visual.DOKill();
            visual.DOScale(1f, 0.35f).SetEase(Ease.OutBounce).SetUpdate(true).OnComplete(StartIdle);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (visual == null || !GetComponent<Button>().interactable) return;
            visual.DOKill();
            visual.DOScale(new Vector3(pressSquash.x, pressSquash.y, 1f), 0.08f).SetUpdate(true);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (visual == null) return;
            visual.DOKill();
            visual.DOScale(hovering ? hoverScale : 1f, 0.5f).SetEase(Ease.OutElastic).SetUpdate(true);
        }
    }
}
