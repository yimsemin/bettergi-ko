using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Common;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.GameTask.SoloTask.Execution;
using BetterGenshinImpact.Helpers.Extensions;
using BetterGenshinImpact.Service.Interface;
using BetterGenshinImpact.View.Pages;
using BetterGenshinImpact.ViewModel.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>한국어판: 홈이 엔진에 시키는 일. 화면 확인 때는 게임 없이 도는 가짜로 바꿔 넣는다.</summary>
public interface IHomeEngine
{
    bool IsBusy { get; }
    bool IsPaused { get; }

    /// <summary>게임에 연결되어 있는가</summary>
    bool IsGameConnected { get; }

    /// <summary>그룹을 차례로 실행하고 끝날 때까지 기다린다. 진행 상황은 HomeRunTracker 로 알린다.</summary>
    Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from);

    void TogglePause();
    void Stop();
}

/// <summary>한국어판: 원본 스케줄러와 같은 방법으로 그룹을 실행한다.</summary>
public sealed class HomeEngine(ScriptControlViewModel scheduler, IScriptService scripts, TaskStopService stopper,
    GameRuntimeService runtimes, AllConfig config) : IHomeEngine
{
    public bool IsBusy => TaskControl.TaskSemaphore.CurrentCount == 0;

    public bool IsPaused => RunnerContext.Instance.IsSuspend;

    public bool IsGameConnected => runtimes.IsRunning;

    public void TogglePause() => RunnerContext.Instance.IsSuspend = !RunnerContext.Instance.IsSuspend;

    public void Stop() => stopper.StopAll(TaskStopReason.UserRequested);

    public async Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from)
    {
        var started = DateTime.Now;
        var tracker = HomeRunTracker.Instance;
        tracker.Begin(groups.Select(group => group.Name));
        var cancelled = false;
        string? error = null;
        // 작업 중이 아닐 때(그룹 사이 등) 정지해도 홈이 알도록 실행 전체의 정지 신호를 받는다.
        using var stop = stopper.Register(reason =>
        {
            if (reason == TaskStopReason.RuntimeStopped) tracker.ConnectionLost();
            tracker.StopRequested();
        });
        try
        {
            if (from != null)
            {
                scheduler.SelectedScriptGroup = groups[0];
                scheduler.AddNextFlagCommand.Execute(from);
            }

            if (groups.Count == 1)
            {
                using var plan = ScriptService.BeginGroupRun(started, [groups[0].Name]);
                RunnerContext.Instance.Reset();
                error = RunError(await Task.Run(() => new TaskRunner().RunCurrentWithResultAsync((runtime, ct) =>
                    scripts.RunMulti(runtime, ScriptControlViewModel.GetNextProjects(groups[0]), groups[0].Name, ct))));
            }
            else
            {
                error = RunError(await scheduler.StartGroups(groups.ToList(), started: started));
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        catch (NormalEndException e)
        {
            error = e.Message;
        }
        catch (Exception e)
        {
            error = e.GetBaseException().Message;
        }

        // 게임에 연결하지 못해 쓰지 않은 ‘여기부터 실행’ 자리가 다음 실행에 남지 않게 지운다.
        if (from is { NextFlag: true })
        {
            config.NextScheduledTask.RemoveAll(next => next.Item1 == groups[0].Name);
            from.NextFlag = false;
        }

        tracker.Complete(cancelled, error);
    }

    // 원본은 그룹을 읽다 난 오류를 던지지 않고 결과로만 돌려준다.
    private static string? RunError(SoloTaskRunResult result) =>
        result.Outcome == SoloTaskRunOutcome.Faulted ? result.ErrorMessage : null;
}

public static class HomeServices
{
    // 한국어판: 원본의 서비스 등록에서 한 번 부른다.
    public static IServiceCollection AddKoreanHome(this IServiceCollection services) => services
        .AddSingleton<IHomeEngine, HomeEngine>()
        .AddView<KoreanHomePage, KoreanHomeViewModel>()
        .AddView<KoreanGuidePage, KoreanGuideViewModel>();
}
