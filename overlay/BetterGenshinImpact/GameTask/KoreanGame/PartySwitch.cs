using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Input;
using BetterGenshinImpact.Core.Script;
using BetterGenshinImpact.Core.Simulator.Extensions;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Common;
using BetterGenshinImpact.GameTask.Common.BgiVision;
using BetterGenshinImpact.GameTask.Common.Element.Assets;
using BetterGenshinImpact.GameTask.Common.Job;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Helpers;
using BetterGenshinImpact.Service;
using BetterGenshinImpact.Service.Notification;
using BetterGenshinImpact.Service.Notification.Model.Enum;
using Microsoft.Extensions.Logging;
using Vanara.PInvoke;
using Wpf.Ui.Violeta.Controls;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: 파티 화면의 좌측 하단 파티 이름을 읽으며 E 키로 다음 파티로 넘겨 목표 파티를 찾고 F 키로 출전시킨다.
/// 스크립트에서 partySwitch 로 부른다. 목록을 스크롤하지 않고 게임 언어와 무관하게 동작한다.
/// 출전 뒤 파티 화면을 다시 열어 이름을 확인하며, 확인하지 못하면 설정 그룹 전체를 멈춘다.
/// </summary>
public class PartySwitch(GameRuntime runtime, CancellationToken ct)
{
    // 파티는 최대 20개이며 한 바퀴를 돌면 처음 파티로 돌아온다.
    private const int MaxPresses = 22;

    // 현재 파티 이름 칸의 너비(1080p 기준). 원본 SwitchPartyTask 와 같다.
    private const int NameWidth1080 = 350;

    private readonly ILogger<PartySwitch> _logger = App.GetLogger<PartySwitch>();

