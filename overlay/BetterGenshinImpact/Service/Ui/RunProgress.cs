using System;
using System.Text.RegularExpressions;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>한국어판: 스크립트가 로그에 남긴 진행 상황</summary>
/// <param name="Remaining">스크립트가 예상한 남은 시간. 알리지 않는 스크립트면 null</param>
public sealed partial record RunProgress(int Path, int Total, TimeSpan? Remaining)
{
    /// <summary>필드 토벌과 폐지런의 '当前进度' 로그를 읽는다. 다른 로그면 null</summary>
    public static RunProgress? Parse(string message)
    {
        if (!message.StartsWith("当前进度：", StringComparison.Ordinal)) return null;
        var count = Count().Match(message);
        if (!count.Success || !int.TryParse(count.Groups[1].Value, out var path)
                           || !int.TryParse(count.Groups[2].Value, out var total)) return null;
        // 폐지런은 경로 하나짜리 묶음도 따로 센다.
        if (total < 2) return null;
        var time = Time().Match(message);
        TimeSpan? remaining = time.Success && int.TryParse(time.Groups[1].Value, out var hours) && hours < 100
            ? new TimeSpan(hours, int.Parse(time.Groups[2].Value), int.Parse(time.Groups[3].Value))
            : null;
        return new RunProgress(path, total, remaining);
    }

    /// <param name="finish">이 작업이 끝날 것으로 보는 시각</param>
    public string ToText(DateTime now, DateTime? finish, bool paused)
    {
        var text = $"경로 {Path}/{Total}";
        if (finish is not { } end) return text;
        var minutes = (int)Math.Round((end - now).TotalMinutes);
        if (minutes < 1) return $"{text} · 이 작업 곧 끝남";
        var left = minutes >= 60 ? $"{minutes / 60}시간 {minutes % 60}분" : $"{minutes}분";
        text += $" · 이 작업 약 {left} 남음";
        return paused ? text : $"{text}({end:H:mm}쯤)";
    }

    [GeneratedRegex(@"第\s*(\d+)/(\d+)\s*个")]
    private static partial Regex Count();

    [GeneratedRegex(@"预计剩余:\s*(\d+)\s*时\s*(\d{1,2})\s*分\s*(\d{1,2})\s*秒")]
    private static partial Regex Time();
}
