using TMPro;
using UnityEngine;

namespace PokerTD.UI
{
    /// <summary>Small version line in the bottom-left corner ("Poker Burst v0.1.2 · playtest"). The number comes
    /// from Project Settings > Player > Version, so a new build only needs that field changed.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class VersionLabel : MonoBehaviour
    {
        [Tooltip("Text after the version number. Default \"playtest\".")]
        public string suffix = "playtest";

        void Awake() => LocLabel.Ensure(GetComponent<TMP_Text>());   // font follows the language
        void OnEnable() { Loc.Changed += Show; Show(); }
        void OnDisable() => Loc.Changed -= Show;

        void Show()
        {
            string s = string.IsNullOrEmpty(suffix) ? "" : Loc.T("ui.version.suffix", suffix);
            GetComponent<TMP_Text>().text = $"Poker Burst v{Application.version}{(string.IsNullOrEmpty(s) ? "" : "  ·  " + s)}";
        }
    }
}
