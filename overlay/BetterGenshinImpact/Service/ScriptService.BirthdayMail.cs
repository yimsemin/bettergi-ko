using System;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Service.Notification;
using BetterGenshinImpact.Service.Notification.Model.Enum;
using BetterGenshinImpact.Service.Ui;
using Microsoft.Extensions.Logging;

namespace BetterGenshinImpact.Service;

public partial class ScriptService
{
    // 한국어판: 다음 작업이나 그룹이 같은 날 다시 기다리지 않게 한다.
    private static DateTime? _birthdayMailHandled;

    // 한국어판: 원래 그룹과 끼운 그룹 모두에서 생일 편지를 먼저 기다린다.
    private ScheduledInterrupt.Interrupt BirthdayMailInterrupt(GameRuntime runtime, ScriptGroupProject project,
        RestorePoint restore, CancellationToken ct)
    {
        var pauseReported = false;
        return new ScheduledInterrupt.Interrupt(
            () => BirthdayMailConfig.Instance.Enabled
                ? BirthdayMailTime.NextStart(DateTime.Now, _birthdayMailHandled, BirthdayMailConfig.Instance.Skipped)
                : DateTime.MaxValue,
            stopped => WaitForBirthdayMail(runtime, project, restore, stopped, ct),
            due => _birthdayMailHandled = due,
            OnPaused: () =>
            {
                if (pauseReported) return;
                pauseReported = true;
                FailureReport.Report(_logger, "일시정지 중이라 게임을 한국어로 바꾸지 못했습니다. 생일 편지를 한국어로 받으려면 새벽 1시 전에 재개해 주세요.");
            },
            OnStuck: () => FailureReport.Report(_logger,
                $"생일 편지를 기다릴 시각이 되었지만 '{project.Name}' 작업이 멈추지 않습니다. 게임을 확인해 주세요."));
    }

    // 한국어판: 생일 편지 뒤에는 직전 언어로 되돌리고, 끼운 그룹에서 기다렸으면 그 문구로 돌아간다.
    private async Task WaitForBirthdayMail(GameRuntime runtime, ScriptGroupProject project, RestorePoint restore,
        bool stopped, CancellationToken ct, bool restoreChinese = false)
    {
        var action = stopped ? "다시 시작" : "시작";
        var end = DateTime.Now.Date + BirthdayMailTime.End;
        _logger.LogInformation("생일 편지를 한국어로 받으려고 게임을 한국어로 바꿉니다. {End:H:mm} 뒤에 {Project} 작업을 {Action}합니다",
            end, project.Name, action);

        var tracker = HomeRunTracker.Instance;
        var previous = tracker.Current.Interlude;
        tracker.SetInterlude("생일 편지를 한국어로 기다리는 중");
        ResetAfterStop();
        await new GameLanguageSwitch(runtime, ct).MoveToSafePlace(closeGameOnFail: true);

        // 한국어판: 한국어로 바꾸지 못하면 중국어로 편지를 받지 않게 게임을 끈다.
        var toKorean = new GameLanguageSwitch(runtime, ct);
        bool FromChinese() => restoreChinese || toKorean.PreviousLanguage == KoreanScreenRules.Chinese;
        var done = false;
        try
        {
            await toKorean.SwitchTo(KoreanScreenRules.Korean, closeGameOnFail: true);
            if (DateTime.Now < end)
            {
                NotifyBirthdayMail($"게임을 한국어로 바꾸고 {end:H시 m분}까지 생일 편지를 기다립니다.");
            }

            // 한국어판: 절전에서 깨어나거나 시계가 바뀌어도 PC 시각을 다시 본다.
            while (DateTime.Now < end)
            {
                await Task.Delay(1000, ct);
            }

            // 한국어판: 편지가 열 때의 언어로 남을 수 있어 한국어인 동안 편지함을 열어 둔다.
            await new GameLanguageSwitch(runtime, ct).OpenMailbox();

            if (FromChinese())
            {
                await new GameLanguageSwitch(runtime, ct).SwitchTo(KoreanScreenRules.Chinese);
            }
            done = true;
        }
        catch (System.Exception e) when (e is not (NormalEndException or OperationCanceledException) && !ct.IsCancellationRequested)
        {
            _logger.LogDebug(e, "생일 편지의 언어 전환 중 오류");
            var message = $"생일 편지를 기다리다 오류가 나 전체 작업을 멈춥니다: {e.Message}";
            FailureReport.Report(_logger, message);
            tracker.GroupStopped(message);
            throw new NormalEndException(message);
        }
        finally
        {
            // 한국어판: 끼운 그룹에서 실패해도 원래 작업에 적어 둔 언어와 위치를 유지한다.
            if (!done && FromChinese()) restore.Language ??= KoreanScreenRules.Chinese;
        }

        ResetAfterStop();
        tracker.SetInterlude(previous);
        _logger.LogInformation("생일 편지를 다 기다렸습니다. {Project} 작업을 {Action}합니다", project.Name, action);
        NotifyBirthdayMail($"생일 편지를 다 기다렸습니다. '{project.Name}' 작업을 {action}합니다.");
    }

    private static void NotifyBirthdayMail(string message)
    {
        if (BirthdayMailConfig.Instance.Notify) Notify.Event(NotificationEvent.JsCustom).Send(message);
    }
}
