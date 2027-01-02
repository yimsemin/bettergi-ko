using System;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Input;
using BetterGenshinImpact.Core.Plugins;
using BetterGenshinImpact.Core.Recognition;
using BetterGenshinImpact.Core.Script;
using BetterGenshinImpact.Core.Simulator.Extensions;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.AutoPathing;
using BetterGenshinImpact.GameTask.AutoPathing.Model;
using BetterGenshinImpact.GameTask.AutoPathing.Model.Enum;
using BetterGenshinImpact.GameTask.AutoTrackPath;
using BetterGenshinImpact.GameTask.Common;
using BetterGenshinImpact.GameTask.Common.BgiVision;
using BetterGenshinImpact.GameTask.Common.Map.Maps.Base;
using BetterGenshinImpact.Service;
using Microsoft.Extensions.Logging;
using OpenCvSharp;
using Vanara.PInvoke;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 기다리기 전후에 하는 일. 안전한 곳으로 옮기기와 편지함 열어 보기.
public partial class GameLanguageSwitch
{
    // 한국어판: 몬드 '바람이 시작되는 곳'의 일곱신상. 원본 tp.json의 좌표다.
    private const double SafeX = -1265.917, SafeY = 1928.381;

    // 한국어판: 원본처럼 워프한 곳에서 신상 쪽으로 걸어가 회복한다. tp.json의 도착 좌표에서 신상 5m 앞이다.
    private const double HealX = -1266.271, HealY = 1933.368;

    // 한국어판: 옮긴 뒤 다른 작업이 돌지 않아 아직 신상 옆에 있다.
    private static bool _atSafePlace;

    // 한국어판: 옮기려고 중국어로 바꾼 뒤 아직 되돌리지 못했다. 도중에 멈춰도 원래 언어를 잊지 않게 한다.
    private static bool _restoreKorean;

    // 한국어판: 실패해 멈추면서 중국어에서 한국어로 바꿨다.
    private static bool _leftChinese;

    /// <summary>실패 정지가 중국어에서 한국어로 바꿨으면 한 번만 true. 이어 갈 때 중국어로 되돌린다.</summary>
    internal static bool TakeLeftChinese()
    {
        var left = _leftChinese;
        _leftChinese = false;
        return left;
    }

