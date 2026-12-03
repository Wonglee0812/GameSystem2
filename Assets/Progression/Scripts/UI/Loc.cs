using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace PokerTD.UI
{
    /// <summary>
    /// Game text in English or Vietnamese (Unity Localization, string table "PokerTD_UI").
    /// The texts come from PokerTD_Design.xlsx, sheet Tooltips (menu "Poker TD/Localization/Import Strings From Design Sheet").
    /// T(key, english, args) gives the text of the chosen language. It falls back to the English text written in the
    /// code while the table is still loading or when the key is missing, so a missing line never shows an error.
    /// On WebGL tables cannot load synchronously, so the table is preloaded and nothing here waits for it.
    /// </summary>
    public static class Loc
    {
        public const string Table = "PokerTD_UI";
        public const string English = "en", Vietnamese = "vi";

        /// <summary>Raised after the language changed and its table is loaded: texts built in code should refresh.</summary>
        public static event Action Changed;

        static LocalizationSettings hookedTo;
        static StringTable cached;
        static string cachedCode;

        /// <summary>Play mode may start without a domain reload (Enter Play Mode settings): clear the statics.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hookedTo = null; cached = null; cachedCode = null; }

        /// <summary>Code of the chosen language ("en" or "vi"), or "en" before the system is ready.</summary>
        public static string Code
        {
            get
            {
                Hook();
                var l = Ready ? LocalizationSettings.SelectedLocale : null;
                return l != null ? l.Identifier.Code : English;
            }
        }

        public static bool Ready => LocalizationSettings.HasSettings && LocalizationSettings.InitializationOperation.IsDone;

        /// <summary>Text for a key in the chosen language. {0}, {1}... are filled with args (string.Format).</summary>
        public static string T(string key, string english, params object[] args)
        {
            string s = null;
            var table = CurrentTable();
            if (table != null)
            {
                var e = table.GetEntry(key);
                if (e != null && !string.IsNullOrEmpty(e.Value)) s = e.Value;
            }
            if (s == null) s = english;
            if (args == null || args.Length == 0) return s;
            try { return string.Format(s, args); }
            catch (FormatException) { return string.Format(english, args); }   // a bad translation never breaks the game
        }

        /// <summary>Switches the language ("en" / "vi"). The choice is saved by the PlayerPrefs locale selector.</summary>
        public static void Set(string code)
        {
            if (!Ready) return;
            foreach (var l in LocalizationSettings.AvailableLocales.Locales)
                if (l.Identifier.Code == code)
                {
                    if (LocalizationSettings.SelectedLocale == l) return;
                    LocalizationSettings.SelectedLocale = l;
                    Announce();
                    return;
                }
        }

        public static void Toggle() => Set(Code == Vietnamese ? English : Vietnamese);

        static StringTable CurrentTable()
        {
            Hook();
            if (!Ready) return null;
            string code = Code;
            if (cached != null && cachedCode == code) return cached;
            var op = LocalizationSettings.StringDatabase.GetTableAsync(Table);
            if (!op.IsDone) return null;            // never block (WebGL)
            cached = op.Result; cachedCode = code;
            return cached;
        }

        static void Hook()
        {
            if (!LocalizationSettings.HasSettings) return;
            var s = LocalizationSettings.Instance;
            if (hookedTo == s) return;
            hookedTo = s;
            LocalizationSettings.SelectedLocaleChanged += _ => Announce();
            Announce();   // the start language: labels drawn before the table loaded refresh once it is there
        }

        /// <summary>Tells the labels to refresh once the table of the new language is loaded (never waits).</summary>
        static void Announce()
        {
            cached = null;
            var op = LocalizationSettings.StringDatabase.GetTableAsync(Table);
            if (op.IsDone) Changed?.Invoke();
            else op.Completed += _ => Changed?.Invoke();
        }
    }
}
