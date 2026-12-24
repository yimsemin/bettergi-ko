using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;

namespace BetterGenshinImpact.ViewModel.Pages;

public sealed record GuideLine(string Title, string Text)
{
    // 화면 읽기 프로그램이 읽는 이름
    public override string ToString() => Title;
}

public sealed record GuideSection(string Title, SymbolRegular Icon, IReadOnlyList<GuideLine> Lines)
{
    public override string ToString() => Title;
}

/// <summary>한국어판: 사용 안내의 준비 확인 한 줄. IsDone 이 null 이면 프로그램이 확인할 수 없어 사용자가 직접 본다.</summary>
public sealed record GuideCheck(string Title, string Text, bool? IsDone, string Button, IRelayCommand? Command)
{
    public override string ToString() => Title;
}

/// <summary>한국어판: 처음 쓰는 사람을 위한 사용 안내. 처음 켰을 때 한 번 열리고, 홈에서 다시 연다.</summary>
public partial class KoreanGuideViewModel(KoreanHomeViewModel home, AllConfig config) : ViewModel
{
    private static string SeenFile => Global.Absolute(@"User\korean-guide-seen.txt");

    public static bool IsSeen => File.Exists(SeenFile);

    public KoreanHomeViewModel Home { get; } = home;

    [ObservableProperty] private IReadOnlyList<GuideCheck> _checks = [];

    public GuideSection Warnings { get; } = new("시작하기 전에", SymbolRegular.Warning24,
    [
        new("계정 제재 위험이 있습니다", "게임 자동화는 이용약관에 어긋날 수 있습니다. 위험을 알고 쓰세요."),
        new("실행 중에는 마우스와 키보드를 프로그램이 씁니다", "게임 창을 앞에 두세요. 다른 창을 앞에 두면 멈춥니다. PC를 같이 쓰려면 ‘분리 데스크톱’에서 실행합니다."),
        new("처음 10분은 지켜보세요", "파티가 바뀌고 캐릭터가 길을 따라가는지, 정지 키로 멈추는지 확인합니다."),
        new("폐지런의 성유물 처리 방식은 처음 값 그대로 두세요", "처음 값은 保留(보관)입니다. 다른 값은 성유물을 분해하거나 파괴하며 되돌릴 수 없습니다."),
        new("프로그램 업데이트는 설치하지 마세요", "업데이트하면 중국어 원본으로 바뀝니다."),
    ]);

    public IReadOnlyList<GuideSection> Sections { get; } =
    [
        new("첫 그룹 만들기", SymbolRegular.TaskListLtr24,
        [
            new("1. 홈에서 ‘새 그룹’을 누르고 이름을 정합니다", "그룹은 차례로 실행할 작업의 묶음입니다."),
            new("2. ‘작업 추가’로 작업을 넣고 끌어서 순서를 맞춥니다", "게임 언어 전환 → 파티 전환 → 하고 싶은 작업 → 게임 언어 전환"),
            new("3. 작업마다 ‘설정’을 누릅니다", "앞의 언어 전환은 간체 중국어, 맨 뒤는 한국어로 고릅니다. 파티 이름은 게임의 파티 화면에 적힌 그대로 쓰고, 파티마다 다르게 짓습니다."),
            new("4. ‘실행’을 누릅니다", "게임 연결부터 자동으로 진행합니다."),
        ]),
        new("알아 두면 좋은 기능", SymbolRegular.Lightbulb24,
        [
            new("오늘만 건너뛰기", "작업의 스위치를 끄면 그 작업을 건너뜁니다."),
            new("중간부터 실행", "작업의 ‘…’에서 ‘여기부터 실행’을 고릅니다."),
            new("여러 그룹 이어서 실행", "누른 순서대로 실행합니다."),
            new("분리 데스크톱", "게임을 별도 화면에서 돌려 이 PC를 계속 쓸 수 있습니다. 설정은 분리 데스크톱을 열기 전에 바꾸세요."),
            new("생일 편지를 한국어로 받기", "편지는 받을 때의 게임 언어로 남습니다. 새벽 1시를 넘겨 실행한다면 홈에서 ‘생일 편지를 한국어로 받기’를 켜세요."),
        ]),
        new("막혔을 때", SymbolRegular.QuestionCircle24,
        [
            new("그룹이 멈췄습니다", "홈 위쪽에 이유가 나옵니다. 해결한 뒤 ‘멈춘 작업부터 실행’을 누릅니다."),
            new("파티를 찾지 못합니다", "‘파티 전환’ 설정의 이름이 게임과 같은지, 같은 이름의 파티가 없는지 봅니다."),
            new("게임이 중국어로 남았습니다", "중간에 멈추면 한국어로 돌아오지 않을 수 있습니다. ‘게임 언어 전환’만 넣은 그룹을 실행하거나 게임 설정에서 바꿉니다."),
        ]),
    ];

    public override void OnNavigatedTo()
    {
        Refresh();
        try
        {
            if (!IsSeen) File.WriteAllText(SeenFile, "사용 안내를 이미 보았다는 표시입니다. 지우면 다음에 켤 때 안내가 다시 열립니다.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 표시를 남기지 못하면 다음에 한 번 더 열릴 뿐이다.
        }
    }

    private void Refresh()
    {
        var stopKey = KoreanHomeViewModel.KeyText(config.HotKeyConfig.CancelTaskHotkey);
        var scripts = ScriptControlViewModel.LoadAllJsScriptProjects()
            .Count(script => !HomeText.IsHelper(new ScriptGroupProject(script)));
        var notice = config.NotificationConfig;
        var sends = notice.GetType().GetProperties()
            .Any(property => property.PropertyType == typeof(bool) && property.Name.EndsWith("NotificationEnabled")
                             && property.Name != nameof(notice.JsNotificationEnabled) && (bool)property.GetValue(notice)!)
                    || notice.WebhookEnabled;
        Checks =
        [
            new("정지 키", stopKey.Length > 0 ? $"{stopKey} 키를 누르면 멈춥니다." : "‘현재 스크립트/개별 작업 중지’에 키를 정하세요. 예: F10",
                stopKey.Length > 0, "단축키", Home.OpenHotKeyCommand),
            new("스크립트", scripts > 0 ? $"자동화 작업 {scripts}개를 받았습니다." : "폐지런, 필드 토벌 같은 자동화 작업을 먼저 받아야 합니다.",
                scripts > 0, "스크립트 받기", OpenScriptRepoCommand),
            new("알림 (선택)", sends ? "알림을 받도록 설정했습니다." : "디스코드 등으로 시작과 끝을 알려 줍니다.",
                sends ? true : null, "알림", Home.OpenNotificationCommand),
            new("원신 설정", "1920×1080 창 모드, HDR 끄기, 키 설정 기본값으로 맞춥니다. 언어는 ‘게임 언어 전환’ 작업이 바꿉니다.", null, "", null),
        ];
    }

    [RelayCommand]
    private void OpenScriptRepo()
    {
        Home.OpenScriptRepoCommand.Execute(null);
        Refresh();
    }
}