    /// <summary>멈추기 전에 한국어로 바꾼다. 바꾸지 못하면 false.</summary>
    internal async Task<bool> TryLeaveKorean()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        try
        {
            if ((await TrySwitch(KoreanScreenRules.Korean)).Length > 0) return false;
            if (PreviousLanguage == KoreanScreenRules.Chinese) _leftChinese = true;
            return true;
        }
        catch (System.Exception e) when (e is not (OperationCanceledException or NormalEndException) && !ct.IsCancellationRequested)
        {
            _logger.LogDebug(e, "멈추기 전 언어 전환 실패");
            return false;
        }
    }

    /// <summary>캐릭터를 움직이는 작업이 돌거나 새로 실행할 때 앞서 옮긴 기록을 지운다.</summary>
    internal static void ForgetSafePlace() => (_atSafePlace, _restoreKorean) = (false, false);

    /// <summary>
    /// 전투 불능이면 부활하고 몬드의 일곱신상 옆으로 옮겨 회복한다. 이미 옮겨 둔 채면 부활만 확인한다.
    /// 원본의 지도 이동은 중국어만 읽어, 한국어 게임이면 중국어로 바꿔 옮긴 뒤 되돌린다. 옮기지 못하면 알리고 이어 간다.
    /// </summary>
    /// <param name="closeGameOnFail">언어를 바꾸거나 되돌리지 못하면 게임도 끈다.</param>
    public Task MoveToSafePlace(bool closeGameOnFail) => FailureReport.Observed(Move(closeGameOnFail));

    private async Task Move(bool closeGameOnFail)
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        if (_atSafePlace)
        {
            try
            {
                // 부활하면 _atSafePlace 가 꺼져 다시 옮긴다.
                await ReturnToMain();
                if (_atSafePlace) return;
            }
            catch (InvalidOperationException e)
            {
                _logger.LogDebug(e, "옮겨 둔 상태를 확인하지 못해 다시 옮깁니다");
            }
        }

        var language = await new GameLanguageSwitch(runtime, ct).ReadCurrentLanguage();
        if (language == null && !_restoreKorean)
        {
            _logger.LogWarning("게임 언어를 읽지 못해 안전한 곳으로 옮기지 않고 이어 갑니다");
            return;
        }

        var korean = _restoreKorean || language == KoreanScreenRules.Korean;
        if (korean)
        {
            _restoreKorean = true;
            await new GameLanguageSwitch(runtime, ct).SwitchTo(KoreanScreenRules.Chinese, closeGameOnFail);
        }

        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            limit.CancelAfter(TimeSpan.FromMinutes(2));
            try
            {
                var config = ConfigService.Config ?? throw new InvalidOperationException("설정을 읽지 못했습니다");
                await Pluggable.Get<ITpTaskFactory>().Create(runtime, config, limit.Token).Tp(SafeX, SafeY);
                var statue = new WaypointForTrack(new Waypoint
                {
                    X = HealX,
                    Y = HealY,
                    Type = WaypointType.Path.Code,
                    MoveMode = MoveModeEnum.Walk.Code,
                }, nameof(MapTypes.Teyvat), config.PathingConditionConfig.MapMatchingMethod);
                await new PathExecutor(runtime, config, limit.Token).MoveTo(statue);
                InputHub.Foreground.SimulateAction(GIActions.Drop);
                await runtime.Delay((int)(config.TpConfig.HpRestoreDuration * 1000), limit.Token);
                _atSafePlace = true;
            }
            catch (System.Exception e) when (!ct.IsCancellationRequested)
            {
                _logger.LogWarning("안전한 곳으로 옮기지 못했습니다. 그대로 이어 갑니다: {Reason}", e.Message);
            }
        }

        if (korean)
        {
            await new GameLanguageSwitch(runtime, ct).SwitchTo(KoreanScreenRules.Korean, closeGameOnFail);
            _restoreKorean = false;
        }
    }

    /// <summary>편지함을 열었다가 닫는다. 받기 단추는 누르지 않는다. 열지 못하면 알리고 이어 간다.</summary>
    public async Task OpenMailbox()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        try
        {
            await ReturnToMain();
            Press(User32.VK.VK_ESCAPE);
            if (!await WaitFor(KoreanScreenRules.IsPaimonMenu))
            {
                throw new InvalidOperationException("파이몬 메뉴를 확인하지 못했습니다");
            }

            if (!ClickMailIcon())
            {
                throw new InvalidOperationException("우편 아이콘을 찾지 못했습니다");
            }

            await runtime.Delay(3000, ct);
            await ReturnToMain();
            _logger.LogInformation("편지함을 열었다가 닫았습니다");
        }
        catch (System.Exception e) when (e is not (OperationCanceledException or NormalEndException) && !ct.IsCancellationRequested)
        {
            FailureReport.Report(_logger, $"편지함을 열어 보지 못했습니다: {e.Message}");
            try
            {
                await ReturnToMain();
            }
            catch (InvalidOperationException back)
            {
                // 편지함 때문에 전체 작업을 멈추지 않는다. 다음 언어 전환이 화면을 다시 확인한다.
                _logger.LogDebug(back, "편지함을 닫지 못했습니다");
            }
        }
    }

    // 한국어판: 원본의 그림은 새 우편 표시(빨간 점)까지 담고 있어, 점 아래의 봉투만 잘라 찾는다.
    private bool ClickMailIcon()
    {
        using var capture = runtime.CaptureToRectArea();
        using var marked = GameTaskManager.LoadAssetImage(@"Common\Element", "esc_mail_reward.png",
            capture.Width, capture.Height);
        var top = marked.Height * 35 / 100;
        using var envelope = new Mat(marked, new Rect(0, top, marked.Width * 85 / 100, marked.Height - top)).Clone();
        using var icon = capture.Find(new RecognitionObject
        {
            RecognitionType = RecognitionTypes.TemplateMatch,
            TemplateImageMat = envelope,
            RegionOfInterest = new Rect(0, capture.Height / 2, capture.Width / 10, capture.Height / 2),
        }.InitTemplate());
        if (!icon.IsExist()) return false;
        icon.Click();
        return true;
    }

    // 한국어판: 전투 불능 화면은 ESC가 통하지 않고 주 화면 아이콘이 보여, 단추 글자로 알아보고 누른다.
    private async Task<bool> ReviveIfDown()
    {
        ScreenText? button;
        using (var capture = runtime.CaptureToRectArea())
        {
            button = KoreanScreenRules.FindReviveButton(
                KoreanScreenReader.Read(capture, new Rect(660, 810, 600, 270)));
        }

        if (button == null) return false;
        _logger.LogWarning("전투 불능 화면이라 부활합니다");
        _atSafePlace = false;
        await Click(button.Value);
        await runtime.Delay(3000, ct);
        for (var second = 0; second < 30; second++)
        {
            using (var capture = runtime.CaptureToRectArea())
            {
                if (Bv.IsInMainUi(capture)) break;
            }

            await runtime.Delay(1000, ct);
        }

        return true;
    }
}
