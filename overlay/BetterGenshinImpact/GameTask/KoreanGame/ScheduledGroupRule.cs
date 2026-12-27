using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 끼워 넣을 날짜와 그룹을 게임 없이 판정한다.
internal static class ScheduledGroupRule
{
    // 한국어판: 기준 시각과 같거나 마지막으로 처리한 날짜의 시각이면 다음 날로 넘긴다.
    public static DateTime NextDue(DateTime from, TimeSpan time, DateTime? lastRun)
    {
        var next = from.Date + time;
        if (next <= from) next = next.AddDays(1);
        return next.Date <= lastRun?.Date ? lastRun.Value.Date.AddDays(1) + time : next;
    }

    // 한국어판: 파일 속 이름까지 일치해야 같은 그룹이며, 이미 지난 그룹은 다시 돌릴 수 있다.
    public static ScheduledGroupSkip SkipReason(string target, string? loaded, bool hasEnabled,
        string current, IEnumerable<string> remaining)
    {
        if (string.IsNullOrEmpty(target) || loaded != target) return ScheduledGroupSkip.Missing;
        if (!hasEnabled) return ScheduledGroupSkip.NoEnabledItems;
        if (target == current) return ScheduledGroupSkip.Current;
        return remaining.Contains(target) ? ScheduledGroupSkip.Remaining : ScheduledGroupSkip.None;
    }
}

// 한국어판: 정한 시각에 작업을 멈추지 않고 넘어가는 이유.
internal enum ScheduledGroupSkip
{
    None, Missing, NoEnabledItems, Current, Remaining,
}

// 한국어판: 실행을 누른 시각과 그룹별 실행 위치. 같은 이름이 다시 나와도 현재 차례를 찾는다.
internal sealed class ScheduledGroupPlan(DateTime? started, string[] groups)
{
    private DateTime? _started = started;
    private CancellationToken? _token;
    private int _position = -1;

    public IEnumerable<string> Remaining => groups.Skip(_position + 1);

    // 한국어판: 연결 전 시각을 받지 못한 실행은 첫 작업을 시작한 시각을 쓴다.
    public void BeginItem(DateTime now) => _started ??= now;

    // 한국어판: 실행 시작과 설정 변경 중 더 늦은 시각을 기준으로 삼는다.
    public DateTime NextDue(DateTime since, TimeSpan time, DateTime? lastRun)
    {
        var from = _started.GetValueOrDefault();
        return ScheduledGroupRule.NextDue(since > from ? since : from, time, lastRun);
    }

    // 한국어판: 이번 토큰의 현재 그룹을 찾고, 이후 실행할 그룹만 남긴다.
    public bool Enter(string group, CancellationToken token)
    {
        if (_token is { } previous && previous != token) return false;
        var next = Array.IndexOf(groups, group, _position + 1);
        if (next < 0) next = Array.IndexOf(groups, group);
        if (next < 0) return false;
        _token = token;
        _position = next;
        return true;
    }
}
