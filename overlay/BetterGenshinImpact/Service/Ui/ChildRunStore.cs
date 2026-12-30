using System;
using System.IO;
using BetterGenshinImpact.Core.Config;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>
/// 한국어판: 분리 데스크톱의 실행 상태와 본창이 시키는 일을 두 창이 함께 쓰는 User 폴더의 파일로 전한다.
/// 상태는 분리 데스크톱의 BetterGI가 쓰고 본창이 읽으며, 시키는 일은 그 반대다. 화면 스레드에서만 부른다.
/// </summary>
public static class ChildRunStore
{
    private static string FilePath => Global.Absolute(@"User\korean-child-run.json");

    private static string CommandPath => Global.Absolute(@"User\korean-child-command.json");

    private static ChildRunStatus? _status;
    private static DateTime _read;
    private static Guid _taken;
    private static bool _closed;

    public static void Write(ChildRunStatus status)
    {
        if (_closed || !status.ShouldReplace(_status)) return;
        status = status.Following(_status);
        try
        {
            Replace(FilePath, status);
            _status = status;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 본창이 읽는 중이면 다음에 다시 쓴다.
        }
    }

    /// <summary>분리 데스크톱을 스스로 끝낼 때 상태를 지우고 더 쓰지 않는다.</summary>
    public static void Close()
    {
        _closed = true;
        _status = null;
        try
        {
            File.Delete(FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 지우지 못하면 본창에 연결이 끊긴 것으로 보일 뿐이다.
        }
    }

    public static void Reopen() => _closed = false;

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

    /// <summary>쓰지 못하면 IOException 이나 UnauthorizedAccessException 을 던진다.</summary>
    public static void Send(ChildRunCommand command) => Replace(CommandPath, command);

    /// <summary>아직 하지 않은 일을 꺼낸다. 오래된 것은 버린다.</summary>
    public static ChildRunCommand? Take(DateTime now)
    {
        try
        {
            if (!File.Exists(CommandPath)) return null;
            var command = JsonConvert.DeserializeObject<ChildRunCommand>(File.ReadAllText(CommandPath));
            // 지우지 못해도 같은 일을 두 번 하지 않는다.
            var isNew = command != null && command.Id != _taken && !command.IsExpired(now);
            if (command != null) _taken = command.Id;
            File.Delete(CommandPath);
            return isNew ? command : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 쓰는 중이면 다음에 다시 읽는다.
            return null;
        }
    }

    private static void Replace(string path, object value)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonConvert.SerializeObject(value));
        File.Move(temporary, path, true);
    }
}
