using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using PokerTD.UI;

namespace PokerTD.EditorTools
{
    /// <summary>
    /// Edit mode preview of the translated labels (Wong 2026-11-26): see and tune the Vietnamese look without Play.
    /// Inspector of a LocLabel: Preview EN / Preview VI for the whole scene, and "Use the TMP size now" to keep a size
    /// you changed on the TextMeshPro component. Menu: Poker TD/Localization/Preview English | Preview Vietnamese.
    /// </summary>
    [CustomEditor(typeof(LocLabel)), CanEditMultipleObjects]
    public class LocLabelEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox($"Preview in Edit mode: {(LocLabel.PreviewCode == "vi" ? "VIETNAMESE" : "ENGLISH")}. " +
                                    "Change the Vietnamese look below while VI is shown. Save the scene in EN preview to keep it tidy.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Preview EN")) Preview("en");
                if (GUILayout.Button("Preview VI")) Preview("vi");
            }
            if (GUILayout.Button("Use the TMP size now for " + (LocLabel.PreviewCode == "vi" ? "Vietnamese" : "English")))
                foreach (var o in targets) TakeTmp((LocLabel)o);
            if (GUILayout.Button("Reset Vietnamese look (same letter height as English)"))
                foreach (var o in targets) { var l = (LocLabel)o; Undo.RecordObject(l, "Reset VI look"); var keep = l.en; l.Apply("en", null); l.Fill(true); l.Apply(LocLabel.PreviewCode, null); EditorUtility.SetDirty(l); }
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        static void TakeTmp(LocLabel l)
        {
            var t = l.GetComponent<TMP_Text>();
            Undo.RecordObject(l, "Use TMP size");
            var look = LocLabel.PreviewCode == "vi" ? l.vi : l.en;
            look.size = t.fontSize; look.sizeMin = t.fontSizeMin; look.sizeMax = t.fontSizeMax;
            look.margin = t.margin; look.characterSpacing = t.characterSpacing;
            EditorUtility.SetDirty(l);
        }

        [MenuItem("Poker TD/Localization/Preview Vietnamese (Edit mode)")]
        static void PreviewVi() => Preview("vi");
        [MenuItem("Poker TD/Localization/Preview English (Edit mode)")]
        static void PreviewEn() => Preview("en");

        /// <summary>Shows every LocLabel of the open scenes in one language (text from the string table).</summary>
        public static void Preview(string code)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("In Play mode use the Settings button."); return; }
            LocLabel.PreviewCode = code;
            var table = Table(code);
            int n = 0;
            foreach (var l in Resources.FindObjectsOfTypeAll<LocLabel>())
            {
                if (EditorUtility.IsPersistent(l) || !l.gameObject.scene.IsValid()) continue;   // scene objects only
                string text = l.english;
                var e = table != null ? table.GetEntry(l.key) : null;
                if (code == "vi" && e != null && !string.IsNullOrEmpty(e.Value)) text = e.Value;
                var t = l.GetComponent<TMP_Text>();
                Undo.RecordObject(t, "Preview language");
                l.Apply(code, text);
                EditorUtility.SetDirty(t);
                n++;
            }
            SceneView.RepaintAll();
            Debug.Log($"[Poker TD] Preview {code.ToUpper()}: {n} labels.");
        }

        static StringTable Table(string code)
        {
            var coll = LocalizationEditorSettings.GetStringTableCollection(Loc.Table);
            return coll != null ? coll.GetTable(new LocaleIdentifier(code)) as StringTable : null;
        }
    }
}
