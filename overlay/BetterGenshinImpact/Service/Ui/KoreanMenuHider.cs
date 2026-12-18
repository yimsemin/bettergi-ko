using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.View;
using Newtonsoft.Json;
using Wpf.Ui.Controls;

namespace BetterGenshinImpact.Service.Ui;

// 한국어판: 안 쓰는 왼쪽 메뉴를 원본 파일을 고치지 않고 숨긴다.
// User/korean-menu.json 에서 true 로 바꾼 메뉴만 숨기며, 파일이 없으면 모두 false 인 파일을 만든다.
// 화면에서 항목을 감출 뿐이고 기능, 저장된 설정, 단축키는 그대로다.
internal static class KoreanMenuHider
{
    // 한국어판: 숨길 수 있는 메뉴(페이지 형식 이름과 설명). 시작 화면과 설정은 숨기지 않는다.
    internal static readonly (string Page, string Label)[] Pages =
    [
        ("TriggerSettingsPage", "실시간 보조"),
        ("TaskSettingsPage", "개별 작업"),
        ("PuloniaTaskPlanPage", "작업 계획"),
        ("PuloniaOneDragonPage", "새 일일 자동 코스"),
        ("PuloniaTaskHistoryPage", "실행 기록"),
        ("PuloniaAccountsPage", "계정"),
        ("AccountRecordsPage", "코마니야(test)"),
        ("OneDragonFlowPage", "일일 자동 코스"),
        ("ScriptControlPage", "완전 자동 > 스케줄러"),
        ("JsListPage", "완전 자동 > JS 스크립트"),
        ("MapPathingPage", "완전 자동 > 경로 자동 이동"),
        ("KeyMouseRecordPage", "완전 자동 > 녹화 재생"),
        ("MacroSettingsPage", "보조 도구 > 조작 보조"),
        ("KeyMacroPage", "보조 도구 > 키 매크로"),
        ("MusicPage", "보조 도구 > 자동 연주"),
        ("GuideWindowSettingsPage", "보조 도구 > 플로팅 소창"),
        ("HotKeyPage", "단축키"),
        ("NotificationSettingsPage", "알림"),
        ("PluginsPage", "플러그인"),
    ];

    // 한국어판: 프로그램 코드가 로드될 때 한 번 등록한다. 원본 파일에 호출을 넣지 않기 위해서다.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register()
#pragma warning restore CA2255
    {
        EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnMainWindowLoaded));
    }

    private static void OnMainWindowLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var navigation = ((MainWindow)sender).RootNavigation;
            var hidden = LoadHiddenPages(Global.Absolute(Path.Combine("User", "korean-menu.json")));
            Apply(navigation.MenuItems, hidden);
            Apply(navigation.FooterMenuItems, hidden);
        }
        catch (Exception exception)
        {
            // 한국어판: 설정 파일이 잘못돼도 메뉴를 모두 보인 채로 계속 실행한다.
            Debug.WriteLine($"한국어판 메뉴 숨김 실패: {exception}");
        }
    }

    // 한국어판: 설정 파일에서 숨길 페이지 이름을 읽는다. 파일이 없으면 기본 파일을 만든다.
    private static HashSet<string> LoadHiddenPages(string path)
    {
        if (!File.Exists(path))
        {
            var lines = Pages.Select(page => $"  \"{page.Page}\": false, // {page.Label}");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Join(Environment.NewLine,
            [
                "// 숨길 메뉴는 false 를 true 로 바꾸고 저장한 뒤 BetterGI를 다시 시작합니다.",
                "// 되돌리려면 false 로 바꾸거나 이 파일을 지웁니다.",
                "{",
                .. lines,
                "}",
                "",
            ]), new UTF8Encoding(false));
        }

        var settings = JsonConvert.DeserializeObject<Dictionary<string, bool>>(File.ReadAllText(path));
        return Pages.Select(page => page.Page)
            .Where(page => settings != null && settings.TryGetValue(page, out var hide) && hide)
            .ToHashSet();
    }

    // 한국어판: 해당 항목을 숨긴다. 하위 항목이 모두 숨겨진 묶음 메뉴도 숨긴다.
    private static void Apply(IEnumerable items, HashSet<string> hidden)
    {
        foreach (var item in items.OfType<NavigationViewItem>())
        {
            if (item.TargetPageType is { } page)
            {
                if (hidden.Contains(page.Name))
                {
                    item.Visibility = Visibility.Collapsed;
                }

                continue;
            }

            Apply(item.MenuItems, hidden);
            var children = item.MenuItems.OfType<NavigationViewItem>().ToList();
            if (children.Count > 0 && children.All(child => child.Visibility == Visibility.Collapsed))
            {
                item.Visibility = Visibility.Collapsed;
            }
        }
    }
}
