using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Plugins;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.AutoTrackPath;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Helpers;
using BetterGenshinImpact.Service.Notification;
using BetterGenshinImpact.Service.Notification.Model.Enum;
using Microsoft.Extensions.Logging;
using Wpf.Ui.Violeta.Controls;

namespace BetterGenshinImpact.Service;

// 한국어판: '정한 시각에 다른 그룹 실행'. 원본 RunMulti 가 ExecuteProject 대신 ExecuteProjectOnSchedule 을 부른다.
public partial class ScriptService
{
    // 도중에 멈추면 게임 언어나 파티가 어중간하게 남는 항목. 마칠 때까지 기다린다.
    private static readonly string[] DoNotStop = ["GameLanguageSwitch", "PartySwitch"];

    // 실행을 마친 시각. 연속 실행의 다음 그룹이 같은 시각의 일을 되풀이하지 않게 한다.
    private static readonly ConcurrentDictionary<string, DateTime> HandledSchedules = new();

    private async Task ExecuteProjectOnSchedule(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        var schedule = project.GroupInfo?.Config?.ScheduledGroup;
        if (schedule is not { Enabled: true })
        {
            await ExecuteProject(runtime, project, ct);
            return;
        }

        // 그룹을 실행할 수 없으면 정한 시각까지 미루지 않고 시작할 때 알린다.
        var owner = project.GroupInfo!.Name;
        LoadScheduledGroup(owner, schedule);

        var time = new TimeSpan(schedule.Hour, schedule.Minute, 0);
        var key = $"{schedule.GroupName}|{time}";
        var pauseReported = false;
        await ScheduledInterrupt.RunAsync(
            token => ExecuteProject(runtime, project, token),
            stopped => RunScheduledGroup(runtime, owner, project, schedule, stopped, ct),
            () => ScheduledInterrupt.NextDue(DateTime.Now, time,
                HandledSchedules.TryGetValue(key, out var handled) ? handled : null),
            due => HandledSchedules[key] = due,
            canStop: !DoNotStop.Contains(project.FolderName),
            isPaused: () =>
            {
                // 정한 시각에 사용자가 일시정지한 채면 게임을 빼앗지 않고, 재개하면 바로 실행한다.
                if (!RunnerContext.Instance.IsSuspend) return false;
                if (!pauseReported)
                {
                    pauseReported = true;
                    ReportScheduleProblem($"일시정지 중이라 '{schedule.GroupName}' 그룹을 실행하지 않았습니다. 재개하면 실행합니다.");
                }

                return true;
            },
            onStuck: () => ReportScheduleProblem($"정한 시각이 되었지만 '{project.Name}' 작업이 멈추지 않습니다. 게임을 확인해 주세요."),
            ct);
    }

    private async Task RunScheduledGroup(GameRuntime runtime, string owner, ScriptGroupProject project,
        ScheduledGroupConfig schedule, bool stopped, CancellationToken ct)
    {
        var name = schedule.GroupName;
        var items = LoadScheduledGroup(owner, schedule);
        _logger.LogInformation("정한 시각이 되어 {Name} 그룹을 실행합니다. 그 뒤 {Project} 작업을 {Action}합니다",
            name, project.Name, stopped ? "다시 시작" : "시작");
        ResetAfterStop();
        if (stopped)
        {
            await MoveToSafePlace(runtime, ct);
        }

        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                for (var i = 0; i < item.RunNum; i++)
                {
                    _triggers.ClearTriggers();
                    await ExecuteProject(runtime, item, ct);
                }
            }
            catch (System.Exception e) when (e is not NormalEndException && !ct.IsCancellationRequested)
            {
                // 다음 항목으로 넘어가면 기다리지 않고 원래 작업으로 돌아갈 수 있어 전체를 멈춘다.
                _logger.LogDebug(e, "정한 시각에 실행한 그룹의 오류");
                throw StopForSchedule($"'{name}' 그룹의 '{item.Name}'에서 오류가 나 전체 작업을 멈춥니다: {e.Message}");
            }

            await Task.Delay(1000, ct);
        }

        ResetAfterStop();
        _logger.LogInformation("{Name} 그룹을 마쳤습니다. {Project} 작업을 {Action}합니다",
            name, project.Name, stopped ? "다시 시작" : "시작");
    }

    private void ResetAfterStop()
    {
        _triggers.ClearTriggers();
        RunnerContext.Instance.ClearCombatScenes();
        RunnerContext.Instance.SuspendableDictionary.Clear();
        RunnerContext.Instance.isAutoFetchDispatch = false;
    }

    // 전투·낙하·사망 중에는 메뉴가 열리지 않을 수 있어 일곱신상으로 옮긴다. 실패해도 그룹은 실행한다.
    private async Task MoveToSafePlace(GameRuntime runtime, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            var config = ConfigService.Config ?? throw new InvalidOperationException("설정을 읽지 못했습니다");
            await Pluggable.Get<ITpTaskFactory>().Create(runtime, config, limit.Token).TpToStatueOfTheSeven();
        }
        catch (System.Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("일곱신상으로 옮기지 못했습니다. 그대로 이어 갑니다: {Reason}", e.Message);
        }
    }

    // 실행할 그룹에서 사용하는 항목을 읽는다. 실행할 수 없으면 알리고 멈춘다.
    private List<ScriptGroupProject> LoadScheduledGroup(string owner, ScheduledGroupConfig schedule)
    {
        var name = schedule.GroupName;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw StopForSchedule($"'{owner}'의 그룹 설정에서 정한 시각에 실행할 그룹을 골라 주세요.");
        }

        if (name == owner)
        {
            throw StopForSchedule($"'{owner}'의 그룹 설정에서 자기 자신이 아닌 그룹을 골라 주세요.");
        }

        var path = Global.Absolute($@"User\ScriptGroup\{name}.json");
        if (!File.Exists(path))
        {
            throw StopForSchedule($"정한 시각에 실행할 '{name}' 그룹이 없습니다. '{owner}'의 그룹 설정에서 다시 골라 주세요.");
        }

        List<ScriptGroupProject> items;
        try
        {
            var group = ScriptGroup.FromJson(File.ReadAllText(path));
            items = ReloadScriptProjects(group.Projects.Where(item => item.Status == "Enabled"));
        }
        catch (System.Exception e)
        {
            throw StopForSchedule($"'{owner}'에서 정한 시각에 실행할 '{name}' 그룹을 읽지 못했습니다: {e.Message}");
        }

        return items.Count > 0
            ? items
            : throw StopForSchedule($"'{owner}'에서 정한 시각에 실행할 '{name}' 그룹에 사용하는 항목이 없습니다.");
    }

    // 설정 그룹은 NormalEndException 일 때만 남은 항목을 실행하지 않고 멈춘다.
    private NormalEndException StopForSchedule(string message)
    {
        ReportScheduleProblem(message);
        return new NormalEndException(message);
    }

    private void ReportScheduleProblem(string message)
    {
        _logger.LogError("{Message}", message);
        Notify.Event(NotificationEvent.TaskError).Error(message);
        try
        {
            UIDispatcherHelper.Invoke(() => Toast.Error(message));
        }
        catch (System.Exception e)
        {
            // 화면 안내가 실패해도 그룹을 멈추는 일은 계속해야 한다.
            _logger.LogDebug(e, "화면 안내 표시 실패");
        }
    }
}
