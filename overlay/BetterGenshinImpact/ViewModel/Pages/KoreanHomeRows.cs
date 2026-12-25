using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask.AutoFight;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.Service.I18n;
using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui.Controls;

namespace BetterGenshinImpact.ViewModel.Pages;

/// <summary>한국어판: 홈 왼쪽의 그룹 한 줄</summary>
public partial class HomeGroupRow(ScriptGroup group, Action<HomeGroupRow> pickChanged) : ObservableObject
{
    public ScriptGroup Group { get; } = group;

    // 화면 읽기 프로그램이 줄의 이름으로 읽는다.
    public override string ToString() => Name;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _runningText = "";
    [ObservableProperty] private bool _isRunVisible;
    [ObservableProperty] private bool _isRunEnabled;
    [ObservableProperty] private bool _isPicking;
    [ObservableProperty] private bool _isPickable;
    [ObservableProperty] private bool _isPicked;
    [ObservableProperty] private string _pickOrder = "";

    partial void OnIsPickedChanged(bool value) => pickChanged(this);
}

public enum HomeItemState
{
    Waiting,
    Off,
    Running,
    Paused,
    Done,
    Failed,
}

/// <summary>한국어판: 홈 오른쪽의 작업 한 줄</summary>
public partial class HomeItemRow(ScriptGroupProject project, Action<HomeItemRow> onChanged) : ObservableObject
{
    public ScriptGroupProject Project { get; } = project;

    public override string ToString() => Title;

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private string _number = "";
    [ObservableProperty] private HomeItemState _state;
    [ObservableProperty] private bool _isOn;

    public SymbolRegular Icon { get; } = HomeText.Icon(project);

    /// <summary>언어·파티 전환처럼 자동화 작업의 앞뒤를 돕는 작업</summary>
    public bool IsHelper { get; } = HomeText.IsHelper(project);

    partial void OnIsOnChanged(bool value) => onChanged(this);
}

/// <summary>한국어판: 작업을 홈에 보일 이름과 설명으로 바꾼다.</summary>
public static partial class HomeText
{
    // 직접 만든 보조 스크립트와, 이름 옆에 보여 줄 설정
    private static readonly Dictionary<string, string> Helpers = new()
    {
        ["GameLanguageSwitch"] = "language",
        ["PartySwitch"] = "partyName",
        ["SendNotification"] = "message",
        ["WaitUntil"] = "until",
    };

    public const string Off = "끔";

    // 전투가 있는 스크립트. 지도 경로(Pathing) 작업에도 전투가 있을 수 있다.
    private static readonly string[] Fighters = ["AutoHoeingOneDragon", "AbundantOre", "AAA-Artifacts-Bulk-Supply", "AutoFishingTeyvat"];

    /// <summary>그룹의 전투에 쓰이는 설정. 전투가 없거나 그룹 설정을 쓰지 않으면 null</summary>
    public static AutoFightConfig? FightConfig(ScriptGroup? group) =>
        group?.Config.PathingConfig is { Enabled: true, AutoFightEnabled: true, JsScriptUseEnabled: true } config
        && group.Projects.Any(item => item.Type == "Pathing" || Fighters.Contains(item.FolderName))
            ? config.AutoFightConfig
            : null;

    public static bool IsHelper(ScriptGroupProject item) => Helpers.ContainsKey(item.FolderName);

    public static SymbolRegular Icon(ScriptGroupProject item) => item.FolderName switch
    {
        "GameLanguageSwitch" => SymbolRegular.LocalLanguage24,
        "PartySwitch" => SymbolRegular.People24,
        "SendNotification" => SymbolRegular.Alert24,
        "WaitUntil" => SymbolRegular.Clock24,
        _ => item.Type switch
        {
            "KeyMouse" => SymbolRegular.Keyboard24,
            "Pathing" => SymbolRegular.Map24,
            _ => SymbolRegular.Flash24,
        },
    };

    private static readonly ConcurrentDictionary<string, string> Titles = new();

    // 0.5초마다 모든 작업의 이름을 다시 보므로 번역한 결과를 남겨 둔다.
    public static string Title(ScriptGroupProject item) => Titles.GetOrAdd(item.Name, ToTitle);

    private static string ToTitle(string original)
    {
        // 번역표의 이름 뒤에 붙은 중국어 원래 이름은 뺀다.
        var name = KoreanTextPatcher.TranslateNotification(original) ?? original;
        var brief = ChineseSuffix().Replace(name, "");
        return brief.Length > 0 ? brief : name;
    }

    public static string Detail(ScriptGroupProject item)
    {
        if (item.Type == "Javascript" && !File.Exists(Path.Combine(Global.ScriptPath(), item.FolderName, "manifest.json")))
        {
            return "받은 스크립트가 없습니다. ‘스크립트 받기’에서 다시 받아 주세요.";
        }

        if (item.Status != "Enabled") return "꺼짐 · 건너뜁니다";
        var parts = new List<string>();
        if (DailyRewardText.Summary(item.FolderName, item.JsScriptSettingsObject) is { Length: > 0 } summary) parts.Add(summary);
        if (Helpers.TryGetValue(item.FolderName, out var key)
            && item.JsScriptSettingsObject is IDictionary<string, object?> settings
            && settings.TryGetValue(key, out var value) && value?.ToString() is { Length: > 0 } text)
        {
            parts.Add(text);
        }

        if (item.RunNum > 1) parts.Add($"{item.RunNum}번 반복");
        return string.Join(" · ", parts);
    }

    /// <summary>받침에 맞춰 '이'나 '가'를 붙인다.</summary>
    public static string WithSubject(string word)
    {
        var last = word.Length > 0 ? word[^1] - 0xAC00 : -1;
        return word + (last is >= 0 and < 11172 && last % 28 > 0 ? "이" : "가");
    }

    public static string Duration(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}시간 {time.Minutes}분"
        : $"{time.Minutes}분 {time.Seconds}초";

    /// <summary>남은 시간과 헷갈리지 않게 적은 걸린 시간</summary>
    public static string Passed(TimeSpan time) => $"{Duration(time)} 지남";

    [GeneratedRegex(@"\s*[(（][^()（）]*[\u4E00-\u9FFF][^()（）]*[)）]\s*$")]
    private static partial Regex ChineseSuffix();
}
