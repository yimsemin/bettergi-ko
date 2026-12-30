using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using BetterGenshinImpact.Core.Script;
using BetterGenshinImpact.Helpers;
using BetterGenshinImpact.Service.Instance;
using BetterGenshinImpact.Service.Ui;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: '게임 끄기'와 '컴퓨터 절전' 스크립트가 systemActions 로 부른다.
/// 분리 데스크톱은 게임을 돌리려고 연 것이므로, 그 안에서 게임을 끄면 분리 데스크톱도 끝낸다.
/// </summary>
public class SystemActions(CancellationToken ct)
{
    public void CloseGame()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        ct.ThrowIfCancellationRequested();
        SystemControl.CloseGame();
        EndChildSession();
    }

    /// <summary>게임을 끄고 PC를 절전모드로 둔다. 분리 데스크톱은 깨어난 뒤 끝낸다. 먼저 끝내면 절전을 부를 프로그램이 없어진다.</summary>
    public void Sleep()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        ct.ThrowIfCancellationRequested();
        SystemControl.CloseGame();
        if (!SetSuspendState(false, false, false))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "절전모드로 들어가지 못했습니다.");
        }

        EndChildSession();
    }

    private static void EndChildSession()
    {
        var session = Process.GetCurrentProcess().SessionId;
        // PC 화면의 세션은 어떤 경우에도 로그아웃하지 않는다.
        if (InstanceBootstrap.Current.Context.InstanceType != BetterGiInstanceType.ChildSession
            || session == (int)WTSGetActiveConsoleSessionId())
        {
            return;
        }

        // 본창이 '연결이 끊겼습니다'로 보지 않게 실행 상태를 먼저 거둔다.
        UIDispatcherHelper.Invoke(ChildRunStore.Close);
        if (!WTSLogoffSession(IntPtr.Zero, session, false))
        {
            var error = Marshal.GetLastWin32Error();
            UIDispatcherHelper.Invoke(ChildRunStore.Reopen);
            throw new Win32Exception(error, "분리 데스크톱을 끝내지 못했습니다.");
        }
    }

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool SetSuspendState(
        [MarshalAs(UnmanagedType.U1)] bool hibernate,
        [MarshalAs(UnmanagedType.U1)] bool force,
        [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSLogoffSession(IntPtr server, int sessionId, [MarshalAs(UnmanagedType.Bool)] bool wait);

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();
}
