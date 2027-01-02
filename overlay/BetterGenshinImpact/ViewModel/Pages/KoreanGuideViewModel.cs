using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Model;
using BetterGenshinImpact.Service;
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

public sealed record KeyRow(string Title, HotKeySettingModel Model)
{
    public override string ToString() => Title;
}

/// <summary>한국어판: 처음 쓰는 사람을 위한 사용 안내. 처음 켰을 때 한 번 열리고, 홈에서 다시 연다.</summary>
public partial class KoreanGuideViewModel(KoreanHomeViewModel home, HotKeyPageViewModel hotKeys) : ViewModel
{
    private static string SeenFile => Global.Absolute(@"User\korean-guide-seen.txt");

    public static bool IsSeen => File.Exists(SeenFile);

    public KoreanHomeViewModel Home { get; } = home;

    public KoreanUpdate Update => KoreanUpdate.Instance;

    // 처음 열 때만 사용 안내를 펼쳐 둔다.
    [ObservableProperty] private bool _isFirstVisit;

    // 한 단축키를 다른 쪽과 같게 하면 원본이 다른 쪽을 비우므로 알린다.
    [ObservableProperty] private string _keyNotice = "";

    private readonly Dictionary<HotKeySettingModel, HotKey> _shownKeys = [];

    private void WatchKeys()
    {
        KeyNotice = "";
        foreach (var row in Keys)
        {
            if (!_shownKeys.ContainsKey(row.Model)) PropertyChangedEventManager.AddHandler(row.Model, OnKeyChanged, nameof(HotKeySettingModel.HotKey));
            _shownKeys[row.Model] = row.Model.HotKey;
        }
    }

    private void OnKeyChanged(object? sender, PropertyChangedEventArgs e)
    {
        var row = Keys.First(key => key.Model == sender);
        var other = Keys.First(key => key.Model != sender);
        var before = _shownKeys[row.Model];
        _shownKeys[row.Model] = row.Model.HotKey;
        if (row.Model.HotKey.IsEmpty && !before.IsEmpty && other.Model.HotKey == before)
        {
            KeyNotice = $"‘{other.Title}’에 같은 키를 넣어 ‘{row.Title}’ 키를 비웠습니다.";
        }
        else if (!row.Model.HotKey.IsEmpty && other.Model.HotKey != HotKey.None)
        {
            KeyNotice = "";
        }
    }

    // 원본 단축키 화면의 항목을 그대로 써서 저장과 등록은 원본이 한다.
    public IReadOnlyList<KeyRow> Keys { get; } =
    [
        new("정지", Find(hotKeys.HotKeySettingModels, nameof(HotKeyConfig.CancelTaskHotkey))),
        new("일시정지", Find(hotKeys.HotKeySettingModels, nameof(HotKeyConfig.SuspendHotkey))),
    ];

    private static HotKeySettingModel Find(IEnumerable<HotKeySettingModel> models, string property) =>
        Flatten(models).First(model => model.ConfigPropertyName == property);

    private static IEnumerable<HotKeySettingModel> Flatten(IEnumerable<HotKeySettingModel> models) =>
        models.SelectMany(model => Flatten(model.Children).Prepend(model));

    [RelayCommand]
    private void ClearKey(KeyRow row)
    {
        KeyNotice = "";
        row.Model.HotKey = HotKey.None;
    }

    [RelayCommand]
    private static void OpenLink(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public IReadOnlyList<GuideSection> Sections { get; } =
    [
        new("시작하기 전에", SymbolRegular.Warning24,
        [
            new("•", "원신은 1920×1080 창 모드, HDR 끄기, 키 설정 기본값으로 둡니다."),
            new("•", "실행 중에는 게임 창을 앞에 둡니다. PC를 같이 쓰려면 ‘분리 데스크톱’에서 실행합니다."),
        ]),
        new("파티 만들기", SymbolRegular.People24,
        [
            new("•", "원신에서 쓸 그룹의 파티만 아래 이름 그대로 만듭니다."),
            new("•", "오토폐지런(폐지런): 1번은 잘 안 죽는 캐릭터. 예: 데히야, 카즈하, 바람 캐릭터(진 제외)"),
            new("•", "오토토벌런(토벌런): 4번 실드. 예: 카즈하, 콜롬비나, 린네아, 이네파"),
            new("•", "오토광물런(광물런): 린네아나 노엘, 4번 실드. 예: 마비카, 콜롬비나, 린네아, 이네파"),
            new("•", "오토파밍(낚시, 특산물채집, 벌목): 1번 소년 체형. 예: 카즈하, 바바라, 야에 미코, 노엘. 벌목은 소도구 ‘나무왕의 가호’를 장착합니다."),
            new("•", "호감작(매일 하는 일, 선택): 호감도를 올릴 캐릭터. 없으면 지금 파티로 보상을 받습니다."),
        ]),
        new("첫 실행", SymbolRegular.TaskListLtr24,
        [
            new("1", "홈에서 그룹을 고르고 ‘실행’을 누릅니다. 처음 10분은 잘 움직이는지 지켜봅니다."),
            new("2", "그룹이 하나도 없으면 BetterGI를 끄고 프로그램 폴더의 ‘스크립트_받기.cmd’를 실행합니다."),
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
        WatchKeys();
        IsFirstVisit = !IsSeen;
        try
        {
            if (!IsSeen) File.WriteAllText(SeenFile, "사용 안내를 이미 보았다는 표시입니다. 지우면 다음에 켤 때 안내가 다시 열립니다.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 표시를 남기지 못하면 다음에 한 번 더 열릴 뿐이다.
        }
    }
}
