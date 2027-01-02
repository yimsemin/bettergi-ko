using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Service.Ui;
using BetterGenshinImpact.ViewModel.Pages;
using Microsoft.Extensions.Logging;

namespace BetterGenshinImpact.Service;

public partial class ScriptService
{
    // 한국어판: 도중에 멈추면 게임 상태가 어중간하게 남는 항목은 마칠 때까지 기다린다.
    private static readonly string[] DoNotStop = ["GameLanguageSwitch", "PartySwitch"];

    // 한국어판: 원본의 항목 사본에서 원래 항목과 자리를 찾는다.
    private static readonly ConditionalWeakTable<ScriptGroupProject, ScriptGroupProject> Origins = new();

    // 한국어판: 실행 계획은 해당 실행의 비동기 범위 안에서만 전달한다.
    private static readonly AsyncLocal<ScheduledGroupPlan?> GroupPlan = new();

    // 한국어판: 끼운 그룹도 원본 RunMulti로 실행하며, 이 범위에서만 원래 자리와 복원 상태를 공유한다.
    private readonly AsyncLocal<InsertedGroup?> _insertedGroup = new();

    // 한국어판: 정지 뒤 '멈춘 작업부터 실행'에서만 되돌릴 상태.
    private static RestorePoint? _pendingRestore;

    private sealed record PartyToRestore(string Name, bool FromOcr);

    private sealed record RestorePoint(string Group, int Index)
    {
        public string? Language { get; set; }
        public PartyToRestore? Party { get; set; }
        public SpecialtyGatherRun? Gather { get; set; }
    }

    private sealed record InsertedGroup(ScriptGroup Group, RestorePoint Restore);

    // 한국어판: 호출자가 게임 연결 전에 알린 시작 시각과 목록. 범위를 벗어나면 이전 값으로 돌린다.
    internal static IDisposable BeginGroupRun(DateTime started, string[] groups) =>
        new GroupRunScope(NewGroupRun(started, groups));

    // 한국어판: 실행 사이에 직접 움직였을 수 있어 옮겨 둔 기록을 지운다.
    private static ScheduledGroupPlan NewGroupRun(DateTime? started, string[] groups)
    {
        GameLanguageSwitch.ForgetSafePlace();
        return new ScheduledGroupPlan(started, groups);
    }

    private sealed class GroupRunScope : IDisposable
    {
        private readonly ScheduledGroupPlan? _previous = GroupPlan.Value;

        public GroupRunScope(ScheduledGroupPlan plan) => GroupPlan.Value = plan;

        public void Dispose() => GroupPlan.Value = _previous;
    }

    // 한국어판: 연결이 끝난 뒤 만난 실행 토큰에 계획을 연결한다. 계획 없는 호출은 한 그룹으로 본다.
    private IDisposable? EnterGroupRun(string group, CancellationToken ct)
    {
        if (_insertedGroup.Value != null || GroupPlan.Value?.Enter(group, ct) == true) return null;
        var fallback = NewGroupRun(null, [group]);
        fallback.Enter(group, ct);
        return new GroupRunScope(fallback);
    }

    // 한국어판: 원본 RunMulti의 모든 작업이 지나며, 끼운 작업은 원래 재시작 위치를 바꾸지 않는다.
    private async Task ExecuteProjectWithInterrupts(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        var tracker = HomeRunTracker.Instance;
        var inserted = _insertedGroup.Value;
        var group = project.GroupInfo?.Name ?? "";
        var index = FindItemIndex(project);
        if (inserted == null) GroupPlan.Value?.BeginItem(DateTime.Now);
        var restore = inserted?.Restore ?? StartTrackedItem(project, group, index);
        var previousGather = SpecialtyGatherRun.Current.Value;
        if (project.FolderName == "SpecialtyGather")
            SpecialtyGatherRun.Current.Value = (inserted == null ? restore.Gather : null) ?? new SpecialtyGatherRun();
        if (inserted != null)
        {
            var enabled = inserted.Group.Projects.Where(item => item.Status == "Enabled").ToList();
            Origins.TryGetValue(project, out var origin);
            tracker.SetInterlude($"‘{group}’ 끼워 실행 중 · {HomeText.Title(project)} {enabled.IndexOf(origin ?? project) + 1}/{enabled.Count}");
        }
        try
        {
            if (inserted == null) await RestoreGameState(runtime, project, restore, ct);
            if (project.GroupInfo == null)
            {
                await ExecuteItem(runtime, project, ct);
                return;
            }

            var interrupts = new List<ScheduledInterrupt.Interrupt>
            {
                BirthdayMailInterrupt(runtime, project, restore, ct),
            };
            if (inserted == null && GroupPlan.Value is { } plan)
            {
                interrupts.Add(ScheduledGroupInterrupt(runtime, project, restore, plan, ct));
            }
            await ScheduledInterrupt.RunAsync(token => ExecuteItem(runtime, project, token), interrupts,
                canStop: !DoNotStop.Contains(project.FolderName), isPaused: () => RunnerContext.Instance.IsSuspend, ct,
                // 한국어판: 원본은 취소된 대기에서도 NormalEndException을 던지므로(JS가 아닌 항목), 게임이 꺼진 경우만 그룹을 멈춘다.
                stopsGroup: error => error is NormalEndException && (runtime.IsStopping || !runtime.Window.IsAlive));
        }
        catch (NormalEndException e) when (!ct.IsCancellationRequested)
        {
            tracker.GroupStopped(e.Message);
            throw;
        }
        catch (System.Exception e) when (e is not OperationCanceledException && !ct.IsCancellationRequested)
        {
            tracker.ItemFailed(group, index);
            throw;
        }
        finally
        {
            if (project.FolderName == "SpecialtyGather" && inserted == null)
                restore.Gather = ct.IsCancellationRequested ? SpecialtyGatherRun.Current.Value : null;
            SpecialtyGatherRun.Current.Value = previousGather;
            // 한국어판: 실패 정지가 한국어로 바꿨으면 '멈춘 작업부터 실행'에서 중국어로 되돌린다.
            if (GameLanguageSwitch.TakeLeftChinese()) restore.Language ??= KoreanScreenRules.Chinese;
            if (inserted == null)
            {
                if (restore.Language != null || restore.Party != null || restore.Gather != null) _pendingRestore = restore;
                tracker.SetInterlude(null);
            }
            if (ct.IsCancellationRequested) tracker.StopRequested();
        }
    }

