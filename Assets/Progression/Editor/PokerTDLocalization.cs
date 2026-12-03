using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace PokerTD.EditorTools
{
    /// <summary>
    /// Localization set-up for Poker TD (Wong 2026-11-26): English + Vietnamese, one string table "PokerTD_UI".
    /// - Setup: creates the Localization Settings, the two locales and the table (safe to run again).
    /// - Import: reads PokerTD_Strings.csv (made from PokerTD_Design.xlsx, sheet Tooltips, by
    ///   Desktop/GameSystem/progress/patches/design/export_strings.py) into the table.
    /// </summary>
    public static class PokerTDLocalization
    {
        const string Dir = "Assets/Progression/Localization";
        const string Csv = @"C:\Users\ADMIN\OneDrive\Desktop\GameSystem\02_Progression\2_Design\PokerTD_Strings.csv";

        [MenuItem("Poker TD/Localization/Setup (English + Vietnamese)")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Progression", "Localization");
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "Localization Settings";
                AssetDatabase.CreateAsset(settings, Dir + "/Localization Settings.asset");
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }
            foreach (var code in new[] { "en", "vi" })
            {
                if (LocalizationEditorSettings.GetLocale(new LocaleIdentifier(code)) != null) continue;
                var l = Locale.CreateLocale(new LocaleIdentifier(code));
                string nice = code == "en" ? "English" : "Vietnamese";
                l.name = $"{nice} ({code})";
                AssetDatabase.CreateAsset(l, $"{Dir}/{l.name}.asset");
                LocalizationEditorSettings.AddLocale(l, false);
            }
            // start language: the player's last choice, else English
            var sel = settings.GetStartupLocaleSelectors();
            sel.Clear();
            sel.Add(new PlayerPrefLocaleSelector { PlayerPreferenceKey = "PokerTD.Language" });
            sel.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("en") });
            EditorUtility.SetDirty(settings);

            var coll = LocalizationEditorSettings.GetStringTableCollection(UI.Loc.Table);
            if (coll == null) coll = LocalizationEditorSettings.CreateStringTableCollection(UI.Loc.Table, Dir);
            foreach (var t in coll.StringTables) LocalizationEditorSettings.SetPreloadTableFlag(t, true);   // WebGL: no waiting later
            AssetDatabase.SaveAssets();
            Debug.Log($"[Poker TD] Localization ready: {LocalizationEditorSettings.GetLocales().Count} locales, table {UI.Loc.Table} ({coll.StringTables.Count} tables).");
        }

        [MenuItem("Poker TD/Localization/Import Strings From Design Sheet")]
        public static void Import()
        {
            string path = File.Exists(Csv) ? Csv : EditorUtility.OpenFilePanel("PokerTD_Strings.csv", "", "csv");
            if (string.IsNullOrEmpty(path)) return;
            Setup();
            var coll = LocalizationEditorSettings.GetStringTableCollection(UI.Loc.Table);
            var en = coll.GetTable(new LocaleIdentifier("en")) as StringTable;
            var vi = coll.GetTable(new LocaleIdentifier("vi")) as StringTable;
            int n = 0;
            foreach (var row in ReadCsv(path))
            {
                if (row.Count < 3 || row[0] == "Key" || string.IsNullOrEmpty(row[0])) continue;
                en.AddEntry(row[0], row[1]);
                vi.AddEntry(row[0], row[2]);
                n++;
            }
            EditorUtility.SetDirty(en); EditorUtility.SetDirty(vi); EditorUtility.SetDirty(coll.SharedData);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Poker TD] Imported {n} strings from {path}");
        }

        /// <summary>Small CSV reader: quotes, commas and new lines inside quotes.</summary>
        static IEnumerable<List<string>> ReadCsv(string path)
        {
            string text = File.ReadAllText(path, System.Text.Encoding.UTF8);
            var row = new List<string>(); var cell = new System.Text.StringBuilder(); bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else cell.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n') { row.Add(cell.ToString().TrimEnd('\r')); cell.Clear(); yield return row; row = new List<string>(); }
                else cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); yield return row; }
        }
    }
}
