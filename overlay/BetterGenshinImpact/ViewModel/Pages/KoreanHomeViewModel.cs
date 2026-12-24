using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.Service;
using BetterGenshinImpact.Service.ChildSession;
using BetterGenshinImpact.Service.Instance;
using BetterGenshinImpact.Service.Ui;
using BetterGenshinImpact.View.Pages;
using BetterGenshinImpact.View.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GongSolutions.Wpf.DragDrop;
using Wpf.Ui;

namespace BetterGenshinImpact.ViewModel.Pages;

// 한국어판: 홈. 그룹 목록과 저장은 원본 스케줄러(ScriptControlViewModel)의 것을 그대로 쓴다.
// 원본 화면·단축키·명령줄에서 바뀐 것도 보이도록 화면 내용을 주기적으로 지금 값에서 다시 만든다.
public partial class KoreanHomeViewModel : ViewModel, IDropTarget
{
    private readonly ScriptControlViewModel _scheduler;
    private readonly AllConfig _config;
    private readonly IHomeEngine _engine;
    private readonly ChildSessionService _childSession;
    private readonly INavigationService _navigation;
    private readonly HomeRunTracker _tracker = HomeRunTracker.Instance;
    private readonly DispatcherTimer _timer;
    private readonly List<string> _picked = [];
    private string _followed = "";
    private HomeRunSnapshot _run;
    private Action? _undo;
    private DateTime _toastUntil;

    public ObservableCollection<HomeGroupRow> Groups { get; } = [];
    public ObservableCollection<HomeItemRow> Items { get; } = [];

    // 상태 상자
    [ObservableProperty] private HomeRunPhase _phase;
    [ObservableProperty] private string _statusTitle = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isEnded;
    [ObservableProperty] private bool _canResume;
    [ObservableProperty] private string _pauseText = "일시정지";
    [ObservableProperty] private string _pauseKey = "";
    [ObservableProperty] private string _stopKey = "";
    [ObservableProperty] private bool _needsStopKey;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private bool _hasProgress;
    [ObservableProperty] private string _childRunLine = "";
    private readonly bool _isChildSession = InstanceBootstrap.Current.Context.InstanceType == BetterGiInstanceType.ChildSession;
    private DateTime _childRunClosed = DateTime.UtcNow;

    // 왼쪽
    [ObservableProperty] private bool _isPicking;
    [ObservableProperty] private bool _canPick;
    [ObservableProperty] private bool _hasPicked;
    [ObservableProperty] private bool _canReorder;
    [ObservableProperty] private string _pickText = "";
    [ObservableProperty] private bool _hasNoGroups;
    [ObservableProperty] private HomeGroupRow? _selectedRow;

    // 오른쪽
    [ObservableProperty] private bool _hasGroup;
    [ObservableProperty] private bool _hasNoItems;
    [ObservableProperty] private bool _isEditable;
    [ObservableProperty] private bool _isLocked;

    [ObservableProperty] private string _toast = "";
    [ObservableProperty] private bool _canUndo;
    [ObservableProperty] private string _childSessionText = "분리 데스크톱";
    [ObservableProperty] private bool _isMenuVisible;

    public BirthdayMailConfig BirthdayMail => BirthdayMailConfig.Instance;
    [ObservableProperty] private string _birthdayText = "";
    [ObservableProperty] private string _birthdayButton = "";

    /// <summary>분리 데스크톱 안에서 켠 BetterGI에서는 다시 열 수 없다.</summary>
    public bool IsChildSessionVisible { get; } = InstanceBootstrap.Current.Context.IsRoot;

