using System;
using System.Linq;
using System.Runtime.CompilerServices;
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
using BetterGenshinImpact.Service.Ui;
using Microsoft.Extensions.Logging;

namespace BetterGenshinImpact.Service;

// 한국어판: '생일 편지를 한국어로 받기'와 홈에 보일 진행 상황. 원본 RunMulti 가 ExecuteProject 대신 ExecuteProjectWithBirthdayMail 을 부른다.
public partial class ScriptService
{
    // 도중에 멈추면 게임 언어나 파티가 어중간하게 남는 항목. 마칠 때까지 기다린다.
    private static readonly string[] DoNotStop = ["GameLanguageSwitch", "PartySwitch"];

    // 마지막으로 편지를 기다린 날의 시작 시각. 다음 작업이나 그룹이 같은 날 되풀이하지 않게 한다.
    private static DateTime? _birthdayMailHandled;

    // 편지를 기다리다 정지해 게임이 한국어로 남았을 때 하던 자리. 그 작업부터 다시 하면 중국어로 되돌리고 시작한다.
    private static (string Group, int Index)? _languageToRestore;

    // 원본은 항목의 사본을 실행한다. 이름이 같은 작업이 여럿이어도 몇 번째인지 알도록 사본마다 원래 항목을 적어 둔다.
    private static readonly ConditionalWeakTable<ScriptGroupProject, ScriptGroupProject> Origins = new();

    // 홈이 보여 줄 진행 상황도 여기서 알린다. 그룹의 항목은 모두 이곳을 지난다.
    private async Task ExecuteProjectWithBirthdayMail(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        var tracker = HomeRunTracker.Instance;
        var group = project.GroupInfo?.Name ?? "";
        var index = FindItemIndex(project);
        tracker.ItemStarted(group, index);
        // 다른 자리에서 시작하면 그 뒤의 작업이 바라는 언어를 알 수 없으므로 되돌리지 않는다.
        var restore = _languageToRestore == (group, index) && project.FolderName != "GameLanguageSwitch";
        _languageToRestore = null;
        try
        {
            if (restore) await RestoreChinese(runtime, project, ct);
            await ExecuteProjectWithInterrupt(runtime, project, ct);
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
            tracker.SetInterlude(null);
            if (ct.IsCancellationRequested) tracker.StopRequested();
        }
    }

    private static int FindItemIndex(ScriptGroupProject project)
    {
        if (!Origins.TryGetValue(project, out var origin)) origin = project;
        var items = project.GroupInfo?.Projects.ToList() ?? [];
        return items.FindIndex(item => ReferenceEquals(item, origin));
    }

    // 정지해서 되돌리지 못한 게임 언어를 되돌린다. 아직 기다리는 시간이면 마저 기다린다.
    private async Task RestoreChinese(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        var tracker = HomeRunTracker.Instance;
        var config = BirthdayMailConfig.Instance;
        if (config.Enabled && config.Skipped?.Date != DateTime.Now.Date && BirthdayMailTime.IsWaiting(DateTime.Now))
        {
            await WaitForBirthdayMail(runtime, project, stopped: false, ct, restoreChinese: true);
            return;
        }

        tracker.SetInterlude("게임 언어를 중국어로 되돌리는 중");
        await SwitchForMail(project, () => new GameLanguageSwitch(runtime, ct).SwitchTo(KoreanScreenRules.Chinese),
            leftKorean: () => true, "게임 언어를 되돌리다", ct);
        tracker.SetInterlude(null);
    }

    // 게임 언어를 모르는 채로 이어 가지 않고 전체를 멈춘다. 마치지 못해 한국어로 남으면 하던 자리를 적어 둔다.
    private async Task SwitchForMail(ScriptGroupProject project, Func<Task> work, Func<bool> leftKorean, string doing,
        CancellationToken ct)
    {
        var done = false;
        try
        {
            await work();
            done = true;
        }
        catch (System.Exception e) when (e is not NormalEndException && !ct.IsCancellationRequested)
        {
            _logger.LogDebug(e, "생일 편지의 언어 전환 중 오류");
            var message = $"{doing} 오류가 나 전체 작업을 멈춥니다: {e.Message}";
            FailureReport.Report(_logger, message);
            throw new NormalEndException(message);
        }
        finally
        {
            if (!done && leftKorean()) _languageToRestore = (project.GroupInfo?.Name ?? "", FindItemIndex(project));
        }
    }

