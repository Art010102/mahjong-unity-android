using System;
using System.Collections.Generic;

namespace Mahjong.Core
{
    /// <summary>
    /// Localization for 40 languages. German is the default language of
    /// the game and of the store listing: a fresh install starts in
    /// German whatever the device language is, and the player can pick
    /// another language in the menu. The choice is kept in PlayerPrefs.
    /// String tables live in LocTable.cs, generated from tools/loc/*.json
    /// by tools/generate_loc.py. Missing keys fall back to German, then
    /// to English, then to the key itself, so the UI never shows blanks.
    /// </summary>
    public static class Loc
    {
        public const string DefaultCode = "de";

        public sealed class LanguageInfo
        {
            public readonly string Code;
            public readonly string NativeName;

            public LanguageInfo(string code, string nativeName)
            {
                Code = code;
                NativeName = nativeName;
            }
        }

        /// <summary>All 40 languages, German first, then alphabetical by code.</summary>
        public static readonly LanguageInfo[] Languages =
        {
            new LanguageInfo("de", "Deutsch"),
            new LanguageInfo("be", "Беларуская"),
            new LanguageInfo("bg", "Български"),
            new LanguageInfo("bs", "Bosanski"),
            new LanguageInfo("ca", "Català"),
            new LanguageInfo("cs", "Čeština"),
            new LanguageInfo("cy", "Cymraeg"),
            new LanguageInfo("da", "Dansk"),
            new LanguageInfo("el", "Ελληνικά"),
            new LanguageInfo("en", "English"),
            new LanguageInfo("es", "Español"),
            new LanguageInfo("et", "Eesti"),
            new LanguageInfo("eu", "Euskara"),
            new LanguageInfo("fi", "Suomi"),
            new LanguageInfo("fr", "Français"),
            new LanguageInfo("ga", "Gaeilge"),
            new LanguageInfo("hr", "Hrvatski"),
            new LanguageInfo("hu", "Magyar"),
            new LanguageInfo("is", "Íslenska"),
            new LanguageInfo("it", "Italiano"),
            new LanguageInfo("ja", "日本語"),
            new LanguageInfo("lb", "Lëtzebuergesch"),
            new LanguageInfo("lt", "Lietuvių"),
            new LanguageInfo("lv", "Latviešu"),
            new LanguageInfo("mk", "Македонски"),
            new LanguageInfo("mt", "Malti"),
            new LanguageInfo("nb", "Norsk"),
            new LanguageInfo("nl", "Nederlands"),
            new LanguageInfo("pl", "Polski"),
            new LanguageInfo("pt", "Português"),
            new LanguageInfo("ro", "Română"),
            new LanguageInfo("ru", "Русский"),
            new LanguageInfo("sk", "Slovenčina"),
            new LanguageInfo("sl", "Slovenščina"),
            new LanguageInfo("sq", "Shqip"),
            new LanguageInfo("sr", "Srpski"),
            new LanguageInfo("sv", "Svenska"),
            new LanguageInfo("tr", "Türkçe"),
            new LanguageInfo("uk", "Українська"),
            new LanguageInfo("zh", "中文")
        };

        private static string _current;
        private static Dictionary<string, string> _table;
        private static Dictionary<string, string> _fallback;

        public static string Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public static void SetLanguage(string code)
        {
            if (!LocTable.Tables.ContainsKey(code)) code = DefaultCode;
            _current = code;
            _table = LocTable.Tables[code];
            _fallback = LocTable.Tables[DefaultCode];
            SaveData.Language = code;
        }

        private static void EnsureLoaded()
        {
            if (_table != null) return;
            string saved = SaveData.Language;
            if (string.IsNullOrEmpty(saved) || !LocTable.Tables.ContainsKey(saved))
                saved = DefaultCode;
            _current = saved;
            _table = LocTable.Tables[saved];
            _fallback = LocTable.Tables[DefaultCode];
        }

        public static string T(string key)
        {
            EnsureLoaded();
            string value;
            if (_table.TryGetValue(key, out value) && !string.IsNullOrEmpty(value))
                return value;
            if (_fallback.TryGetValue(key, out value) && !string.IsNullOrEmpty(value))
                return value;
            Dictionary<string, string> english;
            if (LocTable.Tables.TryGetValue("en", out english) &&
                english.TryGetValue(key, out value) && !string.IsNullOrEmpty(value))
                return value;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string format = T(key);
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException)
            {
                return format;
            }
        }

        public static string Chapter(int chapter)
        {
            return T("chapter_" + chapter);
        }

        public static string Template(int template)
        {
            return T("template_" + template);
        }
    }
}
