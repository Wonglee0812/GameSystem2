using UnityEngine;

namespace PokerTD.UI
{
    /// <summary>
    /// Safety net for the shared tooltip (UiKit.ShowTip): every tooltip owner shows it again each frame
    /// while the pointer is on its object, so a tip that was not shown for a few frames is old and goes away.
    /// Fixes tips that stayed after buying in the shop (Wong, 2026-11-25).
    /// </summary>
    public class TipWatch : MonoBehaviour
    {
        void LateUpdate()
        {
            if (Time.frameCount - UiKit.TipFrame > 2) gameObject.SetActive(false);
        }
    }
}
