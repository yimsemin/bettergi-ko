using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 글자 인식이 읽은 파티 이름이 목표 이름과 같은지 판정한다. 게임과 프로그램에 의존하지 않아 tests/korean-game 에서 검사한다.
public static class PartyNameMatcher
{
    // 글자와 숫자만 남긴다. 이름 옆 아이콘이 기호로 읽히는 잡음을 없앤다.
    public static string Normalize(string text) => new(text.Where(char.IsLetterOrDigit).ToArray());

    // 이름이 같거나, 끝에 자모·영문 한 글자 잡음이 붙은 경우만 같은 것으로 본다.
    // 숫자는 허용하지 않아 "파티1"과 "파티2"를 구분한다. target 은 Normalize 한 값이다.
    public static bool Matches(string target, IEnumerable<string> names) =>
        target.Length > 0 && names.Select(Normalize).Any(name => name == target
            || (name.Length == target.Length + 1 && name.StartsWith(target, StringComparison.Ordinal)
                && IsNoiseLetter(name[^1])));

    // 한국어판: 복원할 이름도 OCR로 얻었으면 처음 읽은 쪽에 붙은 잡음도 허용한다.
    public static bool MatchesReadName(string target, IEnumerable<string> names) =>
        Matches(target, names) || names.Any(name => Matches(Normalize(name), [target]));

    private static bool IsNoiseLetter(char c) =>
        c is >= '㄰' and <= '㆏' || c is >= 'a' and <= 'z' || c is >= 'A' and <= 'Z';
}
