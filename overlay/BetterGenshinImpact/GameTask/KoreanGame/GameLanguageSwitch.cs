using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Input;
using BetterGenshinImpact.Core.Script;
using BetterGenshinImpact.GameTask.Common;
using BetterGenshinImpact.GameTask.Common.BgiVision;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Runtime;
using Microsoft.Extensions.Logging;
using OpenCvSharp;
using Vanara.PInvoke;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: 게임 언어를 바꾸고 결과를 화면에서 확인한다. 스크립트에서 gameLanguageSwitch 로 부른다.
/// 화면을 확인하지 못하면 누르지 않으며, 끝내 확인하지 못하면 설정 그룹 전체를 멈춘다.
/// </summary>
public partial class GameLanguageSwitch(GameRuntime runtime, CancellationToken ct)
{
    // 언어를 바꾼 회차는 다음 회차에서 확인하므로 한 번의 확인 몫을 더한다.
    private const int Attempts = 4;

    // 게임 로딩을 기다리는 시간. 원본 자동 진입이 멈추는 5분에 맞춘다.
    private const int LoadingWaitSeconds = 300;

    // 파이몬 메뉴의 설정(톱니바퀴) 아이콘. 글자가 없어 좌표를 쓴다. 기존 Language 스크립트의 값이며 게임에서 확인하지 않았다.
    private const double SettingsIconX = 50, SettingsIconY = 830;

    private readonly ILogger<GameLanguageSwitch> _logger = App.GetLogger<GameLanguageSwitch>();

    /// <summary>바꾸기 전의 게임 언어. 화면에서 읽지 못했으면 null</summary>
    public string? PreviousLanguage { get; private set; }

    /// <param name="language">"간체 중국어"·"简体中文" 또는 "한국어"</param>
    /// <param name="closeGameOnFail">끝내 확인하지 못하면 게임도 끈다. 다른 언어인 채로 우편을 받지 않게 할 때 쓴다.</param>
    public Task SwitchTo(string language, bool closeGameOnFail = false) =>
        FailureReport.Observed(Switch(language, closeGameOnFail));

    private async Task Switch(string language, bool closeGameOnFail)
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        var target = language switch
        {
            "간체 중국어" or KoreanScreenRules.Chinese => KoreanScreenRules.Chinese,
            KoreanScreenRules.Korean => KoreanScreenRules.Korean,
            _ => throw new ArgumentException($"지원하지 않는 게임 언어입니다: {language}"),
        };

        var reason = await TrySwitch(target);
        if (reason.Length == 0) return;

