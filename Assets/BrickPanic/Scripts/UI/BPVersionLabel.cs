using TMPro;
using UnityEngine;

namespace BrickPanic
{
    /// <summary>Small version line in a screen corner ("Brick Panic v0.1.0 · playtest"). The number comes from
    /// Project Settings > Player > Version, so a new build only needs that field changed.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class BPVersionLabel : MonoBehaviour
    {
        [Tooltip("Game name in front of the version. Default \"Brick Panic\".")]
        public string gameName = "Brick Panic";
        [Tooltip("Text after the version number. Default \"playtest\".")]
        public string suffix = "playtest";

        void OnEnable()
        {
            GetComponent<TMP_Text>().text = $"{gameName} v{Application.version}{(string.IsNullOrEmpty(suffix) ? "" : "  ·  " + suffix)}";
        }
    }
}
