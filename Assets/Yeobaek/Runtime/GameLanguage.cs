using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Yeobaek
{
    // 선택한 언어와 한국어 원문에 대응하는 영어 번역을 관리한다.
    public static class GameLanguage
    {
        public const string PreferenceKey = "FLIPSIDE.Settings.Language";
        private const string Korean = "ko", EnglishCode = "en";
        private static readonly Lazy<Dictionary<string, string>> translations = new Lazy<Dictionary<string, string>>(LoadTranslations);
        private static readonly Regex blockedFlip = new Regex(@"^전환 위치 차단 · (앞면|뒷면)( \(\d+, \d+\))에 (적|장애물)이 있습니다\.$");
        public static bool English { get; private set; }

        public static void Load() => English = PlayerPrefs.GetString(PreferenceKey, Korean) == EnglishCode;

        public static void Toggle()
        {
            English = !English;
            PlayerPrefs.SetString(PreferenceKey, English ? EnglishCode : Korean);
            PlayerPrefs.Save();
        }

        public static bool HasTranslation(string text) => !string.IsNullOrEmpty(text) && translations.Value.ContainsKey(text);
        public static string Text(string text) => English && text != null && translations.Value.TryGetValue(text, out var translated) ? translated : text;
        public static string Format(string text, params object[] args) => string.Format(Text(text), args);
        public static string Side(int side) => Text(Cell.SideName(side));
        public static string Position(Cell cell) => $"{Side(cell.side)} ({cell.x + 1}, {cell.y + 1})";

        // These rule messages contain values supplied by the battle engine.
        public static string RuleMessage(string message)
        {
            if (!English || string.IsNullOrEmpty(message)) return message;
            if (message.StartsWith("필요 눈금 · ", StringComparison.Ordinal))
                return Format("필요 눈금 · {0}", Text(message.Substring("필요 눈금 · ".Length)));
            const string limitPrefix = "이미 이 전투에서 ", limitSuffix = " 사용 한도에 도달했습니다.";
            if (message.StartsWith(limitPrefix, StringComparison.Ordinal) && message.EndsWith(limitSuffix, StringComparison.Ordinal))
                return Format("이미 이 전투에서 {0} 사용 한도에 도달했습니다.",
                    Text(message.Substring(limitPrefix.Length, message.Length - limitPrefix.Length - limitSuffix.Length)));
            var blocked = blockedFlip.Match(message);
            if (blocked.Success)
                return Format("전환 위치 차단 · {0}에 {1}이 있습니다.", Text(blocked.Groups[1].Value) + blocked.Groups[2].Value,
                    blocked.Groups[3].Value == "적" ? Text("적") : Text("장애물에 막힘"));
            return Text(message);
        }

        private static Dictionary<string, string> LoadTranslations()
        {
            var asset = Resources.Load<TextAsset>("English");
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (asset != null)
                foreach (var entry in JsonUtility.FromJson<TranslationTable>(asset.text).entries)
                    result.Add(entry.ko, entry.en);
            return result;
        }

        [Serializable] private class TranslationTable { public Entry[] entries; }
        [Serializable] private class Entry { public string ko, en; }
    }
}
