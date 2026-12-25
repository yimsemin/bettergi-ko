using System;

namespace BetterGenshinImpact.Service.Ui;

public enum ChildRunAction
{
    Run,
    Pause,
    Continue,
    Stop,

    /// <summary>멈춘 작업부터 실행</summary>
    Resume,
}

/// <summary>한국어판: 본창이 분리 데스크톱의 BetterGI에 시키는 일</summary>
/// <param name="Groups">실행할 그룹 이름. Run 에만 쓴다.</param>
/// <param name="From">첫 그룹에서 시작할 작업의 자리(0부터). 처음부터면 -1</param>
/// <param name="Sent">보낸 시각(UTC)</param>
public sealed record ChildRunCommand(Guid Id, ChildRunAction Action, string[] Groups, int From, DateTime Sent)
{
    // 분리 데스크톱이 꺼져 있을 때 보낸 것이 나중에 켜자마자 실행되지 않게 한다.
    public static readonly TimeSpan ValidFor = TimeSpan.FromSeconds(10);

    public static ChildRunCommand Create(ChildRunAction action, DateTime now, string[]? groups = null, int from = -1) =>
        new(Guid.NewGuid(), action, groups ?? [], from, now);

    public bool IsExpired(DateTime now) => (now - Sent).Duration() > ValidFor;
}

/// <summary>시킨 일의 결과</summary>
/// <param name="Error">하지 못한 이유. 했으면 빈 문자열</param>
public sealed record ChildRunReply(Guid Id, string Error);
