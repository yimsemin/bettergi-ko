using System.Collections.Generic;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>한국어판: '매일 하는 일'의 결과와 켠 항목을 짧은 한국어로 적는다.</summary>
public static class DailyRewardText
{
    // 원본이 돌려주는 결과. 바뀌면 scripts/check-upstream-deps.ps1 이 알린다.
    private static readonly Dictionary<string, string> Results = new()
    {
        ["已领取长效历练点奖励。"] = "받기 누름",
        ["没有可领取的长效历练点奖励。"] = "받을 것 없음",
        ["已执行纪行一键领取。"] = "받기 누름",
        ["纪行无需领取。"] = "받을 것 없음",
        ["已点击邮件全部领取。"] = "받기 누름",
        ["没有邮件奖励。"] = "받을 것 없음",
    };

    private const string MailButtonMissing = "已打开邮件页，但未找到全部领取按钮。";

    /// <summary>모르는 결과면 빈 문자열</summary>
    public static string Result(string original) => Results.GetValueOrDefault(original, "");

    /// <summary>원본은 정상으로 끝냈지만 받지 못한 결과인가</summary>
    public static bool IsMissed(string original) => original == MailButtonMissing;

    public static string Crafted(int? count) => count switch
    {
        null => "",
        0 => "레진이 모자라거나 농축 레진이 가득 차 만들지 않음",
        _ => $"{count}개",
    };

    /// <summary>홈의 작업 이름 아래에 보일 켠 항목. 설정을 열지 않았으면 처음 값으로 본다.</summary>
    public static string Summary(IDictionary<string, object?>? settings)
    {
        string Get(string key, string initial) => settings != null && settings.TryGetValue(key, out var value) && value != null
            ? value.ToString()!.Trim()
            : initial;
        bool IsOn(string key, bool initial) => Get(key, initial.ToString()).ToLowerInvariant() == "true";

        var parts = new List<string>();
        if (IsOn("guild", true))
        {
            if (Get("partyName", "") is { Length: > 0 } party) parts.Add($"파티 {party}");
            parts.Add($"{Get("country", "폰타인")} 길드");
        }

        if (int.TryParse(Get("craftCount", ""), out var count) && count > 0) parts.Add($"농축 레진 {count}개");
        if (IsOn("battlePass", true)) parts.Add("기행");
        if (IsOn("mail", false)) parts.Add("우편");
        if (IsOn("sereniteaPot", true)) parts.Add("주전자");
        return parts.Count > 0 ? string.Join(" · ", parts) : "켠 항목이 없습니다";
    }
}