    public KoreanHomeViewModel(ScriptControlViewModel scheduler, AllConfig config, IHomeEngine engine,
        ChildSessionService childSession, INavigationService navigation)
    {
        _scheduler = scheduler;
        _config = config;
        _engine = engine;
        _childSession = childSession;
        _navigation = navigation;
        _run = _tracker.Current;
        _scheduler.PropertyChanged += OnSchedulerChanged;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => OnTick(),
            Application.Current.Dispatcher);
        _timer.Start();
    }

    // 창이 안 보일 때는 실행 상태만 따라간다.
    private void OnTick()
    {
        if (Application.Current.MainWindow is { IsVisible: true, WindowState: not WindowState.Minimized }) Refresh();
        else
        {
            _tracker.Observe(_engine.IsBusy, _engine.IsPaused);
            if (!_isChildSession) return;

            // 분리 데스크톱에서는 창이 안 보여도 본창에 상태를 알린다.
            _run = _tracker.Current;
            RefreshStatus();
        }
    }

    private ScriptGroup? Selected => _scheduler.SelectedScriptGroup;

    public override void OnNavigatedTo()
    {
        // 분리 데스크톱의 BetterGI가 바꾼 그룹도 보이도록 다시 읽는다. 읽으면 선택이 풀려 이름으로 되돌린다.
        var name = Selected?.Name;
        HideToast();
        if (!_run.IsActive || _scheduler.ScriptGroups.Count == 0) _scheduler.OnNavigatedTo();
        Select(FindGroup(name) ?? _scheduler.ScriptGroups.FirstOrDefault());
    }

    private void OnSchedulerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScriptControlViewModel.SelectedScriptGroup)) Refresh();
    }

    partial void OnSelectedRowChanged(HomeGroupRow? value)
    {
        if (value != null && value.Group != Selected) Select(value.Group);
    }

    // 원본은 고른 그룹만 저장하므로 바꾸기 전에 항상 고른 상태여야 한다.
    private void Select(ScriptGroup? group)
    {
        _scheduler.SelectedScriptGroup = group;
        Refresh();
    }

    private ScriptGroup? FindGroup(string? name) => _scheduler.ScriptGroups.FirstOrDefault(group => group.Name == name);

    // ---- 화면 내용 ----

    private bool _refreshing;

    public void Refresh()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            RefreshBirthday();
            _tracker.Observe(_engine.IsBusy, _engine.IsPaused);
            _run = _tracker.Current;
            if (_run.Group != _followed)
            {
                _followed = _run.Group;
                if (_run.IsActive && FindGroup(_run.Group) is { } running) _scheduler.SelectedScriptGroup = running;
            }

            if (_scheduler.SelectedScriptGroup is { } selected && !_scheduler.ScriptGroups.Contains(selected))
            {
                _scheduler.SelectedScriptGroup = FindGroup(selected.Name) ?? _scheduler.ScriptGroups.FirstOrDefault();
            }

            RefreshStatus();
            RefreshGroups();
            RefreshItems();
            ChildSessionText = IsChildSessionVisible && _childSession.ChildSessionId != null ? "분리 데스크톱 켜짐" : "분리 데스크톱";
            if (Toast.Length > 0 && DateTime.Now > _toastUntil) HideToast();
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void RefreshBirthday()
    {
        BirthdayMail.Refresh();
        var notice = BirthdayMail.Enabled
            ? BirthdayNotice.Create(BirthdayCalendarStore.Get(), DateTime.Now, IsBirthdaySkipped)
            : new BirthdayNotice("0시 50분에 멈추고 1시 10분까지 한국어로 기다린 뒤 이어 갑니다.", "");
        (BirthdayText, BirthdayButton) = (notice.Text, notice.Button);
    }

    private static DateTime BirthdayNight => BirthdayMailTime.NextStart(DateTime.Now, null).Date;

    private bool IsBirthdaySkipped => BirthdayMail.Skipped == BirthdayNight;

    [RelayCommand]
    private void ToggleBirthdaySkip()
    {
        BirthdayMail.Skipped = IsBirthdaySkipped ? null : BirthdayNight;
        RefreshBirthday();
    }

    private void RefreshStatus()
    {
        if (ShowChildRun()) return;
        Phase = _run.Phase;
        IsActive = _run.IsActive;
        IsEnded = _run.Phase is HomeRunPhase.Finished or HomeRunPhase.Stopped or HomeRunPhase.Failed;
        PauseText = _run.Phase == HomeRunPhase.Paused ? "계속" : "일시정지";
        PauseKey = KeyText(_config.HotKeyConfig.SuspendHotkey);
        StopKey = KeyText(_config.HotKeyConfig.CancelTaskHotkey);

        var group = FindGroup(_run.Group);
        var item = group != null && _run.Index >= 0 && _run.Index < group.Projects.Count ? group.Projects[_run.Index] : null;
        CanResume = _run.Phase is HomeRunPhase.Failed or HomeRunPhase.Stopped && item is { Status: "Enabled" };
        NeedsStopKey = _run.Phase == HomeRunPhase.Idle && StopKey.Length == 0;
        Progress = 0;
        var time = HomeText.Duration(_run.Elapsed);
        var parts = new List<string>();
        if (item != null)
        {
            var enabled = group!.Projects.Where(project => project.Status == "Enabled").ToList();
            parts.Add(HomeText.Title(item));
            if (enabled.Contains(item))
            {
                parts.Add($"작업 {enabled.IndexOf(item) + 1}/{enabled.Count}");
                Progress = (double)enabled.IndexOf(item) / enabled.Count;
            }
        }

        if (_run.Queue.Count > 1) parts.Add($"그룹 {_run.Queue.ToList().IndexOf(_run.Group) + 1}/{_run.Queue.Count}");
        if (_run.Interlude != null) parts.Insert(0, _run.Interlude);
        var place = string.Join(" · ", parts);
        parts.Add(time);
        var progress = string.Join(" · ", parts);

        (StatusTitle, StatusText) = _run.Phase switch
        {
            HomeRunPhase.Connecting when _run.Group.Length > 0 => ($"{_run.Group} 시작하는 중", $"게임에 연결하고 있습니다. · {time}"),
            HomeRunPhase.Connecting => ("다른 작업 실행 중", time),
            HomeRunPhase.Running => ($"{_run.Group} 실행 중", progress),
            HomeRunPhase.Paused => (_run.Group.Length > 0 ? $"{_run.Group} 일시정지됨" : "일시정지됨", progress),
            HomeRunPhase.Stopped => ($"{_run.Group} 정지함", progress),
            HomeRunPhase.Failed => ($"{HomeText.WithSubject(_run.Group)} 멈췄습니다", FailText(item)),
            HomeRunPhase.Finished => (_run.Queue.Count > 1 ? $"그룹 {_run.Queue.Count}개를 모두 끝냈습니다" : $"{_run.Group} 완료",
                FinishText(time)),
            _ when NeedsStopKey => ("정지 단축키를 정해 주세요", "실행 중에는 프로그램이 마우스를 쓰므로 키로 멈출 수 있어야 합니다."),
            _ => ("대기 중", "그룹의 ‘실행’을 누르면 게임 연결부터 자동으로 진행합니다."),
        };
        HasProgress = IsActive;
        if (_isChildSession)
        {
            var now = DateTime.UtcNow;
            var text = !IsActive ? StatusText
                : _run.Phase != HomeRunPhase.Connecting ? place
                : _run.Group.Length > 0 ? "게임에 연결하고 있습니다." : "";
            ChildRunStore.Write(new ChildRunStatus(Phase, StatusTitle, text, Progress, now - _run.Elapsed, now));
        }
    }

    // 본창에서 실행한 것이 없으면 상태 상자에 분리 데스크톱의 상태를 보이고, 있으면 그 아래 한 줄로 붙인다.
    private bool ShowChildRun()
    {
        var child = IsChildSessionVisible
            ? ChildRunView.Create(ChildRunStore.Read(), DateTime.UtcNow, _childRunClosed, HomeText.Duration)
            : null;
        var inBox = child != null && _run.Phase == HomeRunPhase.Idle;
        ChildRunLine = child != null && !inBox ? child.Line : "";
        if (!inBox) return false;

        (Phase, StatusTitle, StatusText, Progress) = (child!.Phase, child.Title, child.Text, child.Progress);
        HasProgress = child.IsActive;
        IsEnded = !child.IsActive;
        IsActive = CanResume = NeedsStopKey = false;
        return true;
    }

    private string FailText(ScriptGroupProject? item)
    {
        var reason = _run.Message.Length > 0
            ? Service.I18n.KoreanTextPatcher.TranslateNotification(_run.Message)
            : item == null ? "게임에 연결하지 못했거나 실행할 작업이 없습니다." : "원인은 로그에서 확인할 수 있습니다.";
        return item == null ? reason! : $"{HomeText.Title(item)}: {reason}";
    }

    private string FinishText(string time)
    {
        if (_run.Failed.Count == 0) return $"걸린 시간 {time}";
        var names = _run.Failed.Select(fail => FindGroup(fail.Group)?.Projects.ElementAtOrDefault(fail.Index))
            .OfType<ScriptGroupProject>().Select(HomeText.Title).Distinct();
        return $"걸린 시간 {time} · 오류로 건너뛴 작업: {string.Join(", ", names)}";
    }

    internal static string KeyText(string? key) => string.IsNullOrWhiteSpace(key) || key == "< None >" ? "" : key.Replace(" ", "");

    private void RefreshGroups()
    {
        var groups = _scheduler.ScriptGroups;
        Sync(Groups, groups, row => row.Group, group => new HomeGroupRow(group, OnPickChanged));
        foreach (var row in Groups.Where(row => row.Name.Length > 0 && row.Name != row.Group.Name).ToList())
        {
            FollowRename(row.Name, row.Group.Name);
        }

        _picked.RemoveAll(name => FindGroup(name) == null);
        HasNoGroups = groups.Count == 0;
        CanPick = !_run.IsActive && groups.Count > 1;
        if (_run.IsActive) IsPicking = false;
        CanReorder = !_run.IsActive && !IsPicking;

        foreach (var row in Groups)
        {
            var group = row.Group;
            var running = _run.IsActive && group.Name == _run.Group;
            var hasWork = group.Projects.Any(item => item.Status == "Enabled");
            var order = _picked.IndexOf(group.Name);
            row.Name = group.Name;
            row.RunningText = !running ? "" : _run.Phase == HomeRunPhase.Paused ? "일시정지" : "실행 중";
            row.IsRunVisible = !IsPicking && !_run.IsActive;
            row.IsRunEnabled = hasWork;
            row.IsPicking = IsPicking;
            row.IsPickable = hasWork;
            row.IsPicked = order >= 0;
            row.PickOrder = order >= 0 ? $"{order + 1}" : "";
        }

        HasPicked = _picked.Count > 0;
        PickText = HasPicked ? $"{_picked.Count}개 이어서 실행" : "이어서 실행";
        SelectedRow = Groups.FirstOrDefault(row => row.Group == Selected);
    }

    private void RefreshItems()
    {
        var group = Selected;
        HasGroup = group != null;
        Sync(Items, group?.Projects ?? [], row => row.Project, item => new HomeItemRow(item, OnItemSwitched));
        HasNoItems = group is { Projects.Count: 0 };
        IsLocked = group != null && _run.IsActive && _run.Queue.Contains(group.Name);
        IsEditable = group != null && !IsLocked;

        // 끝난 뒤에는 멈춘 자리만 남기고 진행 표시를 지운다.
        var mine = group != null && group.Name == _run.Group && _run.Phase is not (HomeRunPhase.Idle or HomeRunPhase.Finished);
        for (var i = 0; i < Items.Count; i++)
        {
            var row = Items[i];
            var item = row.Project;
            row.Number = $"{i + 1}";
            row.IsOn = item.Status == "Enabled";
            row.Title = HomeText.Title(item);
            row.Detail = HomeText.Detail(item);
            row.State = _run.Phase != HomeRunPhase.Idle && _run.Failed.Contains((group!.Name, i)) ? HomeItemState.Failed
                : item.Status != "Enabled" ? HomeItemState.Off
                : !mine || i > _run.Index ? HomeItemState.Waiting
                : i < _run.Index ? HomeItemState.Done
                : _run.Phase switch
                {
                    HomeRunPhase.Failed => HomeItemState.Failed,
                    HomeRunPhase.Paused or HomeRunPhase.Stopped => HomeItemState.Paused,
                    _ => HomeItemState.Running,
                };
        }
    }

    // 줄을 새로 만들면 고른 줄과 스크롤이 풀리므로 바뀐 줄만 고친다.
    private static void Sync<TRow, TItem>(ObservableCollection<TRow> rows, IReadOnlyList<TItem> items,
        Func<TRow, TItem> item, Func<TItem, TRow> create) where TItem : class
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (i < rows.Count && item(rows[i]) == items[i]) continue;
            var from = -1;
            for (var j = i + 1; j < rows.Count && from < 0; j++)
            {
                if (item(rows[j]) == items[i]) from = j;
            }

            if (from >= 0) rows.Move(from, i);
            else rows.Insert(i, create(items[i]));
        }

        while (rows.Count > items.Count) rows.RemoveAt(rows.Count - 1);
    }

    // ---- 실행 ----

    private async Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from = null)
    {
        if (groups.Count == 0) return;
        if (_run.IsActive || _engine.IsBusy)
        {
            ShowToast("이미 실행 중인 작업이 있습니다.");
            return;
        }

        HideToast();
        CancelPick();
        _followed = "";
        var running = _engine.RunAsync(groups, from);
        Refresh();
        await running;
        Refresh();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunGroup(HomeGroupRow row) => RunAsync([row.Group]);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunSelected() => Selected is { } group ? RunAsync([group]) : Task.CompletedTask;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunFrom(HomeItemRow row) => Selected is { } group ? RunAsync([group], row.Project) : Task.CompletedTask;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Resume()
    {
        var item = FindGroup(_run.Group)?.Projects.ElementAtOrDefault(_run.Index);
        var rest = _run.Queue.SkipWhile(name => name != _run.Group).Select(FindGroup).OfType<ScriptGroup>().ToList();
        return RunAsync(rest, item);
    }

    [RelayCommand]
    private void TogglePause()
    {
        if (!_run.IsActive) return;
        _engine.TogglePause();
        Refresh();
    }

    [RelayCommand]
    private void Stop()
    {
        _tracker.StopRequested();
        _engine.Stop();
        Refresh();
    }

    [RelayCommand]
    private void CloseResult()
    {
        if (_run.Phase == HomeRunPhase.Idle) _childRunClosed = DateTime.UtcNow;
        _tracker.Clear();
        Refresh();
    }

    [RelayCommand]
    private void OpenLog()
    {
        var folder = Global.Absolute("log");
        var file = Directory.Exists(folder)
            ? new DirectoryInfo(folder).GetFiles("better-genshin-impact*.log").MaxBy(info => info.LastWriteTime)
            : null;
        if (file == null)
        {
            ShowToast("아직 로그가 없습니다.");
            return;
        }

        Process.Start(new ProcessStartInfo(file.FullName) { UseShellExecute = true });
    }

    // ---- 여러 그룹 ----

    [RelayCommand]
    private void StartPick()
    {
        _picked.Clear();
        IsPicking = true;
        Refresh();
    }

    [RelayCommand]
    private void CancelPick()
    {
        _picked.Clear();
        IsPicking = false;
        Refresh();
    }

    private void OnPickChanged(HomeGroupRow row)
    {
        if (_refreshing) return;
        _picked.Remove(row.Name);
        if (row.IsPicked) _picked.Add(row.Name);
        Refresh();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RunPicked() => RunAsync(_picked.Select(FindGroup).OfType<ScriptGroup>().ToList());

    // ---- 그룹 편집 ----

    [RelayCommand]
    private void AddGroup()
    {
        if (AskName("새 그룹", "") is not { } name) return;
        var group = new ScriptGroup { Name = name };
        _scheduler.ScriptGroups.Add(group);
        Select(group);
    }

    [RelayCommand]
    private void RenameGroup()
    {
        if (!IsEditable || Selected is not { } group || AskName("이름 바꾸기", group.Name) is not { } name) return;
        var old = group.Name;
        try
        {
            File.Move(GroupFile(old), GroupFile(name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowToast($"이름을 바꾸지 못했습니다: {e.Message}");
            return;
        }

        group.Name = name;
        Save(group);
        Refresh();
    }

    // 이름으로 그룹을 가리키는 설정도 함께 바꾼다. 원본 스케줄러 화면에서 바꾼 이름도 여기로 온다.
    private void FollowRename(string old, string name)
    {
        if (_config.NextScriptGroupName == old) _config.NextScriptGroupName = name;
        var flags = _config.NextScheduledTask;
        for (var i = 0; i < flags.Count; i++)
        {
            if (flags[i].Item1 == old) flags[i] = (name, flags[i].Item2, flags[i].Item3, flags[i].Item4);
        }
    }

    [RelayCommand]
    private void CopyGroup()
    {
        if (Selected is not { } group) return;
        var name = $"{group.Name} 복사본";
        for (var i = 2; FindGroup(name) != null; i++) name = $"{group.Name} 복사본 {i}";
        var copy = ScriptGroup.FromJson(group.ToJson());
        copy.Name = name;
        _scheduler.ScriptGroups.Insert(_scheduler.ScriptGroups.IndexOf(group) + 1, copy);
        Select(copy);
    }

    [RelayCommand]
    private void MoveGroup(string step)
    {
        if (Selected is { } group) MoveGroupTo(group, _scheduler.ScriptGroups.IndexOf(group) + int.Parse(step));
    }

    private void MoveGroupTo(ScriptGroup group, int to)
    {
        var from = _scheduler.ScriptGroups.IndexOf(group);
        if (from < 0 || to < 0 || to >= _scheduler.ScriptGroups.Count || from == to) return;
        _scheduler.ScriptGroups.Move(from, to);
        Select(group);
    }

    [RelayCommand]
    private void DeleteGroup()
    {
        if (!IsEditable || Selected is not { } group) return;
        var index = _scheduler.ScriptGroups.IndexOf(group);
        _scheduler.ScriptGroups.Remove(group);
        File.Delete(GroupFile(group.Name));
        Select(_scheduler.ScriptGroups.ElementAtOrDefault(index) ?? _scheduler.ScriptGroups.LastOrDefault());
        ShowToast($"{group.Name} 그룹을 삭제했습니다.", () =>
        {
            if (FindGroup(group.Name) != null) return;
            _scheduler.ScriptGroups.Insert(Math.Min(index, _scheduler.ScriptGroups.Count), group);
            Select(group);
        });
    }

    [RelayCommand]
    private void OpenGroupSettings()
    {
        if (!IsEditable) return;
        _scheduler.OpenScriptGroupSettingsCommand.Execute(null);
        Refresh();
    }

    // ---- 작업 편집 ----

    [RelayCommand]
    private void AddItem()
    {
        if (!IsEditable) return;
        var choices = ScriptControlViewModel.LoadAllJsScriptProjects()
            .Select(script => new ScriptGroupProject(script))
            .OrderBy(HomeText.IsHelper).ThenBy(HomeText.Title, StringComparer.CurrentCulture)
            .Select(item => new CheckBox { Content = HomeText.Title(item), Tag = item, ToolTip = item.FolderName }).ToList();
        if (choices.Count == 0)
        {
            ShowToast("받은 스크립트가 없습니다. ‘스크립트 받기’에서 먼저 받아 주세요.");
            return;
        }

        var panel = new StackPanel();
        foreach (var kind in choices.GroupBy(choice => HomeText.IsHelper((ScriptGroupProject)choice.Tag)))
        {
            panel.Children.Add(new TextBlock
            {
                Text = kind.Key ? "앞뒤에 넣는 보조 작업" : "자동화 작업",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, panel.Children.Count > 0 ? 16 : 0, 0, 4),
            });
            foreach (var choice in kind) panel.Children.Add(choice);
        }

        var list = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        if (PromptDialog.Prompt("넣을 작업을 고르세요", "작업 추가", list, new Size(460, 560)).Length == 0) return;
        foreach (var choice in choices.Where(choice => choice.IsChecked == true))
        {
            Selected!.AddProject((ScriptGroupProject)choice.Tag);
        }

        SaveSelected();
    }

    [RelayCommand]
    private void OpenItemSettings(HomeItemRow row)
    {
        if (!IsEditable) return;
        if (row.Project.Type == "Javascript") _scheduler.EditJsScriptSettingsCommand.Execute(row.Project);
        else _scheduler.EditScriptCommonCommand.Execute(row.Project);
        SaveSelected();
    }

    private void OnItemSwitched(HomeItemRow row)
    {
        if (_refreshing || !IsEditable) return;
        row.Project.Status = row.IsOn ? "Enabled" : "Disabled";
        SaveSelected();
    }

    [RelayCommand]
    private void MoveItemUp(HomeItemRow row) => MoveItem(row, Items.IndexOf(row) - 1);

    [RelayCommand]
    private void MoveItemDown(HomeItemRow row) => MoveItem(row, Items.IndexOf(row) + 1);

    private void MoveItem(HomeItemRow row, int to)
    {
        if (!IsEditable || Selected is not { } group) return;
        var from = group.Projects.IndexOf(row.Project);
        if (from < 0 || to < 0 || to >= group.Projects.Count || from == to) return;
        group.Projects.Move(from, to);
        CloseEndedRun(group);
        SaveSelected();
    }

    [RelayCommand]
    private void RemoveItem(HomeItemRow row)
    {
        if (!IsEditable || Selected is not { } group) return;
        var index = group.Projects.IndexOf(row.Project);
        if (index < 0) return;
        group.Projects.RemoveAt(index);
        CloseEndedRun(group);
        SaveSelected();
        ShowToast($"{row.Title} 작업을 뺐습니다.", () =>
        {
            if (!_scheduler.ScriptGroups.Contains(group)) return;
            _scheduler.SelectedScriptGroup = group;
            group.Projects.Insert(Math.Min(index, group.Projects.Count), row.Project);
            SaveSelected();
        });
    }

    // 자리가 바뀌면 지난 실행의 '멈춘 작업'이 다른 작업을 가리키게 되므로 결과를 닫는다.
    private void CloseEndedRun(ScriptGroup group)
    {
        if (group.Name == _run.Group || _run.Failed.Any(fail => fail.Group == group.Name)) _tracker.Clear();
    }

    void IDropTarget.DragOver(IDropInfo info)
    {
        if (info.TargetCollection != info.DragInfo?.SourceCollection) return;
        if (!(info.Data is HomeItemRow ? IsEditable : info.Data is HomeGroupRow && CanReorder)) return;
        info.Effects = DragDropEffects.Move;
        info.DropTargetAdorner = DropTargetAdorners.Insert;
    }

    void IDropTarget.Drop(IDropInfo info)
    {
        if (info.Data is HomeItemRow item) MoveItem(item, Target(Items.IndexOf(item)));
        else if (info.Data is HomeGroupRow group && CanReorder) MoveGroupTo(group.Group, Target(Groups.IndexOf(group)));

        // 끌던 줄이 빠지면 그 아래 자리가 하나씩 당겨진다.
        int Target(int from) => info.InsertIndex > from ? info.InsertIndex - 1 : info.InsertIndex;
    }

    // ---- 다른 화면 ----

    [RelayCommand]
    private void OpenChildSession() => _childSession.ShowWindow();

    [RelayCommand]
    private void OpenScriptRepo() => _scheduler.OpenLocalScriptRepoCommand.Execute(null);

    [RelayCommand]
    private void OpenNotification() => _navigation.Navigate(typeof(NotificationSettingsPage));

    [RelayCommand]
    private void OpenHotKey() => _navigation.Navigate(typeof(HotKeyPage));

    [RelayCommand]
    private void OpenSettings() => _navigation.Navigate(typeof(CommonSettingsPage));

    [RelayCommand]
    private void OpenGuide() => _navigation.Navigate(typeof(KoreanGuidePage));

    [RelayCommand]
    private void GoHome() => _navigation.Navigate(typeof(KoreanHomePage));

    [RelayCommand]
    private void ToggleMenu() => IsMenuVisible = !IsMenuVisible;

    // ---- 알림 줄과 저장 ----

    private void ShowToast(string text, Action? undo = null)
    {
        Toast = text;
        _undo = undo;
        CanUndo = undo != null;
        _toastUntil = DateTime.Now.AddSeconds(8);
    }

    private void HideToast()
    {
        Toast = "";
        _undo = null;
        CanUndo = false;
    }

    [RelayCommand]
    private void Undo()
    {
        var undo = _undo;
        HideToast();
        undo?.Invoke();
        Refresh();
    }

    private string? AskName(string title, string current)
    {
        var question = "그룹 이름";
        var value = current;
        while (true)
        {
            value = PromptDialog.Prompt(question, title, value).Trim();
            if (value.Length == 0 || value == current) return null;
            if (value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) question = "그룹 이름 (\\ / : * ? \" < > | 는 쓸 수 없습니다)";
            else if (_scheduler.ScriptGroups.Any(group => group.Name != current && group.Name.Equals(value, StringComparison.OrdinalIgnoreCase)))
                question = "그룹 이름 (같은 이름의 그룹이 있습니다)";
            else return value;
        }
    }

    private string GroupFile(string name) => Path.Combine(_scheduler.ScriptGroupPath, $"{name}.json");

    private void SaveSelected()
    {
        if (Selected is { } group) Save(group);
        Refresh();
    }

    private void Save(ScriptGroup group)
    {
        try
        {
            group.WriteToFileAtomically(GroupFile(group.Name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowToast($"{group.Name} 그룹을 저장하지 못했습니다: {e.Message}");
        }
    }
}
