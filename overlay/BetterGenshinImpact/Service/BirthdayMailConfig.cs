using System;
using BetterGenshinImpact.GameTask.KoreanGame;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BetterGenshinImpact.Service;

// 한국어판: '생일 편지를 한국어로 받기' 설정. 분리 데스크톱과 같은 파일을 읽는다.
public sealed class BirthdayMailConfig : ObservableObject
{
    public static BirthdayMailConfig Instance { get; } = new();

    private readonly KoreanSettingsFile<Data> _file = new("korean-birthday-mail.json");

    private sealed record Data
    {
        public bool Enabled { get; init; }
        public bool Notify { get; init; } = true;
        public DateTime? Skipped { get; init; }
        public int PlayerMonth { get; init; }
        public int PlayerDay { get; init; }
    }

    public bool Enabled
    {
        get => _file.Current().Enabled;
        set => Save(data => data with { Enabled = value });
    }

    // 한국어판: 기다리기 시작할 때와 이어 갈 때 알림을 보낸다.
    public bool Notify
    {
        get => _file.Current().Notify;
        set => Save(data => data with { Notify = value });
    }

    // 한국어판: '이번만 건너뛰기'를 누른 날(편지가 오는 날짜).
    public DateTime? Skipped
    {
        get => _file.Current().Skipped;
        set => Save(data => data with { Skipped = value });
    }

    // 한국어판: 입력한 플레이어 생일. 넣지 않았으면 null.
    public CharacterBirthday? Player
    {
        get => _file.Current() is { PlayerMonth: >= 1 and <= 12, PlayerDay: >= 1 and <= 31 } data
            ? new CharacterBirthday("플레이어", data.PlayerMonth, data.PlayerDay, null)
            : null;
        set => Save(data => data with { PlayerMonth = value?.Month ?? 0, PlayerDay = value?.Day ?? 0 });
    }

    // 한국어판: 파일이 바뀌었으면 화면에 알린다.
    public void Refresh()
    {
        if (_file.Refresh()) OnPropertyChanged(string.Empty);
    }

    private void Save(Func<Data, Data> change)
    {
        if (_file.Update(change)) OnPropertyChanged(string.Empty);
    }
}
