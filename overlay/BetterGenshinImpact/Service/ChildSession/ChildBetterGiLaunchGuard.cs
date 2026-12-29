using System;
using System.Diagnostics;
using System.IO;

namespace BetterGenshinImpact.Service.ChildSession;

// 한국어판: 실행 예약이 끝나고 프로세스가 목록에 나타나기까지 같은 세션의 재요청을 막는다.
internal sealed class ChildBetterGiLaunchGuard
{
    // 한국어판: 프로세스 시작과 홈 상태 응답을 기다리는 시간이다.
    internal static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(20);

    // 한국어판: Windows가 마지막으로 실행 요청을 받은 대상과 시각이다.
    private (uint SessionId, long StartedAt)? _lastLaunch;

    // 한국어판: 원본 서비스의 실행 잠금 안에서 부른다.
    internal bool CanLaunch(uint sessionId) =>
        !IsPending(_lastLaunch, sessionId, Environment.TickCount64) && !HasProcess(sessionId);

    // 한국어판: Windows에 실행을 요청한 뒤 잠금을 풀기 전에 기록한다.
    internal void RecordLaunch(uint sessionId) => _lastLaunch = (sessionId, Environment.TickCount64);

    // 한국어판: 시스템 시각이 바뀌어도 같은 세션의 대기 시간이 유지된다.
    internal static bool IsPending((uint SessionId, long StartedAt)? launch, uint sessionId, long now) =>
        launch is { } last && last.SessionId == sessionId && now - last.StartedAt < StartupTimeout.TotalMilliseconds;

    // 한국어판: 홈 상태를 쓰기 전이거나 쓰지 못해도 해당 세션의 프로세스가 있으면 다시 켜지 않는다.
    private static bool HasProcess(uint sessionId)
    {
        var processName = Path.GetFileNameWithoutExtension(Environment.ProcessPath) ?? "BetterGI";
        var processes = Process.GetProcessesByName(processName);
        try
        {
            foreach (var process in processes)
            {
                try
                {
                    if (process.SessionId == sessionId && !process.HasExited)
                    {
                        return true;
                    }
                }
                catch (InvalidOperationException)
                {
                    // 한국어판: 목록을 읽은 뒤 종료된 프로세스는 건너뛴다.
                }
            }

            return false;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }
}