    /// <summary>파티를 바꾸고, 못 바꾸면 설정 그룹을 멈춘다.</summary>
    /// <param name="partyName">파티 화면에 적힌 파티 이름. 한글·한자·영문 모두 된다.</param>
    public async Task SwitchTo(string partyName)
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        var reason = await TrySwitchTo(partyName);
        if (reason.Length > 0)
        {
            Fail(partyName ?? "", reason);
        }
    }

    /// <summary>파티를 바꾸고, 못 바꿔도 멈추지 않는다. 성공하면 빈 문자열, 아니면 이유를 돌려준다.</summary>
    public async Task<string> TrySwitchTo(string partyName)
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        var target = Normalize(partyName ?? "");
        if (target.Length == 0)
        {
            return "파티 이름이 비어 있습니다";
        }

        var reason = "";
        var seen = new List<string>();

        // 한국어판: 파티가 바뀔 수 있으므로 기억해 둔 파티 정보를 지워 다시 읽게 한다.
        RunnerContext.Instance.ClearCombatScenes();
        RunnerContext.Instance.PartyName = null;

        try
        {
            reason = await Run(partyName!, target, seen);
        }
        catch (System.Exception e) when (e is not (OperationCanceledException or NormalEndException))
        {
            reason = e.Message;
            _logger.LogDebug(e, "파티 전환 중 예외");
        }

        return reason.Length > 0 && seen.Count > 0
            ? $"{reason} (읽은 이름: {string.Join(", ", seen)})"
            : reason;
    }

    // 성공하면 빈 문자열, 아니면 이유를 돌려준다.
    private async Task<string> Run(string partyName, string target, List<string> seen)
    {
        if (!await Open())
        {
            return "파티 화면을 열지 못했습니다";
        }

        try
        {
            var current = await ReadStable();
            Remember(seen, current);
            if (Matches(target, current))
            {
                // 파티 화면은 출전 중인 파티에서 열리므로 이미 목표 파티다.
                _logger.LogInformation("이미 파티 [{Name}]입니다", partyName);
                return "";
            }

            var start = Primary(current);
            var found = false;
            var unreadable = 0;
            for (var press = 1; press <= MaxPresses; press++)
            {
                Press(User32.VK.VK_E);
                var names = await ReadStable();
                Remember(seen, names);
                if (Matches(target, names))
                {
                    found = true;
                    break;
                }

                unreadable = names.Count == 0 ? unreadable + 1 : 0;
                if (unreadable >= 4)
                {
                    return "파티 이름을 읽지 못했습니다";
                }

                // 한 바퀴를 돌아 처음 파티로 돌아오면 이 이름의 파티가 없다.
                if (start.Length > 0 && Primary(names) == start)
                {
                    return $"파티 [{partyName}]을(를) 찾지 못했습니다";
                }
            }

            if (!found)
            {
                return $"파티 [{partyName}]을(를) 찾지 못했습니다";
            }

            Press(User32.VK.VK_F);
            _logger.LogInformation("파티 [{Name}] 출전을 눌렀습니다", partyName);
            await runtime.Delay(1500, ct);
        }
        finally
        {
            await Leave();
        }

        // 눌렀다는 것만으로 성공으로 보지 않고, 화면을 다시 열어 출전 중인 파티를 확인한다.
        if (!await Open())
        {
            return "출전 뒤 파티 화면을 다시 열지 못했습니다";
        }

        try
        {
            var after = await ReadStable();
            Remember(seen, after);
            if (!Matches(target, after))
            {
                return "출전을 눌렀지만 파티가 바뀌지 않았습니다";
            }

            _logger.LogInformation("파티 확인: {Name}", partyName);
            return "";
        }
        finally
        {
            await Leave();
        }
    }

    // 이름이 두 번 연속 같게 읽힐 때까지 기다린다. 읽은 글자는 한국어·중국어 모델 순이다.
    private async Task<List<string>> ReadStable()
    {
        var last = "";
        List<string> names = [];
        for (var i = 0; i < 8; i++)
        {
            await runtime.Delay(500, ct);
            names = ReadNames();
            var key = Primary(names);
            if (key.Length > 0 && key == last)
            {
                return names;
            }

            last = key;
        }

        return names;
    }

    // 파티 이름 칸을 두 모델로 읽는다. 글자가 있는 모델의 결과만 돌려준다.
    private List<string> ReadNames()
    {
        using var capture = runtime.CaptureToRectArea();
        using var button = capture.Find(ElementRecognition.Get("PartyBtnChooseView", capture));
        if (!button.IsExist())
        {
            return [];
        }

        var scale = runtime.SystemInfo.AssetScale;
        var roi = new OpenCvSharp.Rect((int)(button.Right / scale), (int)(button.Top / scale),
            NameWidth1080, (int)(button.Height / scale));
        var result = new List<string>();
        foreach (var (chinese, korean) in new[] { (false, true), (true, false) })
        {
            var text = string.Concat(KoreanScreenReader.Read(capture, roi, chinese, korean)
                .OrderBy(t => t.X).Select(t => t.Text));
            if (Normalize(text).Length > 0)
            {
                result.Add(text.Trim());
            }
        }

        return result;
    }

    private static string Primary(List<string> names) => names.Count == 0 ? "" : Normalize(names[0]);

    private static void Remember(List<string> seen, List<string> names)
    {
        if (names.Count > 0 && !seen.Contains(names[0]))
        {
            seen.Add(names[0]);
        }
    }

    private static string Normalize(string text) => PartyNameMatcher.Normalize(text);

    private static bool Matches(string target, List<string> names) => PartyNameMatcher.Matches(target, names);

    private async Task<bool> Open()
    {
        using (var capture = runtime.CaptureToRectArea())
        {
            if (Bv.IsInPartyViewUi(capture))
            {
                return true;
            }
        }

        await new ReturnMainUiTask(runtime).Start(ct);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            InputHub.Foreground.SimulateAction(GIActions.OpenPartySetupScreen);
            for (var i = 0; i < 7; i++)
            {
                await runtime.Delay(600, ct);
                using var capture = runtime.CaptureToRectArea();
                if (Bv.IsInPartyViewUi(capture))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private async Task Leave()
    {
        try
        {
            Press(User32.VK.VK_ESCAPE);
            await runtime.Delay(500, ct);
            await new ReturnMainUiTask(runtime).Start(ct);
        }
        catch (System.Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogDebug(e, "파티 화면 닫기 실패");
        }
    }

    private static void Press(User32.VK key) => InputHub.Foreground.Keyboard.KeyPress(key);

    private void Fail(string partyName, string reason)
    {
        var message = $"파티 [{partyName}](으)로 바꾸지 못해 작업을 멈춥니다: {reason}";
        try
        {
            using var capture = runtime.CaptureToRectArea();
            message += $" (화면: {KoreanScreenReader.SaveScreenshot(capture, "ko-party-fail")})";
        }
        catch (System.Exception e)
        {
            _logger.LogDebug(e, "실패 화면 저장 실패");
        }

        _logger.LogError("{Message}", message);
        Notify.Event(NotificationEvent.TaskError).Error(message);
        UIDispatcherHelper.Invoke(() => Toast.Error(message));
        // 스크립트 예외만 던지면 설정 그룹의 다음 항목이 계속 실행되므로 작업 정지를 요청한다.
        App.GetService<TaskStopService>()?.StopAll(TaskStopReason.UserRequested);
        throw new NormalEndException(message);
    }
}
