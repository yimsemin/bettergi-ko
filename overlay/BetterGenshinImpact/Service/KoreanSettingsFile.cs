using System;
using System.IO;
using BetterGenshinImpact.Core.Config;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service;

// 한국어판: 분리 데스크톱과 함께 쓰는 설정 파일을 다시 읽고 한 번에 교체한다.
internal sealed class KoreanSettingsFile<T>(string name) where T : class, new()
{
    private readonly object _lock = new();
    private readonly string _path = Global.Absolute(Path.Combine("User", name));
    private DateTime _written;
    private T _data = new();
    private T _reported = new();

    // 한국어판: 다른 프로세스의 저장을 반영한다. 읽을 수 없으면 마지막 설정을 쓴다.
    public T Current()
    {
        lock (_lock)
        {
            try
            {
                var written = File.GetLastWriteTimeUtc(_path);
                if (written == _written) return _data;
                _data = File.Exists(_path) ? JsonConvert.DeserializeObject<T>(File.ReadAllText(_path)) ?? new() : new();
                _written = written;
            }
            catch (Exception e) when (IsFileError(e))
            {
                // 한국어판: 읽기에 실패하면 다음 조회에서 다시 시도한다.
            }

            return _data;
        }
    }

    // 한국어판: 실행 쪽이 먼저 읽은 변경도 다음 화면 갱신에 알린다.
    public bool Refresh()
    {
        lock (_lock)
        {
            var current = Current();
            if (Equals(_reported, current)) return false;
            _reported = current;
            return true;
        }
    }

    // 한국어판: 실행 기록을 디스크에 쓰지 못해도 이번 프로세스에서는 처리한 날짜를 기억한다.
    public bool Update(Func<T, T> change, bool keepOnWriteError = false)
    {
        lock (_lock)
        {
            var current = Current();
            var updated = change(current);
            if (Equals(current, updated)) return false;

            var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                try
                {
                    File.WriteAllText(temporary, JsonConvert.SerializeObject(updated, Formatting.Indented));
                    File.Move(temporary, _path, overwrite: true);
                    _written = File.GetLastWriteTimeUtc(_path);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            catch (Exception e) when (keepOnWriteError && IsFileError(e))
            {
                // 한국어판: 쓸 수 없는 동안에도 같은 날에 다시 끼워 넣지 않는다.
            }

            _data = _reported = updated;
            return true;
        }
    }

    private static bool IsFileError(Exception e) => e is IOException or UnauthorizedAccessException or JsonException;
}
