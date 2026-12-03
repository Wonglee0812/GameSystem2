using TMPro;
using UnityEngine;

namespace WindPet.UI
{
    /// <summary>Small version line in a screen corner ("Wind Pet v1.0.0"). The number comes from
    /// Project Settings > Player > Version, so a new build only needs that field changed.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class PetVersionLabel : MonoBehaviour
    {
        [Tooltip("Game name in front of the version. Default \"Wind Pet\".")]
        public string gameName = "Wind Pet";
        [Tooltip("Text after the version number (empty = none). Default empty.")]
        public string suffix = "";

        void OnEnable()
        {
            GetComponent<TMP_Text>().text = $"{gameName} v{Application.version}{(string.IsNullOrEmpty(suffix) ? "" : "  ·  " + suffix)}";
        }
    }
}
