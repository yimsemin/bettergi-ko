using System;
using System.IO;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.GameTask.KoreanGame;
using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service;

/// <summary>
/// 한국어판: '생일 편지를 한국어로 받기' 설정. 모든 그룹에 적용한다.
/// 분리 데스크톱의 BetterGI와 함께 쓰므로 파일이 바뀌면 다시 읽는다.
/// </summary>
public sealed class BirthdayMailConfig : ObservableObject
{
    private static string FilePath => Global.Absolute(@"User\korean-birthday-mail.json");

    public static BirthdayMailConfig Instance { get; } = new();

    private readonly object _lock = new();
    private DateTime _read;
    private Data _data = new();

    private sealed record Data(bool Enabled = false, bool Notify = true, DateTime? Skipped = null, int PlayerMonth = 0, int PlayerDay = 0);

    public bool Enabled
    {
        get => Current().Enabled;
        set => Save(Current() with { Enabled = value });
    }

    /// <summary>기다리기 시작할 때와 이어 갈 때 알림을 보낸다.</summary>
    public bool Notify
    {
        get => Current().Notify;
        set => Save(Current() with { Notify = value });
    }

    /// <summary>'이번만 건너뛰기'를 누른 날(편지가 오는 날짜). 그날이 지나면 저절로 효력이 없어진다.</summary>
    public DateTime? Skipped
    {
        get => Current().Skipped;
        set => Save(Current() with { Skipped = value });
    }

    /// <summary>플레이어 생일. 넣지 않았으면 null</summary>
    public CharacterBirthday? Player
    {
        get => Current() is { PlayerMonth: >= 1 and <= 12, PlayerDay: >= 1 and <= 31 } data
            ? new CharacterBirthday("플레이어", data.PlayerMonth, data.PlayerDay, null)
            : null;
        set => Save(Current() with { PlayerMonth = value?.Month ?? 0, PlayerDay = value?.Day ?? 0 });
    }

    /// <summary>파일이 바뀌었으면 화면에 알린다.</summary>
    public void Refresh()
    {
        var before = _data;
        if (Current() != before) OnPropertyChanged(string.Empty);
    }

    private Data Current()
    {
        lock (_lock)
        {
            try
            {
                var written = File.GetLastWriteTimeUtc(FilePath); // 파일이 없으면 1601년
                if (written == _read) return _data;
                _data = File.Exists(FilePath) ? JsonConvert.DeserializeObject<Data>(File.ReadAllText(FilePath)) ?? new Data() : new Data();
                _read = written;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                // 다른 쪽이 쓰는 중이면 다음에 다시 읽는다. 그때까지 마지막 값을 쓴다.
            }

            return _data;
        }
    }

    private void Save(Data data)
    {
        lock (_lock)
        {
            File.WriteAllText(FilePath, JsonConvert.SerializeObject(data, Formatting.Indented));
            _data = data;
            _read = File.GetLastWriteTimeUtc(FilePath);
        }

        OnPropertyChanged(string.Empty);
    }
}
