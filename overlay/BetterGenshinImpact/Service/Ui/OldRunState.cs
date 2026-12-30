// 한국어판: 원본은 작업 실행 상태(state.json)의 형식이 바뀌면 옛 파일을 변환하지 않고 매초 오류를 남긴다.
// 켤 때 지금보다 낮은 형식의 파일만 `<이름>.v<형식>-<시각>.old`로 바꿔 보관해, 원본이 새로 만들게 한다.
using System;
using System.IO;
using System.Text.Json;

namespace BetterGenshinImpact.Service.Ui;

public static class OldRunState
{
    public static void SetAside(string instancesDirectory, int currentVersion, Action<string> report)
    {
        if (!Directory.Exists(instancesDirectory)) return;
        foreach (var instance in Directory.GetDirectories(instancesDirectory))
        {
            foreach (var name in new[] { "state.json", "state.json.bak" })
            {
                var path = Path.Combine(instance, name);
                try
                {
                    if (ReadVersion(path) is not { } version || version >= currentVersion) continue;
                    var kept = $"{path}.v{version}-{DateTime.Now:yyyyMMddHHmmss}.old";
                    File.Move(path, kept);
                    report($"이전 버전의 실행 상태를 보관했습니다: {kept}");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    report($"이전 버전의 실행 상태를 옮기지 못했습니다: {path} ({e.Message})");
                }
            }
        }
    }

    // 읽을 수 없는 파일은 원본의 백업 복구에 맡기고 건드리지 않는다.
    private static int? ReadVersion(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("schema_version", out var value)
                   && value.TryGetInt32(out var version) ? version : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