    private async Task ExecuteProjectWithInterrupt(GameRuntime runtime, ScriptGroupProject project, CancellationToken ct)
    {
        if (project.GroupInfo == null)
        {
            await ExecuteProject(runtime, project, ct);
            return;
        }

        var pauseReported = false;
        await ScheduledInterrupt.RunAsync(
            token => ExecuteProject(runtime, project, token),
            stopped => WaitForBirthdayMail(runtime, project, stopped, ct),
            // 실행하는 동안 설정을 켜거나 꺼도 바로 따른다.
            () => BirthdayMailConfig.Instance.Enabled
                ? BirthdayMailTime.NextStart(DateTime.Now, _birthdayMailHandled, BirthdayMailConfig.Instance.Skipped)
                : DateTime.MaxValue,
            due => _birthdayMailHandled = due,
            canStop: !DoNotStop.Contains(project.FolderName),
            isPaused: () =>
            {
                // 사용자가 일시정지한 채면 게임을 빼앗지 않는다. 1시 10분 전에 재개하면 바로 한국어로 바꾼다.
                if (!RunnerContext.Instance.IsSuspend) return false;
                if (!pauseReported)
                {
                    pauseReported = true;
                    FailureReport.Report(_logger, "일시정지 중이라 게임을 한국어로 바꾸지 못했습니다. 생일 편지를 한국어로 받으려면 새벽 1시 전에 재개해 주세요.");
                }

                return true;
            },
            onStuck: () => FailureReport.Report(_logger, $"생일 편지를 기다릴 시각이 되었지만 '{project.Name}' 작업이 멈추지 않습니다. 게임을 확인해 주세요."),
            ct);
    }

    private async Task WaitForBirthdayMail(GameRuntime runtime, ScriptGroupProject project, bool stopped, CancellationToken ct,
        bool restoreChinese = false)
    {
        var action = stopped ? "다시 시작" : "시작";
        var end = DateTime.Now.Date + BirthdayMailTime.End;
        _logger.LogInformation("생일 편지를 한국어로 받으려고 게임을 한국어로 바꿉니다. {End:H:mm} 뒤에 {Project} 작업을 {Action}합니다",
            end, project.Name, action);
        HomeRunTracker.Instance.SetInterlude("생일 편지를 한국어로 기다리는 중");
        ResetAfterStop();
        if (stopped)
        {
            await MoveToSafePlace(runtime, ct);
        }

        // 한국어로 바꾸지 못하면 중국어로 편지를 받지 않게 게임을 끈다.
        var toKorean = new GameLanguageSwitch(runtime, ct);
        bool FromChinese() => restoreChinese || toKorean.PreviousLanguage == KoreanScreenRules.Chinese;
        await SwitchForMail(project, async () =>
        {
            await toKorean.SwitchTo(KoreanScreenRules.Korean, closeGameOnFail: true);
            if (DateTime.Now < end)
            {
                NotifyBirthdayMail($"게임을 한국어로 바꾸고 {end:H시 m분}까지 생일 편지를 기다립니다.");
            }

            // 절전에서 깨어나거나 시계가 바뀌어도 맞도록 짧게 나누어 PC 시각을 다시 본다.
            while (DateTime.Now < end)
            {
                await Task.Delay(1000, ct);
            }

            if (FromChinese())
            {
                await new GameLanguageSwitch(runtime, ct).SwitchTo(KoreanScreenRules.Chinese);
            }
        }, FromChinese, "생일 편지를 기다리다", ct);

        ResetAfterStop();
        HomeRunTracker.Instance.SetInterlude(null);
        _logger.LogInformation("생일 편지를 다 기다렸습니다. {Project} 작업을 {Action}합니다", project.Name, action);
        NotifyBirthdayMail($"생일 편지를 다 기다렸습니다. '{project.Name}' 작업을 {action}합니다.");
    }

    private static void NotifyBirthdayMail(string message)
    {
        if (BirthdayMailConfig.Instance.Notify) Notify.Event(NotificationEvent.JsCustom).Send(message);
    }

    private void ResetAfterStop()
    {
        _triggers.ClearTriggers();
        RunnerContext.Instance.ClearCombatScenes();
        RunnerContext.Instance.SuspendableDictionary.Clear();
        RunnerContext.Instance.isAutoFetchDispatch = false;
    }

    // 전투·낙하·사망 중에는 메뉴가 열리지 않을 수 있어 일곱신상으로 옮긴다. 실패해도 언어는 바꿔 본다.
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
}
