using System;
using System.Linq;

namespace BetterGenshinImpact.Service.Ui;

public sealed record ChildRunItem(string Group, int Index);

/// <summary>한국어판: 분리 데스크톱의 BetterGI가 본창에 알려 주는 실행 상태. 시각은 모두 UTC다.</summary>
/// <param name="Title">홈의 상태 상자 제목</param>
/// <param name="Text">상태 상자 설명. 실행 중이면 걸린 시간은 뺀다.</param>
/// <param name="Updated">마지막으로 알린 시각. 실행하지 않을 때도 켜져 있으면 계속 알린다.</param>
public sealed record ChildRunStatus(HomeRunPhase Phase, string Title, string Text, double Progress, DateTime Started, DateTime Updated)
{
    /// <summary>시각을 뺀 내용이 마지막으로 바뀐 때</summary>
    public DateTime Changed { get; init; } = Updated;

    public string[] Queue { get; init; } = [];
    public string Group { get; init; } = "";
    public int Index { get; init; } = -1;
    public bool CanResume { get; init; }
    public int From { get; init; } = -1;

    /// <summary>오류가 난 작업</summary>
    public ChildRunItem[] Failed { get; init; } = [];

    /// <summary>끝났지만 오류로 건너뛴 작업이 있다.</summary>
    public bool HasFailures => Phase == HomeRunPhase.Finished && Failed.Length > 0;

    /// <summary>본창이 마지막으로 시킨 일의 결과</summary>
    public ChildRunReply? Reply { get; init; }

    // 달라진 것이 없어도 알려서 살아 있음을 보인다.
    private static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(5);

    // 화면이 잠깐 멈추거나 절전에서 깨어난 것을 끊긴 것으로 보지 않도록 넉넉히 둔다.
    private static readonly TimeSpan LostAfter = TimeSpan.FromSeconds(30);

    public bool IsActive => Phase is HomeRunPhase.Connecting or HomeRunPhase.Running or HomeRunPhase.Paused;

    /// <summary>분리 데스크톱의 BetterGI가 켜져 있어 일을 시킬 수 있는가</summary>
    public bool IsConnected(DateTime now) => (now - Updated).Duration() <= LostAfter;

    public bool IsLost(DateTime now) => IsActive && !IsConnected(now);

    private bool IsSame(ChildRunStatus other) =>
        (Phase, Title, Text, Progress, Group, Index, From, CanResume, Reply)
        == (other.Phase, other.Title, other.Text, other.Progress, other.Group, other.Index, other.From, other.CanResume, other.Reply)
        && Queue.SequenceEqual(other.Queue) && Failed.SequenceEqual(other.Failed);

    /// <summary>내용이 그대로면 바뀐 때를 이어받는다.</summary>
    public ChildRunStatus Following(ChildRunStatus? last) => last != null && IsSame(last) ? this with { Changed = last.Changed } : this;

    /// <summary>앞서 알린 것에 이어 다시 알려야 하는가</summary>
    public bool ShouldReplace(ChildRunStatus? last) =>
        last == null || !IsSame(last) || (Updated - last.Updated).Duration() >= Heartbeat;
}

/// <summary>한국어판: 본창의 홈에 보일 분리 데스크톱의 실행 상태</summary>
public sealed record ChildRunView(HomeRunPhase Phase, string Title, string Text, double Progress)
{
    private const string Name = "분리 데스크톱";

    public bool HasFailures { get; init; }

    public bool IsActive => Phase is HomeRunPhase.Connecting or HomeRunPhase.Running or HomeRunPhase.Paused;

    /// <summary>본창에서도 실행 중일 때 아래에 붙일 한 줄</summary>
    public string Line => $"{Title} · {Text}";

    /// <param name="closed">이 시각까지 알린 결과는 보이지 않는다. 본창을 켠 시각이나 '닫기'를 누른 시각이다.</param>
    /// <returns>보일 것이 없으면 null</returns>
    public static ChildRunView? Create(ChildRunStatus? status, DateTime now, DateTime closed, Func<TimeSpan, string> duration)
    {
        if (status == null || status.Phase == HomeRunPhase.Idle) return null;
        var lost = status.IsLost(now);
        if (lost ? status.Updated <= closed : !status.IsActive && status.Changed <= closed) return null;
        if (lost)
        {
            return new(HomeRunPhase.Failed, $"{Name}: 연결이 끊겼습니다",
                $"{status.Title} · 마지막 확인 {status.Updated.ToLocalTime():HH:mm}", 0);
        }

        var text = status.Text;
        if (status.IsActive)
        {
            var elapsed = duration(now > status.Started ? now - status.Started : TimeSpan.Zero);
            text = text.Length > 0 ? $"{text} · {elapsed}" : elapsed;
        }

        return new(status.Phase, $"{Name}: {status.Title}", text, status.Progress) { HasFailures = status.HasFailures };
    }
}
