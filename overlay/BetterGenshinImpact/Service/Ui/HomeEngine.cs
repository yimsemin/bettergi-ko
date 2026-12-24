using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Common;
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

    /// <summary>그룹을 차례로 실행하고 끝날 때까지 기다린다. 진행 상황은 HomeRunTracker 로 알린다.</summary>
    Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from);

    void TogglePause();
    void Stop();
}

/// <summary>한국어판: 원본 스케줄러와 같은 방법으로 그룹을 실행한다.</summary>
public sealed class HomeEngine(ScriptControlViewModel scheduler, IScriptService scripts, TaskStopService stopper) : IHomeEngine
{
    public bool IsBusy => TaskControl.TaskSemaphore.CurrentCount == 0;

    public bool IsPaused => RunnerContext.Instance.IsSuspend;

    public void TogglePause() => RunnerContext.Instance.IsSuspend = !RunnerContext.Instance.IsSuspend;

    public void Stop() => stopper.StopAll(TaskStopReason.UserRequested);

    public async Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from)
    {
        var tracker = HomeRunTracker.Instance;
        tracker.Begin(groups.Select(group => group.Name));
        var cancelled = false;
        string? error = null;
        try
        {
            if (from != null)
            {
                scheduler.SelectedScriptGroup = groups[0];
                scheduler.AddNextFlagCommand.Execute(from);
            }

            if (groups.Count == 1)
            {
                RunnerContext.Instance.Reset();
                await new TaskRunner().RunThreadAsync((runtime, ct) =>
                {
                    ct.Register(tracker.StopRequested);
                    return scripts.RunMulti(runtime, ScriptControlViewModel.GetNextProjects(groups[0]), groups[0].Name, ct);
                });
            }
            else
            {
                await scheduler.StartGroups(groups.ToList());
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

        tracker.Complete(cancelled, error);
    }
}

public static class HomeServices
{
    // 한국어판: 원본의 서비스 등록에서 한 번 부른다.
    public static IServiceCollection AddKoreanHome(this IServiceCollection services) => services
        .AddSingleton<IHomeEngine, HomeEngine>()
        .AddView<KoreanHomePage, KoreanHomeViewModel>()
        .AddView<KoreanGuidePage, KoreanGuideViewModel>();
}
