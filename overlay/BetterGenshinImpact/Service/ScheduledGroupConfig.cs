using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BetterGenshinImpact.Service;

// 한국어판: 실행 중 정한 시각에 끼워 넣을 그룹 설정.
public sealed class ScheduledGroupConfig : ObservableObject
{
    private static readonly TimeSpan DefaultTime = new(5, 2, 0);

    public static ScheduledGroupConfig Instance { get; } = new();

    private readonly KoreanSettingsFile<Settings> _file = new("korean-scheduled-group.json");

    // 한국어판: 설정을 한 번에 읽어 다른 프로세스가 바꾼 값과 섞이지 않게 한다.
    internal sealed record Settings
    {
        public bool Enabled { get; init; }
        public TimeSpan Time { get; init; } = DefaultTime;
        public string Group { get; init; } = "";
        public DateTime Since { get; init; }
        public DateTime? LastRun { get; init; }
    }

    public bool Enabled => Read().Enabled;
    public TimeSpan Time => Read().Time;
    public string Group => Read().Group;
    public DateTime Since => Read().Since;

    public DateTime? LastRun
    {
        get => Read().LastRun;
        set => Update(data => data with { LastRun = value }, keepOnWriteError: true);
    }

    // 한국어판: 화면에서 확정한 시각 이후부터 새 설정을 적용한다.
    public void Apply(bool enabled, TimeSpan time, string group)
    {
        if (time < TimeSpan.Zero || time >= TimeSpan.FromDays(1)) throw new ArgumentOutOfRangeException(nameof(time));
        Update(data => new Settings
        {
            Enabled = enabled,
            Time = time,
            Group = group,
            Since = DateTime.Now,
            LastRun = data.Time == time && data.Group == group ? data.LastRun : null,
        });
    }

    // 한국어판: 같은 그룹의 이름만 바꾼 경우 날짜와 설정 시각을 유지한다.
    public void Rename(string oldName, string newName) =>
        Update(data => data.Group == oldName ? data with { Group = newName } : data);

    // 한국어판: 다른 프로세스에서 설정을 바꿨으면 화면에 알린다.
    public void Refresh()
    {
        if (_file.Refresh()) OnPropertyChanged(string.Empty);
    }

    internal Settings Read()
    {
        var data = _file.Current();
        return data.Group != null && data.Time >= TimeSpan.Zero && data.Time < TimeSpan.FromDays(1)
            ? data
            : data with { Group = data.Group ?? "", Time = data.Time < TimeSpan.Zero || data.Time >= TimeSpan.FromDays(1) ? DefaultTime : data.Time };
    }

    // 한국어판: 다른 설정으로 바뀐 뒤에는 이전 시각의 실행 기록을 덮어쓰지 않는다.
    internal void MarkHandled(Settings settings, DateTime date) =>
        Update(data => data.Since == settings.Since
            ? data with { LastRun = date }
            : data, keepOnWriteError: true);

    private void Update(Func<Settings, Settings> change, bool keepOnWriteError = false)
    {
        if (_file.Update(change, keepOnWriteError)) OnPropertyChanged(string.Empty);
    }
}
