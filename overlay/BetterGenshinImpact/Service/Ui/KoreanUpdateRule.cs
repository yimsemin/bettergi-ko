using System;
using System.Linq;
using System.Text.Json;

namespace BetterGenshinImpact.Service.Ui;

public enum KoreanUpdateState
{
    Unknown,
    Latest,
    Available
}

// 한국어판: GitHub의 비교 결과(이 빌드의 커밋...main)로 새 버전인지 판단한다.
public static class KoreanUpdateRule
{
    public static KoreanUpdateState Read(string compareJson)
    {
        using var document = JsonDocument.Parse(compareJson);
        var root = document.RootElement;
        // main 이 앞서 있거나 갈라졌을 때만 새 것이 있을 수 있다.
        if (root.GetProperty("status").GetString() is not ("ahead" or "diverged")) return KoreanUpdateState.Latest;
        return root.GetProperty("files").EnumerateArray().Any(file => ChangesProgram(file.GetProperty("filename").GetString()!))
            ? KoreanUpdateState.Available
            : KoreanUpdateState.Latest;
    }

    // 자동으로 확인할 때인지. 주기가 0이면 켤 때마다 한 번, 음수면 확인하지 않는다.
    public static bool IsDue(DateTime? lastChecked, int intervalDays, DateTime now, bool checkedSinceStart)
    {
        if (intervalDays < 0) return false;
        if (intervalDays == 0) return !checkedSinceStart;
        // 마지막 확인이 앞날이면 시계가 바뀐 것이므로 다시 확인한다.
        return lastChecked is not { } last || last > now || now - last >= TimeSpan.FromDays(intervalDays);
    }

    // 문서, 검사, 개발 도구 설정만 바뀐 것은 업데이트할 것이 없다.
    private static bool ChangesProgram(string path) =>
        !path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        && !new[] { "docs/", "tests/", ".github/", ".githooks/", ".agents/", ".claude/" }
            .Any(folder => path.StartsWith(folder, StringComparison.Ordinal));
}
