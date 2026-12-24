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

public sealed record GuideLine(string Mark, string Text)
{
    // 화면 읽기 프로그램이 읽는 이름
    public override string ToString() => Text;
}

public sealed record GuideSection(string Title, SymbolRegular Icon, IReadOnlyList<GuideLine> Lines)
{
    public override string ToString() => Title;
}

/// <summary>한국어판: 사용 안내의 준비 확인 한 줄. IsDone 이 null 이면 하지 않아도 되는 항목이다.</summary>
public sealed record GuideCheck(string Title, string Text, bool? IsDone, string Button, IRelayCommand Command)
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

    public IReadOnlyList<GuideSection> Sections { get; } =
    [
        new("시작하기 전에", SymbolRegular.Warning24,
        [
            new("•", "원신은 1920×1080 창 모드, HDR 끄기, 키 설정 기본값으로 둡니다."),
            new("•", "실행 중에는 게임 창을 앞에 둡니다. PC를 같이 쓰려면 ‘분리 데스크톱’에서 실행합니다."),
            new("•", "폐지런의 성유물 처리 방식은 ‘보관’으로 둡니다. 다른 값은 성유물을 분해하거나 파괴합니다."),
            new("•", "프로그램 업데이트는 설치하지 않습니다. 중국어 원본으로 바뀝니다."),
        ]),
        new("파티 만들기", SymbolRegular.People24,
        [
            new("•", "원신에서 쓸 그룹의 파티만 아래 이름 그대로 만듭니다."),
            new("•", "오토토벌런(필드 토벌, 낚시): 1번 소년 체형, 4번 실드. 예: 카즈하, 콜롬비나, 린네아, 이네파"),
            new("•", "오토광물런(광물 대량 채굴): 린네아나 노엘, 4번 실드. 예: 마비카, 콜롬비나, 린네아, 이네파"),
            new("•", "오토폐지런(폐지런): 1번은 잘 안 죽는 캐릭터. 예: 데히야, 카즈하"),
            new("•", "오토파밍(벌목): 아무 캐릭터나 됩니다. 소도구 ‘나무왕의 가호’를 장착합니다."),
        ]),
        new("첫 실행", SymbolRegular.TaskListLtr24,
        [
            new("1", "홈에서 그룹을 고르고 ‘실행’을 누릅니다. 처음 10분은 잘 움직이는지 지켜봅니다."),
            new("2", "기본 그룹이 없으면 BetterGI를 끄고 프로그램 폴더의 ‘스크립트_받기.cmd’를 실행합니다."),
            new("3", "그룹을 직접 만들 때는 게임 언어 전환(간체 중국어) → 파티 전환 → 하고 싶은 작업 → 게임 언어 전환(한국어) 순서로 넣습니다."),
        ]),
        new("막혔을 때", SymbolRegular.QuestionCircle24,
        [
            new("•", "그룹이 멈추면 홈 위쪽에 나온 이유를 해결하고 ‘멈춘 작업부터 실행’을 누릅니다."),
            new("•", "게임이 중국어로 남으면 ‘게임 언어 전환’(한국어)만 넣은 그룹을 실행합니다."),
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
            new("정지 키", stopKey.Length > 0 ? stopKey : "‘현재 스크립트/개별 작업 중지’에 키를 정하세요. 예: F10",
                stopKey.Length > 0, "단축키", Home.OpenHotKeyCommand),
            new("스크립트", scripts > 0 ? $"{scripts}개 받음" : "프로그램 폴더의 ‘스크립트_받기.cmd’로 받으면 기본 그룹도 만들어집니다.",
                scripts > 0, "스크립트 받기", OpenScriptRepoCommand),
            new("알림", sends ? "켜짐" : "선택 사항입니다. 디스코드 등으로 시작과 끝을 알립니다.",
                sends ? true : null, "알림", Home.OpenNotificationCommand),
        ];
    }

    [RelayCommand]
    private void OpenScriptRepo()
    {
        Home.OpenScriptRepoCommand.Execute(null);
        Refresh();
    }
}
