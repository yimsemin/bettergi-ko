using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Helpers;
using BetterGenshinImpact.Service.Instance;
using BetterGenshinImpact.View;
using BetterGenshinImpact.View.Pages;
using BetterGenshinImpact.ViewModel.Pages;
using Wpf.Ui.Controls;
using Grid = System.Windows.Controls.Grid;

namespace BetterGenshinImpact.Service.Ui;

// 한국어판: 홈을 첫 화면으로 쓰고 원본 왼쪽 메뉴를 접어 둔다. 원본 파일을 고치지 않고 창이 열린 뒤에 붙인다.
internal static class KoreanHomeShell
{
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register()
#pragma warning restore CA2255
    {
        EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnMainWindowLoaded));
    }

    /// <summary>
    /// 프로그램을 그냥 켠 시작이면 원본 시작 화면을 거치지 않고 홈을 연다(ApplicationHostService).
    /// 명령줄로 시작하면 원본이 시작 화면에서 처리하므로 그대로 둔다.
    /// </summary>
    internal static bool OpensHome => !InstanceBootstrap.Current.Context.IsWebView
                                      && !CommandLineOptions.Instance.HasTaskArgs
                                      && !CommandLineOptions.Instance.IsPuloniaAction;

    private static void OnMainWindowLoaded(object sender, RoutedEventArgs e)
    {
        // 클라우드 원신 창은 원본 시작 화면에 게임 화면이 나오므로 그대로 둔다.
        if (InstanceBootstrap.Current.Context.IsWebView) return;

        var window = (MainWindow)sender;
        if (App.GetService<AllConfig>() is { } config) TurnOffRedeemCodePrompts(config);
        try
        {
            Attach(window.RootNavigation, App.GetService<KoreanHomeViewModel>()!);
        }
        catch (Exception exception)
        {
            // 실패하면 원본 메뉴가 보이는 채로 쓴다.
            Debug.WriteLine($"한국어판 홈 연결 실패: {exception}");
            if (OpensHome) window.RootNavigation.Navigate(typeof(HomePage));
        }
    }

    private static void TurnOffRedeemCodePrompts(AllConfig config)
    {
        // 중국 서버의 리딤코드는 한국에서 쓰는 계정에 맞지 않으므로 새 코드 알림을 끈다. 원본은 창이 열린 뒤에 확인한다.
        config.CommonConfig.RedeemCodeCnFeedsNotificationEnabled = false;
        // 원본(중국어판)의 새 버전 창도 띄우지 않는다. 새 버전은 KoreanUpdate 가 내 저장소에서 확인한다.
        config.NotShowNewVersionNoticeEndVersion = "999.0.0";

        // 복사한 글자가 리딤코드처럼 생기면 뜨는 창은 처음 한 번만 끈다. 그 뒤에 사용자가 켜면 그대로 둔다.
        var marker = Global.Absolute(@"User\korean-clipboard-code-off.txt");
        if (File.Exists(marker)) return;
        config.AutoRedeemCodeConfig.ClipboardListenerEnabled = false;
        try
        {
            File.WriteAllText(marker, "‘클립보드의 리딤 코드 가져오기’를 처음 한 번 껐다는 표시입니다. 지우면 다음에 켤 때 다시 끕니다.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 표시를 남기지 못하면 다음에 한 번 더 끌 뿐이다.
        }
    }

    private static void Attach(NavigationView navigation, KoreanHomeViewModel home)
    {
        navigation.ApplyTemplate();
        var pane = navigation.Template.FindName("PaneGrid", navigation) as FrameworkElement
                   ?? navigation.Template.FindName("PaneBorder", navigation) as FrameworkElement;
        var parent = (Grid)navigation.Parent;

        // 원본 화면 위에 '홈으로' 줄을 놓을 자리를 만든다.
        var bar = new KoreanHomeBar { DataContext = home, Visibility = Visibility.Collapsed };
        parent.RowDefinitions.Insert(1, new RowDefinition { Height = GridLength.Auto });
        foreach (UIElement child in parent.Children)
        {
            var row = Grid.GetRow(child);
            if (row >= 1) Grid.SetRow(child, row + 1);
            else if (Grid.GetRowSpan(child) > 1) Grid.SetRowSpan(child, Grid.GetRowSpan(child) + 1);
        }

        Grid.SetRow(bar, 1);
        parent.Children.Add(bar);

        navigation.MenuItems.Insert(0, new NavigationViewItem("홈", SymbolRegular.Home24, typeof(KoreanHomePage)));

        void UpdateMenu()
        {
            if (pane != null) pane.Visibility = home.IsMenuVisible ? Visibility.Visible : Visibility.Collapsed;
            navigation.IsPaneToggleVisible = home.IsMenuVisible;
        }

        home.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(KoreanHomeViewModel.IsMenuVisible)) UpdateMenu();
        };
        UpdateMenu();

        var opened = false;
        navigation.Navigated += (_, args) =>
        {
            bar.Visibility = args.Page is KoreanHomePage ? Visibility.Collapsed : Visibility.Visible;
            if (opened) return;

            // 명령줄 시작은 원본 시작 화면이 열려야 시작 옵션이 처리된다. 그 뒤에 홈으로 옮긴다.
            // 명령줄로 다른 화면을 여는 시작은 그 화면이 스스로 실행을 시작하므로 그룹 실행만 홈으로 옮긴다.
            opened = true;
            navigation.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
            {
                if (CommandLineOptions.Instance.Action != CommandLineAction.StartOneDragon
                    && !CommandLineOptions.Instance.IsPuloniaAction)
                {
                    navigation.Navigate(FirstPage());
                }
            });
        };

        if (!OpensHome) return;

        // 원본 시작 화면이 만들어질 때 준비되던 것을 화면 없이 만든다: 게임 연결 상태를 받는 곳과 단축키 등록.
        App.GetService<HomePageViewModel>();
        App.GetService<HotKeyPageViewModel>();
        opened = true;
        navigation.Navigate(FirstPage());
    }

    // 그룹을 바로 실행하는 시작이 아니면 처음 한 번은 사용 안내를 보인다.
    private static Type FirstPage() =>
        !KoreanGuideViewModel.IsSeen && CommandLineOptions.Instance.Action == CommandLineAction.None
            ? typeof(KoreanGuidePage)
            : typeof(KoreanHomePage);
}
