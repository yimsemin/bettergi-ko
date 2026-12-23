using BetterGenshinImpact.Core.Script.Group;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: 스크립트가 설정 그룹의 남은 항목을 건너뛰고 정상 종료하게 한다. 스크립트에서 groupControl 로 부른다.
/// </summary>
public class GroupControl
{
    // 그룹을 실행할 때마다 항목 객체를 새로 만들므로, 이전 실행의 요청이 다음 실행에 남지 않는다.
    private static volatile ScriptGroupProject? _finishedBy;

    /// <summary>실행 중인 설정 그룹의 이름. 그룹 밖에서 실행하면 빈 문자열이다.</summary>
    public string Name => RunnerContext.Instance.CurrentScriptProject?.GroupInfo?.Name ?? "";

    /// <summary>지금 항목이 끝나면 이 그룹을 마친다. 연속 실행 중이면 다음 그룹은 그대로 실행된다.</summary>
    public void Finish() => _finishedBy = RunnerContext.Instance.CurrentScriptProject;

    internal static bool IsFinishedBy(ScriptGroupProject project) => ReferenceEquals(_finishedBy, project);
}
