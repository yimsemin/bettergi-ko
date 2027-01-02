using System;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Common;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Helpers;
using BetterGenshinImpact.Service;
using BetterGenshinImpact.Service.Notification;
using BetterGenshinImpact.Service.Notification.Model.Enum;
using BetterGenshinImpact.Service.Ui;
using Microsoft.Extensions.Logging;
using Wpf.Ui.Violeta.Controls;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 이어 갈 수 없는 실패를 알리고 설정 그룹을 멈추는 방법
internal static class FailureReport
{
    /// <summary>로그, 알림, 화면 안내로 알린다.</summary>
    public static void Report(ILogger logger, string message)
    {
        logger.LogError("{Message}", message);
        Notify.Event(NotificationEvent.TaskError).Error(message);
        try
        {
            UIDispatcherHelper.Invoke(() => Toast.Error(message));
        }
        catch (Exception e)
        {
            // 화면 안내가 실패해도 그룹을 멈추는 일은 계속해야 한다.
            logger.LogDebug(e, "화면 안내 표시 실패");
        }
    }

    /// <summary>스크립트에 돌려주는 작업의 실패를 읽은 것으로 표시한다.</summary>
    /// <remarks>
    /// 그룹을 멈추면 스크립트가 그 실패를 받기 전에 끝나, 나중에 처리하지 않은 오류로 한 번 더 기록된다.
    /// 스크립트가 받는 작업과 예외는 그대로다.
    /// </remarks>
    public static Task Observed(Task task)
    {
        _ = task.ContinueWith(failed => failed.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return task;
    }

    /// <summary>실패 화면을 남기고 알린 뒤 설정 그룹 전체를 멈춘다. 돌려준 예외를 던져야 한다.</summary>
    /// <remarks>생일 편지 기능을 켰으면 멈춘 뒤의 편지가 중국어로 오지 않게 한국어로 바꾸고, 못 바꾸면 게임을 끈다.</remarks>
    public static async Task<NormalEndException> StopAsync(GameRuntime runtime, ILogger logger, string message,
        string screenshot, CancellationToken ct, bool closeGame = false)
    {
        try
        {
            using var capture = runtime.CaptureToRectArea();
            message += $" (화면: {KoreanScreenReader.SaveScreenshot(capture, screenshot)})";
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "실패 화면 저장 실패");
        }

        Report(logger, message);
        // 정지 요청을 쓰므로, 홈이 사용자의 정지와 가리도록 이유를 먼저 남긴다.
        HomeRunTracker.Instance.GroupStopped(message);
        if (!closeGame && BirthdayMailConfig.Instance.Enabled && !await new GameLanguageSwitch(runtime, ct).TryLeaveKorean())
        {
            Report(logger, "게임을 한국어로 바꾸지 못해 게임을 끕니다.");
            closeGame = true;
        }

        // 스크립트 예외만 던지면 설정 그룹의 다음 항목이 계속 실행되므로 작업 정지를 요청한다.
        App.GetService<TaskStopService>()?.StopAll(TaskStopReason.UserRequested);
        if (closeGame)
        {
            SystemControl.CloseGame();
        }

        return new NormalEndException(message);
    }
}
