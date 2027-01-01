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
