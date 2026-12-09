using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BetterGenshinImpact.Service.I18n;

// 한국어판: 코드가 여러 조각을 이어 붙여 만든 문구를 번역표(ko.extra.json)로 바꾼다.
// 문구 전체가 없으면 줄마다 찾고, 키의 {0}, {1}은 값이 끼워지는 자리로 본다.
public sealed class KoreanTextTranslator
{
    // 한국어판: 번역할 중국어가 있는지 확인한다.
    private static readonly Regex Chinese = new(@"\p{IsCJKUnifiedIdeographs}");

    private readonly IReadOnlyDictionary<string, string> _translations;

    // 한국어판: 자리표시자가 있는 키. 고정 글자가 긴 것부터 맞춰 본다.
    private readonly (Regex Pattern, string Value)[] _patterns;

    public KoreanTextTranslator(IReadOnlyDictionary<string, string> translations)
    {
        _translations = translations;
        _patterns = translations
            .Where(pair => pair.Key.Contains("{0}") && !pair.Key.Contains('\n'))
            .OrderByDescending(pair => Regex.Replace(pair.Key, @"\{\d\}", string.Empty).Length)
            .Select(pair => (
                new Regex("^" + Regex.Replace(Regex.Escape(pair.Key), @"\\\{(\d)}", "(?<p$1>.*?)") + "$"),
                pair.Value))
            .ToArray();
    }

    // 한국어판: 번역이 없는 부분은 원문 그대로 돌려준다.
    public string Translate(string text)
    {
        if (_translations.TryGetValue(text, out var value))
        {
            return value;
        }

        if (!Chinese.IsMatch(text))
        {
            return text;
        }

        if (text.Contains('\n'))
        {
            return string.Join("\n", text.Split('\n').Select(line => Translate(line.TrimEnd('\r'))));
        }

        foreach (var (pattern, translated) in _patterns)
        {
            var match = pattern.Match(text);
            if (match.Success)
            {
                return Regex.Replace(translated, @"\{(\d)\}", slot => Translate(match.Groups["p" + slot.Groups[1].Value].Value));
            }
        }

        return text;
    }
}
