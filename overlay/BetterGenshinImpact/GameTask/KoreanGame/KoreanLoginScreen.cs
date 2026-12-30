using System;
using System.Linq;
using BetterGenshinImpact.GameTask.Model.Area;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.GameTask.Common;
using Microsoft.Extensions.Logging;
using OpenCvSharp;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 원본의 "자동 진입"은 중국어 글자 이미지만 찾는다. 한국어 화면과, 이미지를 놓친 중국어 간체 화면은
// 글자를 읽어 통과한다.
// 안내 문구를 읽지 못하면 누르지 않고, 확인용 화면을 log 폴더에 남긴다.
internal sealed class KoreanLoginScreen
{
    // 원본 Recognition.json 의 ChooseEnterGame, EnterGame 영역과 같다.
    private static readonly Rect PopupButtonArea = new(685, 595, 549, 64);
    private static readonly Rect EnterPromptArea = new(640, 540, 640, 540);

    // 시작 화면의 문 위치
    private const double DoorX = 960, DoorY = 580;

    // 이 시간이 지날 때마다 통과하지 못한 화면을 저장한다.
    private static readonly int[] SnapshotSeconds = [30, 90, 180];

    private readonly DateTime _start = DateTime.Now;
    private int _snapshots;
    private string _lastSeen = "";
    private bool _broken;

    public bool TryClick(GameRuntime runtime, ImageRegion capture, ILogger logger)
    {
        if (_broken)
        {
            return false;
        }

        try
        {
            var popup = KoreanScreenReader.Read(capture, PopupButtonArea);
            var button = popup.FirstOrDefault(t =>
                KoreanScreenRules.IsKoreanEnterButton(t.Text) || KoreanScreenRules.IsChineseEnterButton(t.Text));
            if (button.Text != null)
            {
                logger.LogInformation("로그인 팝업: \"{Text}\" 누름", button.Text);
                runtime.GameRegion1080PPosClick(button.CenterX, button.CenterY);
                return true;
            }

            var texts = KoreanScreenReader.Read(capture, EnterPromptArea);
            var chinese = texts.FirstOrDefault(t => KoreanScreenRules.IsChineseEnterPrompt(t.Text));
            if (chinese.Text != null)
            {
                logger.LogInformation("중국어 로그인 화면: \"{Text}\" 확인, 누름", chinese.Text);
                runtime.GameRegion1080PPosClick(chinese.CenterX, chinese.CenterY);
                return true;
            }

            var prompt = texts.FirstOrDefault(t => KoreanScreenRules.IsKoreanEnterPrompt(t.Text));
            if (prompt.Text != null)
            {
                logger.LogInformation("한국어 로그인 화면: \"{Text}\" 확인, 누름", prompt.Text);
                if (KoreanScreenRules.IsPressToStart(prompt.Text))
                {
                    // 안내 글자가 아니라 가운데의 문을 눌러야 진행된다.
                    runtime.GameRegion1080PPosClick(DoorX, DoorY);
                }
                else
                {
                    runtime.GameRegion1080PPosClick(prompt.CenterX, prompt.CenterY);
                }

                return true;
            }

            // 실제 문구를 알 수 있도록 읽은 한글을 남긴다.
            var seen = string.Join(" / ", texts.Where(t => t.Text.Any(c => c is >= '가' and <= '힣')).Select(t => t.Text));
            if (seen.Length > 0 && seen != _lastSeen)
            {
                _lastSeen = seen;
                logger.LogInformation("한국어 로그인 화면에서 읽은 글자: {Text}", seen);
            }

            if (_snapshots < SnapshotSeconds.Length && (DateTime.Now - _start).TotalSeconds >= SnapshotSeconds[_snapshots])
            {
                var path = KoreanScreenReader.SaveScreenshot(capture, $"ko-login-{++_snapshots}");
                logger.LogInformation("로그인 화면 확인용 저장: {Path}", path);
            }
        }
        catch (Exception e)
        {
            // 중국어 화면의 자동 진입까지 막지 않도록 한국어 판정만 끈다.
            _broken = true;
            logger.LogWarning(e, "한국어 로그인 화면 판정을 쓸 수 없습니다: {Message}", e.Message);
        }

        return false;
    }
}