    // 한국어판: 대기 말고는 캐릭터를 움직일 수 있어, 다음 대기 때 안전한 곳으로 다시 옮긴다.
    private Task ExecuteItem(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        if (project.FolderName != "WaitUntil") GameLanguageSwitch.ForgetSafePlace();
        return ExecuteProject(runtime, project, ct);
    }

    // 한국어판: 같은 자리에서 시작할 때만 상태를 되돌리며, 항목이 스스로 바꾸는 상태는 건너뛴다.
    private static RestorePoint StartTrackedItem(ScriptGroupProject project, string group, int index)
    {
        HomeRunTracker.Instance.ItemStarted(group, index);
        var pending = _pendingRestore;
        _pendingRestore = null;
        if (group.Length == 0 || index < 0 || pending == null || pending.Group != group || pending.Index != index)
        {
            return new RestorePoint(group, index);
        }

        if (project.FolderName == "GameLanguageSwitch") pending.Language = null;
        if (project.FolderName == "PartySwitch") pending.Party = null;
        return pending;
    }

    private static int FindItemIndex(ScriptGroupProject project)
    {
        if (!Origins.TryGetValue(project, out var origin)) origin = project;
        return project.GroupInfo?.Projects.IndexOf(origin) ?? -1;
    }

    // 한국어판: 실패한 복원 항목은 지우지 않아 같은 자리에서 다시 시도할 수 있다.
    private async Task RestoreGameState(GameRuntime runtime, ScriptGroupProject project, RestorePoint restore, CancellationToken ct)
    {
        var tracker = HomeRunTracker.Instance;
        var previous = tracker.Current.Interlude;
        try
        {
            if (restore.Language is { } language)
            {
                var config = BirthdayMailConfig.Instance;
                var now = DateTime.Now;
                if (language == KoreanScreenRules.Chinese && config.Enabled && config.Skipped?.Date != now.Date
                    && BirthdayMailTime.IsWaiting(now))
                {
                    await WaitForBirthdayMail(runtime, project, restore, stopped: false, ct, restoreChinese: true);
                    _birthdayMailHandled = now.Date + BirthdayMailTime.Start;
                }
                else
                {
                    tracker.SetInterlude("원래 게임 언어로 되돌리는 중");
                    await new GameLanguageSwitch(runtime, ct).SwitchTo(language);
                }

                restore.Language = null;
            }

            if (restore.Party is { } party)
            {
                tracker.SetInterlude("원래 파티로 되돌리는 중");
                await new PartySwitch(runtime, ct).SwitchTo(party.Name, party.FromOcr);
                restore.Party = null;
            }
        }
        catch (System.Exception e) when (e is not (NormalEndException or OperationCanceledException) && !ct.IsCancellationRequested)
        {
            var message = $"원래 게임 상태로 되돌리지 못해 전체 작업을 멈춥니다: {e.Message}";
            FailureReport.Report(_logger, message);
            tracker.GroupStopped(message);
            throw new NormalEndException(message);
        }
        finally
        {
            tracker.SetInterlude(previous);
        }
    }

    // 한국어판: 중단한 작업에서 쓰던 트리거, 전투, 일시정지 상태를 비운다.
    private void ResetAfterStop()
    {
        _triggers.ClearTriggers();
        RunnerContext.Instance.ClearCombatScenes();
        RunnerContext.Instance.SuspendableDictionary.Clear();
        RunnerContext.Instance.isAutoFetchDispatch = false;
    }
}