        var action = closeGameOnFail ? "작업을 멈추고 게임을 끕니다" : "작업을 멈춥니다";
        throw await FailureReport.StopAsync(runtime, _logger,
            $"게임 언어를 {target}(으)로 바꾸지 못해 {action}: {reason}", "ko-language-fail", ct, closeGameOnFail);
    }

    // 한국어판: 성공하면 빈 문자열, 아니면 이유를 돌려준다. 그룹은 멈추지 않는다.
    private async Task<string> TrySwitch(string target)
    {
        // 게임이 로딩 중이면 아무것도 누르지 않고 조작할 수 있는 화면을 기다린다.
        // 다른 메뉴가 열려 있어 못 알아본 경우는 아래의 ESC 처리가 맡는다.
        for (var second = 0; second < LoadingWaitSeconds && !IsGameReady(); second++)
        {
            await runtime.Delay(1000, ct);
        }

        var reason = "";
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                // 바꾼 직후의 판정을 믿지 않고, 설정 화면을 다시 열어 확인한 것만 성공으로 본다.
                reason = await VerifyOrChange(target);
                if (reason.Length == 0)
                {
                    await ReturnToMain();
                    _logger.LogInformation("게임 언어 확인: {Language}", target);
                    return "";
                }
            }
            catch (System.Exception e) when (e is not (OperationCanceledException or NormalEndException))
            {
                reason = e.Message;
                _logger.LogDebug(e, "게임 언어 전환 중 예외");
            }

            _logger.LogWarning("게임 언어 전환 {Attempt}/{Max}: {Reason}", attempt, Attempts, reason);
        }

        return reason;
    }

    private bool IsGameReady()
    {
        using var capture = runtime.CaptureToRectArea();
        return Bv.IsInGameReadyUi(capture);
    }

    // 한국어판: 설정 화면에서 언어를 읽고 주 화면으로 돌아간다. 읽기 실패는 호출자가 처리한다.
    internal async Task<string?> ReadCurrentLanguage()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        // 한국어판: 화면 글자를 한 번 놓쳤다고 그날 끼워 넣기를 포기하지 않도록 다시 읽는다.
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                PreviousLanguage = null;
                var reason = await VerifyOrChange(null);
                await ReturnToMain();
                if (reason.Length == 0) return PreviousLanguage;
                _logger.LogDebug("현재 게임 언어 읽기 {Attempt}/{Max}: {Reason}", attempt, Attempts, reason);
            }
            catch (System.Exception e) when (e is not OperationCanceledException && !ct.IsCancellationRequested)
            {
                _logger.LogDebug(e, "현재 게임 언어를 읽지 못했습니다");
            }
        }

        return null;
    }

    // 한국어판: 설정 값을 화면 언어와 대조한다. 대상이 지정된 경우에만 언어를 바꾼다.
    private async Task<string> VerifyOrChange(string? target)
    {
        await ReturnToMain();
        Press(User32.VK.VK_ESCAPE);
        if (!await WaitFor(KoreanScreenRules.IsPaimonMenu))
        {
            return "파이몬 메뉴를 확인하지 못했습니다";
        }

        await Click(SettingsIconX, SettingsIconY);
        ScreenText? tab = null;
        if (!await WaitFor(texts => (tab = KoreanScreenRules.FindLanguageTab(texts)) != null))
        {
            return "설정 화면을 확인하지 못했습니다";
        }

        await Click(tab!.Value);
        (ScreenText Item, string Name)? current = null;
        ScreenText? currentTab = null;
        if (!await WaitFor(texts =>
            {
                currentTab = KoreanScreenRules.FindLanguageTab(texts);
                current = KoreanScreenRules.FindCurrentLanguage(texts);
                return currentTab != null && current != null && !KoreanScreenRules.IsLanguageListOpen(texts);
            }))
        {
            return "언어 설정 화면을 확인하지 못했습니다";
        }

        PreviousLanguage ??= current!.Value.Name;
        if (target == null)
        {
            return current!.Value.Name == KoreanScreenRules.UiLanguageOf(currentTab!.Value)
                ? "" : "선택 칸과 화면의 언어가 다릅니다";
        }

        if (current!.Value.Name == target && KoreanScreenRules.UiLanguageOf(currentTab!.Value) == target)
        {
            return "";
        }

        if (current.Value.Name == target)
        {
            return $"선택 칸은 {target}인데 화면 글자가 다릅니다";
        }

        var selectBox = current.Value.Item;
        await Click(selectBox);
        if (!await WaitFor(KoreanScreenRules.IsLanguageListOpen))
        {
            return "언어 목록이 펼쳐지지 않았습니다";
        }

        if (!await SelectFromList(target, selectBox))
        {
            return $"언어 목록에서 {target}를 찾지 못했습니다";
        }

        await runtime.Delay(2000, ct);
        return $"{target} 선택 후 다시 확인합니다";
    }

    private async Task<bool> SelectFromList(string target, ScreenText selectBox)
    {
        // 목록을 맨 위로 올린 뒤 내려가며 찾는다.
        const int pages = 8;
        for (var page = 0; page <= pages; page++)
        {
            var texts = Read();
            var item = KoreanScreenRules.FindListItem(texts, target, selectBox);
            if (item != null)
            {
                await Click(item.Value);
                return true;
            }

            if (!KoreanScreenRules.IsLanguageListOpen(texts))
            {
                return false;
            }

            runtime.GameRegion1080PPosMove(selectBox.CenterX, selectBox.CenterY + 100);
            await runtime.Delay(200, ct);
            // 첫 번째는 맨 위로, 그 뒤로는 조금씩 아래로
            var steps = page == 0 ? 20 : 2;
            for (var i = 0; i < steps; i++)
            {
                InputHub.Foreground.Mouse.VerticalScroll(page == 0 ? 1 : -1);
                await runtime.Delay(50, ct);
            }

            await runtime.Delay(600, ct);
        }

        return false;
    }

    // 주 화면이 보일 때까지 ESC 를 누른다. Enter 는 누르지 않는다.
    private async Task ReturnToMain()
    {
        for (var i = 0; i < 8; i++)
        {
            if (await ReviveIfDown()) continue;

            using (var capture = runtime.CaptureToRectArea())
            {
                if (Bv.IsInMainUi(capture))
                {
                    return;
                }
            }

            Press(User32.VK.VK_ESCAPE);
            await runtime.Delay(1200, ct);
        }

        throw new InvalidOperationException("게임 주 화면으로 돌아가지 못했습니다");
    }

    // 화면이 조건을 만족할 때까지 기다린다.
    private async Task<bool> WaitFor(Func<IReadOnlyList<ScreenText>, bool> condition)
    {
        for (var i = 0; i < 5; i++)
        {
            await runtime.Delay(800, ct);
            if (condition(Read()))
            {
                return true;
            }
        }

        return false;
    }

    private List<ScreenText> Read()
    {
        using var capture = runtime.CaptureToRectArea();
        return KoreanScreenReader.ReadAll(capture);
    }

    private static void Press(User32.VK key) => InputHub.Foreground.Keyboard.KeyPress(key);

    private Task Click(ScreenText text) => Click(text.CenterX, text.CenterY);

    // 마우스를 옮기자마자 누르면 게임이 놓칠 수 있어 잠시 머문 뒤 누른다.
    private async Task Click(double x, double y)
    {
        runtime.GameRegion1080PPosMove(x, y);
        await runtime.Delay(400, ct);
        runtime.GameRegion1080PPosClick(x, y);
    }
}
