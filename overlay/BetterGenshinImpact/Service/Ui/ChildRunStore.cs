using System;
using System.IO;
using BetterGenshinImpact.Core.Config;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>
/// 한국어판: 분리 데스크톱의 실행 상태를 두 창이 함께 쓰는 User 폴더의 파일로 전한다.
/// 분리 데스크톱의 BetterGI가 쓰고 본창이 읽는다. 화면 스레드에서만 부른다.
/// </summary>
public static class ChildRunStore
{
    private static string FilePath => Global.Absolute(@"User\korean-child-run.json");

    private static ChildRunStatus? _status;
    private static DateTime _read;

    public static void Write(ChildRunStatus status)
    {
        if (!status.ShouldReplace(_status)) return;
        try
        {
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonConvert.SerializeObject(status));
            File.Move(temporary, FilePath, true);
            _status = status;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 본창이 읽는 중이면 다음에 다시 쓴다.
        }
    }

    public static ChildRunStatus? Read()
    {
        try
        {
            var written = File.GetLastWriteTimeUtc(FilePath); // 파일이 없으면 1601년
            if (written == _read) return _status;
            _status = File.Exists(FilePath) ? JsonConvert.DeserializeObject<ChildRunStatus>(File.ReadAllText(FilePath)) : null;
            _read = written;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // 쓰는 중이면 다음에 다시 읽는다. 그때까지 마지막 값을 쓴다.
        }

        return _status;
    }
}
