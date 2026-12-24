using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BetterGenshinImpact.ViewModel.Pages;

namespace BetterGenshinImpact.View.Pages;

/// <summary>한국어판: 매일 쓰는 일을 모은 홈</summary>
public partial class KoreanHomePage : UserControl
{
    public KoreanHomeViewModel ViewModel { get; }

    public KoreanHomePage(KoreanHomeViewModel viewModel)
    {
        DataContext = ViewModel = viewModel;
        InitializeComponent();
    }

    // '⋯' 단추는 왼쪽 클릭으로 메뉴를 연다.
    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement button) OpenMenu(button, PlacementMode.Bottom);
    }

    // 줄을 오른쪽 클릭해도 같은 메뉴가 열린다.
    private void OnGroupRightClick(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.IsPicking || sender is not ListBoxItem { DataContext: HomeGroupRow row }) return;
        ViewModel.SelectedRow = row;
        OpenMenu(GroupMoreButton, PlacementMode.MousePoint);
        e.Handled = true;
    }

    private void OnItemRightClick(object sender, MouseButtonEventArgs e)
    {
        if (FindMenuOwner((DependencyObject)sender) is { } button) OpenMenu(button, PlacementMode.MousePoint);
        e.Handled = true;
    }

    private static void OpenMenu(FrameworkElement button, PlacementMode placement)
    {
        if (!button.IsVisible || button.ContextMenu is not { } menu) return;
        menu.PlacementTarget = button;
        menu.Placement = placement;
        menu.IsOpen = true;
    }

    private static FrameworkElement? FindMenuOwner(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ButtonBase { ContextMenu: not null } button) return button;
            if (FindMenuOwner(child) is { } found) return found;
        }

        return null;
    }

    // 여러 그룹을 고르는 동안에는 줄의 아무 곳이나 눌러도 골라진다.
    private void OnGroupRowPressed(object sender, MouseButtonEventArgs e)
    {
        if (!ViewModel.IsPicking || sender is not ListBoxItem { DataContext: HomeGroupRow { IsPickable: true } row }) return;
        row.IsPicked = !row.IsPicked;
        e.Handled = true;
    }
}
