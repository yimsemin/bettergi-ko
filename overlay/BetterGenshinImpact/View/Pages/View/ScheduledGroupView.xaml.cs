using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.ViewModel.Pages;
using BetterGenshinImpact.ViewModel.Pages.View;

namespace BetterGenshinImpact.View.Pages.View;

/// <summary>한국어판: 그룹 설정 창의 '정한 시각에 다른 그룹 실행'</summary>
public partial class ScheduledGroupView : UserControl
{
    private ScheduledGroupConfig? _schedule;

    public ScheduledGroupView()
    {
        InitializeComponent();
        HourBox.ItemsSource = Enumerable.Range(0, 24).Select(hour => $"{hour}시").ToList();
        MinuteBox.ItemsSource = Enumerable.Range(0, 60).Select(minute => $"{minute:00}분").ToList();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _schedule = null; // 목록을 채우는 동안 저장된 값을 지우지 않는다
        if (e.NewValue is not ScriptGroupConfigViewModel { ScriptGroupConfig: { } config })
        {
            return;
        }

        // 자기 자신은 뺀다. 지워진 그룹이 골라져 있으면 아무것도 고르지 않은 것으로 보인다.
        GroupBox.ItemsSource = App.GetService<ScriptControlViewModel>()?.ScriptGroups
            .Where(group => group.Config != config).Select(group => group.Name).ToList();
        GroupBox.SelectedItem = config.ScheduledGroup.GroupName;
        _schedule = config.ScheduledGroup;
    }

    private void OnGroupSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_schedule != null && GroupBox.SelectedItem is string name)
        {
            _schedule.GroupName = name;
        }
    }
}
