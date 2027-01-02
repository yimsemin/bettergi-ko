using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.Service;
using BetterGenshinImpact.Service.ChildSession;
using BetterGenshinImpact.Service.ExternalAccess.Logging;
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

    public KoreanUpdate Update => KoreanUpdate.Instance;

    public ObservableCollection<HomeGroupRow> Groups { get; } = [];
    public ObservableCollection<HomeItemRow> Items { get; } = [];

    // 상태 상자
    [ObservableProperty] private HomeRunPhase _phase;
    [ObservableProperty] private string _statusTitle = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _isActive;
    [ObservableProperty] private bool _isEnded;
    [ObservableProperty] private bool _hasFailures;
    [ObservableProperty] private bool _needsGamePath;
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

    // 본창: 분리 데스크톱의 BetterGI가 알린 상태와, 시키고 답을 기다리는 일
    private ChildRunStatus? _child;
    private bool _childShown;
    private ChildRunCommand? _sent;
    [ObservableProperty] private bool _isChildConnected;
    // 한국어판: 분리 데스크톱에 세션이 있고 안쪽 BetterGI의 응답이 없을 때 홈에 보인다.
    [ObservableProperty] private bool _showChildLaunch;

    // 분리 데스크톱: 본창이 시킨 일의 결과
    private ChildRunReply? _reply;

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
    [ObservableProperty] private string _playerBirthdayText = "";

    // 한국어판: 끼워 넣기 설정은 실행하는 쪽과 같은 파일을 쓴다.
    private static ScheduledGroupConfig ScheduledGroup => ScheduledGroupConfig.Instance;
    // 한국어판: 저장이 끝난 뒤 스위치와 설정 단추에 반영한다.
    [ObservableProperty] private bool _scheduledGroupEnabled;
    // 한국어판: 시각과 그룹을 한 줄로 보인다.
    [ObservableProperty] private string _scheduledGroupText = "";
    // 한국어판: 켜져 있을 때는 말줄임 없이 전체 문구를 보인다.
    [ObservableProperty] private string _scheduledGroupTip = "실행 중인 작업을 멈추고 고른 그룹을 실행한 뒤 이어 갑니다.";

    /// <summary>분리 데스크톱 안에서 켠 BetterGI에서는 다시 열 수 없다.</summary>
    public bool IsChildSessionVisible { get; } = InstanceBootstrap.Current.Context.IsRoot;

    public KoreanHomeViewModel(ScriptControlViewModel scheduler, AllConfig config, IHomeEngine engine,
        ChildSessionService childSession, INavigationService navigation, ExternalLogHub logs)
    {
        _scheduler = scheduler;
        _config = config;
        _engine = engine;
        _childSession = childSession;
        _navigation = navigation;
        _run = _tracker.Current;
        RunProgressListener.Start(logs);
        _scheduler.PropertyChanged += OnSchedulerChanged;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => OnTick(),
            Application.Current.Dispatcher);
        _timer.Start();
    }

    // 창이 안 보일 때는 실행 상태만 따라간다.
    private void OnTick()
    {
        if (!_isChildSession) KoreanUpdate.Instance.CheckIfDue();

        if (_isChildSession && ChildRunStore.Take(DateTime.UtcNow) is { } command)
        {
            _reply = new ChildRunReply(command.Id, Obey(command));
        }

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
        HideToast();
        ReloadGroups();
    }

    // 다른 창의 BetterGI가 바꾼 그룹도 보이도록 다시 읽는다. 읽으면 선택이 풀려 이름으로 되돌린다.
    private void ReloadGroups()
    {
        var name = Selected?.Name;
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

            RefreshChild();
            RefreshStatus();
            RefreshGroups();
            RefreshScheduledGroup();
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
            ? BirthdayNotice.Create(BirthdayCalendarStore.Get(), DateTime.Now, IsBirthdaySkipped, BirthdayMail.Player)
            : new BirthdayNotice("0시 50분에 멈추고 1시 10분까지 한국어로 기다린 뒤 이어 갑니다.", "");
        BirthdayText = BirthdayMail.Enabled ? $"매일 0:50~1:10 대기 · {notice.Text}" : notice.Text;
        BirthdayButton = notice.Button;
        PlayerBirthdayText = BirthdayMail.Player is { } player ? $"내 생일 {player.Month}월 {player.Day}일" : "내 생일 넣기";
    }

    [RelayCommand]
    private void SetPlayerBirthday()
    {
        var (month, day) = BirthdayMail.Player is { } player ? (player.Month, player.Day) : (0, 0);
        var question = "게임에 넣은 플레이어 생일";
        while (true)
        {
            var months = new ComboBox { ItemsSource = Enumerable.Range(0, 13).Select(i => i == 0 ? "없음" : $"{i}월"), SelectedIndex = month, Width = 110 };
            var days = new ComboBox
            {
                ItemsSource = Enumerable.Range(1, 31).Select(i => $"{i}일"), SelectedIndex = Math.Max(day, 1) - 1, Width = 110,
                Margin = new Thickness(8, 0, 0, 0),
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            panel.Children.Add(months);
            panel.Children.Add(days);
            if (PromptDialog.Prompt(question, "내 생일", panel, new Size(400, 230)).Length == 0) return;
            (month, day) = (months.SelectedIndex, days.SelectedIndex + 1);
            if (month == 0 || day <= DateTime.DaysInMonth(2024, month)) break;
            question = $"{month}월에는 {day}일이 없습니다. 다시 골라 주세요.";
        }

        BirthdayMail.Player = month == 0 ? null : new CharacterBirthday("", month, day, null);
        RefreshBirthday();
    }

    private static DateTime BirthdayNight => BirthdayMailTime.NextStart(DateTime.Now, null).Date;

    private bool IsBirthdaySkipped => BirthdayMail.Skipped == BirthdayNight;

    [RelayCommand]
    private void ToggleBirthdaySkip()
    {
        BirthdayMail.Skipped = IsBirthdaySkipped ? null : BirthdayNight;
        RefreshBirthday();
    }

    // 한국어판: 다른 창이 저장한 설정과 오늘 몫이 끝났는지도 반영한다.
    private void RefreshScheduledGroup()
    {
        ScheduledGroup.Refresh();
        ScheduledGroupEnabled = ScheduledGroup.Enabled;
        var time = ScheduledGroup.Time;
        var group = ScheduledGroup.Group;
        var today = DateTime.Today;
        var timeText = time.ToString(@"hh\:mm");
        string text;
        // 꺼져 있어도 무엇을 켜는지 같은 이름으로 보인다.
        if (!ScheduledGroupEnabled) text = $"{timeText}에 ‘{(FindGroup(group) == null ? "특정 작업 그룹" : group)}’ 끼워 실행";
        else if (FindGroup(group) == null) text = $"{timeText}에 끼워 실행할 그룹을 다시 골라 주세요";
        else
        {
            text = $"{timeText}에 ‘{group}’ 끼워 실행";
            if (ScheduledGroup.LastRun?.Date == today) text += " · 다음은 내일"; // 실행했든 건너뛰었든 오늘 몫은 끝났다
            else if (BirthdayMail.Enabled && BirthdayMailTime.IsWaiting(today + time)) text += " · 생일 편지를 기다린 뒤";
        }

        ScheduledGroupText = text;
        ScheduledGroupTip = ScheduledGroupEnabled ? text : "실행 중인 작업을 멈추고 고른 그룹을 실행한 뒤 이어 갑니다.";
    }

    // 한국어판: 쓸 그룹이 없으면 확인을 받은 뒤에만 켠다.
    [RelayCommand]
    private void ToggleScheduledGroup()
    {
        RefreshScheduledGroup();
        OnPropertyChanged(nameof(ScheduledGroupEnabled));
        if (!ScheduledGroupEnabled && FindGroup(ScheduledGroup.Group) == null) SetScheduledGroup();
        else ApplyScheduledGroup(!ScheduledGroupEnabled, ScheduledGroup.Time, ScheduledGroup.Group);
    }

    // 한국어판: 시각과 그룹을 함께 고른다. 취소하면 저장하지 않는다.
    [RelayCommand]
    private void SetScheduledGroup()
    {
        var time = ScheduledGroup.Time;
        var group = FindGroup(ScheduledGroup.Group)?.Name;
        if (ScheduledGroup.Group.Length == 0) group = FindGroup("매일 하는 일")?.Name;
        var question = "끼워 넣을 시각과 그룹을 고르세요.";
        var hours = new ComboBox { ItemsSource = Enumerable.Range(0, 24).Select(i => $"{i:00}시"), SelectedIndex = time.Hours, Width = 76 };
        var minutes = new ComboBox
        {
            ItemsSource = Enumerable.Range(0, 60).Select(i => $"{i:00}분"), SelectedIndex = time.Minutes, Width = 76,
            Margin = new Thickness(8, 0, 0, 0),
        };
        var groups = new ComboBox { MinWidth = 180, MaxWidth = 220, Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(hours, "시");
        AutomationProperties.SetName(minutes, "분");
        AutomationProperties.SetName(groups, "끼워 넣을 그룹");
        while (true)
        {
            var names = _scheduler.ScriptGroups.Select(candidate => candidate.Name).ToList();
            if (names.Count == 0)
            {
                ShowToast("끼워 넣을 작업 그룹을 먼저 만들어 주세요.");
                return;
            }

            groups.ItemsSource = names;
            groups.SelectedItem = group;
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            panel.Children.Add(hours);
            panel.Children.Add(minutes);
            panel.Children.Add(groups);
            var result = PromptDialog.Prompt(question, "끼워 넣기", panel, new Size(490, 230));
            panel.Children.Clear();
            if (result.Length == 0) return;
            group = groups.SelectedItem as string;
            if (group != null && FindGroup(group) != null)
            {
                ApplyScheduledGroup(true, new TimeSpan(hours.SelectedIndex, minutes.SelectedIndex, 0), group);
                return;
            }

            question = "끼워 넣을 그룹을 다시 골라 주세요.";
        }
    }

    // 한국어판: 저장이 실패하면 파일에 남은 설정을 다시 보인다.
    private void ApplyScheduledGroup(bool enabled, TimeSpan time, string group)
    {
        try
        {
            ScheduledGroup.Apply(enabled, time, group);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowToast($"끼워 넣기 설정을 저장하지 못했습니다: {e.Message}");
        }

        RefreshScheduledGroup();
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
        HasFailures = _run.Phase == HomeRunPhase.Finished && _run.Failed.Count > 0;
        // 작업을 하나도 시작하지 못하고 멈추면 게임 연결을 확인해야 한다.
        NeedsGamePath = _run.Phase == HomeRunPhase.Failed && item == null && !_engine.IsGameConnected;
        // 0.01 단위로만 바꾸어 분리 데스크톱의 상태 파일을 자주 쓰지 않는다.
        Progress = Math.Round(_run.Fraction ?? 0, 2);
        var time = HomeText.Duration(_run.Elapsed);
        var parts = new List<string>();
        if (item != null && _run.Inserted.Length > 0)
        {
            // 한국어판: 끼운 그룹의 작업과 헷갈리지 않게 멈춰 둔 작업은 뒤에 할 일로 적는다.
            parts.Add($"끝나면 {HomeText.Title(item)} 다시 시작");
        }
        else if (item != null)
        {
            var enabled = group!.Projects.Where(project => project.Status == "Enabled").ToList();
            parts.Add(HomeText.Title(item));
            if (enabled.Contains(item)) parts.Add($"작업 {enabled.IndexOf(item) + 1}/{enabled.Count}");
        }

        if (_run.Queue.Count > 1 && _run.Inserted.Length == 0) parts.Add($"그룹 {_run.Queue.ToList().IndexOf(_run.Group) + 1}/{_run.Queue.Count}");
        if (_run.Interlude != null) parts.Insert(0, _run.Interlude);
        if (_run.Progress.Length > 0) parts.Add(_run.Progress);
        var place = string.Join(" · ", parts);
        parts.Add(IsActive ? HomeText.Passed(_run.Elapsed) : time);
        var progress = string.Join(" · ", parts);

        (StatusTitle, StatusText) = _run.Phase switch
        {
            HomeRunPhase.Connecting when _run.Group.Length > 0 => ($"{_run.Group} 시작하는 중", $"게임에 연결하고 있습니다. · {time}"),
            HomeRunPhase.Connecting => ("다른 작업 실행 중", time),
            HomeRunPhase.Running => ($"{_run.Group} 실행 중", progress),
            HomeRunPhase.Paused => (_run.Group.Length > 0 ? $"{_run.Group} 일시정지됨" : "일시정지됨", progress),
            HomeRunPhase.Stopped => ($"{_run.Group} 정지함", progress),
            HomeRunPhase.Failed => ($"{HomeText.WithSubject(_run.Group)} 멈췄습니다", FailText(item)),
            HomeRunPhase.Finished => (FinishTitle(), FinishText(time)),
            _ when NeedsStopKey => ("정지 단축키를 정해 주세요", "실행 중에는 프로그램이 마우스를 쓰므로 키로 멈출 수 있어야 합니다."),
            _ => ("대기 중", "그룹의 ‘실행’을 누르면 게임 연결부터 자동으로 진행합니다."),
        };
        HasProgress = IsActive && _run.Fraction != null;
        if (_isChildSession)
        {
            var now = DateTime.UtcNow;
            var text = !IsActive ? StatusText
                : _run.Phase != HomeRunPhase.Connecting ? place
                : _run.Group.Length > 0 ? "게임에 연결하고 있습니다." : "";
            var queue = IsActive && _run.Inserted.Length > 0 && !_run.Queue.Contains(_run.Inserted)
                ? _run.Queue.Append(_run.Inserted)
                : _run.Queue;
            ChildRunStore.Write(new ChildRunStatus(Phase, StatusTitle, text, Progress, now - _run.Elapsed, now)
            {
                Queue = [.. queue], Group = _run.Group, Index = _run.Index, From = _run.From, CanResume = CanResume,
                Failed = [.. _run.Failed.Select(fail => new ChildRunItem(fail.Group, fail.Index))],
                Reply = _reply,
            });
        }
    }

    // 본창에서 실행한 것이 없으면 상태 상자에 분리 데스크톱의 상태와 단추를 보이고, 있으면 그 아래 한 줄로 붙인다.
    private bool ShowChildRun()
    {
        var child = IsChildSessionVisible
            ? ChildRunView.Create(_child, DateTime.UtcNow, _childRunClosed, HomeText.Passed)
            : null;
        _childShown = child != null && (_run.Phase == HomeRunPhase.Idle || child.IsActive && !_run.IsActive);
        ChildRunLine = child != null && !_childShown ? child.Line : "";
        if (!_childShown) return false;

        (Phase, StatusTitle, StatusText, Progress) = (child!.Phase, child.Title, child.Text, child.Progress);
        HasProgress = child.IsActive && Progress > 0;
        IsActive = child.IsActive;
        IsEnded = !child.IsActive;
        CanResume = !child.IsActive && IsChildConnected && _child!.CanResume;
        HasFailures = child.HasFailures;
        NeedsGamePath = false; // 분리 데스크톱의 게임 설정은 그 안에서 본다.
        PauseText = child.Phase == HomeRunPhase.Paused ? "계속" : "일시정지";
        PauseKey = StopKey = ""; // 단축키는 분리 데스크톱 안에서만 듣는다.
        NeedsStopKey = false;
        return true;
    }

    // ---- 분리 데스크톱에 시키기 ----

    private bool IsChildActive => IsChildConnected && _child is { IsActive: true };

    // 분리 데스크톱이 켜져 있으면 실행은 그 안에서만 한다. 안의 BetterGI를 찾지 못해도 이 화면의 게임에서 돌리지 않는다.
    private bool ChildOwnsRun => IsChildSessionVisible && (IsChildConnected || HasChildSession());

    // 다른 곳에서 만든 분리 데스크톱도 게임을 돌리고 있을 수 있어, 만든 곳을 따지지 않는다.
    private bool HasChildSession()
    {
        _childSession.RefreshState();
        return _childSession.ChildSessionId is not null;
    }

    // 그룹과 작업 줄에 표시할 실행
    private HomeRunSnapshot Shown => _childShown && IsChildConnected && _child is { } child
        ? new HomeRunSnapshot(child.Phase, child.Queue, child.Group, child.Index, null,
            child.Failed.Select(fail => (fail.Group, fail.Index)).ToList(), "", TimeSpan.Zero) { From = child.From }
        : _run;

    private void RefreshChild()
    {
        if (!IsChildSessionVisible) return;
        var now = DateTime.UtcNow;
        _child = ChildRunStore.Read();
        IsChildConnected = _child?.IsConnected(now) == true;
        ShowChildLaunch = _childSession.ChildSessionId != null && !IsChildConnected;
        if (_sent == null) return;
        if (_child?.Reply is { } reply && reply.Id == _sent.Id)
        {
            if (reply.Error.Length > 0) ShowToast($"분리 데스크톱: {reply.Error}");
            _sent = null;
        }
        else if (_sent.IsExpired(now))
        {
            ShowToast("분리 데스크톱의 BetterGI가 응답하지 않습니다. 홈에서 ‘분리 데스크톱의 BetterGI 켜기’를 확인해 주세요.");
            _sent = null;
        }
    }

    // 한국어판: 안쪽 BetterGI를 켜고 홈에서 상태를 받을 때까지 이 단추의 재실행을 막는다.
    [RelayCommand]
    private async Task LaunchChildBetterGiAsync()
    {
        if (!IsChildSessionVisible) return;
        RefreshChild();
        if (IsChildConnected) return;

        var sessionId = ChildSessionNativeMethods.TryGetChildSessionId();
        if (sessionId is null)
        {
            ShowToast("분리 데스크톱 세션이 없습니다. 먼저 분리 데스크톱을 열어 주세요.");
            return;
        }

        try
        {
            if (!await _childSession.LaunchBetterGiAsync(sessionId.Value))
            {
                ShowToast("분리 데스크톱의 BetterGI가 이미 켜져 있거나 켜지는 중입니다. 계속 응답이 없으면 그 창을 확인해 주세요.");
                return;
            }

            var started = Stopwatch.GetTimestamp();
            ShowToast("분리 데스크톱의 BetterGI를 켜는 중입니다.");
            while (ChildSessionNativeMethods.TryGetChildSessionId() == sessionId)
            {
                RefreshChild();
                if (IsChildConnected)
                {
                    ShowToast("분리 데스크톱의 BetterGI가 연결됐습니다.");
                    return;
                }
                if (Stopwatch.GetElapsedTime(started) >= ChildBetterGiLaunchGuard.StartupTimeout)
                {
                    ShowToast("실행을 요청했지만 분리 데스크톱의 BetterGI가 20초 동안 응답하지 않았습니다.");
                    return;
                }
                await Task.Delay(500);
            }

            ShowToast("분리 데스크톱 세션이 닫히거나 바뀌었습니다.");
        }
        catch (Exception e)
        {
            var reason = ChildSessionNativeMethods.TryGetChildSessionId() != sessionId
                ? "분리 데스크톱 세션이 닫히거나 바뀌었습니다."
                : e.GetBaseException() switch
                {
                    FileNotFoundException => "BetterGI 실행 파일을 찾을 수 없습니다.",
                    UnauthorizedAccessException or COMException { HResult: unchecked((int)0x80070005) }
                        => "Windows에서 실행에 필요한 권한을 거부했습니다.",
                    COMException com => $"Windows 작업 스케줄러 오류가 발생했습니다(0x{com.HResult:X8}).",
                    _ => $"Windows에 실행을 요청하는 중 오류가 발생했습니다(0x{e.GetBaseException().HResult:X8})."
                };
            ShowToast($"분리 데스크톱의 BetterGI를 켜지 못했습니다. {reason}");
        }
    }

    private void Send(ChildRunAction action, string[]? groups = null, int from = -1)
    {
        HideToast();
        try
        {
            var command = ChildRunCommand.Create(action, DateTime.UtcNow, groups, from);
            ChildRunStore.Send(command);
            _sent = command;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowToast($"분리 데스크톱에 알리지 못했습니다: {e.Message}");
        }
    }

    /// <summary>본창이 시킨 일을 한다.</summary>
    /// <returns>하지 못한 이유. 했으면 빈 문자열</returns>
    private string Obey(ChildRunCommand command)
    {
        _tracker.Observe(_engine.IsBusy, _engine.IsPaused);
        _run = _tracker.Current;
        switch (command.Action)
        {
            case ChildRunAction.Pause or ChildRunAction.Continue or ChildRunAction.Stop when !_run.IsActive:
                return "실행 중인 작업이 없습니다.";
            case ChildRunAction.Pause:
                if (!_engine.IsPaused) TogglePause();
                return "";
            case ChildRunAction.Continue:
                if (_engine.IsPaused) TogglePause();
                return "";
            case ChildRunAction.Stop:
                Stop();
                return "";
        }

        if (_run.IsActive || _engine.IsBusy) return "이미 실행 중인 작업이 있습니다.";

        // 본창에서 고친 그룹을 저장된 파일에서 다시 읽는다.
        if (command.Action == ChildRunAction.Resume)
        {
            var before = StoppedItem;
            ReloadGroups();
            if (before == null || StoppedItem is not { Status: "Enabled" } item || (item.FolderName, item.Name) != (before.FolderName, before.Name))
            {
                return "그룹의 작업이 바뀌어 이어서 실행할 수 없습니다. ‘여기부터 실행’을 써 주세요.";
            }

            _ = Resume();
            return "";
        }

        ReloadGroups();
        var groups = command.Groups.Select(FindGroup).OfType<ScriptGroup>().ToList();
        if (groups.Count == 0 || groups.Count != command.Groups.Length) return "그룹을 찾지 못했습니다.";
        var from = command.From >= 0 ? groups[0].Projects.ElementAtOrDefault(command.From) : null;
        if (command.From >= 0 && from == null) return "시작할 작업을 찾지 못했습니다.";
        _ = RunHereAsync(groups, from);
        return "";
    }

    private string FailText(ScriptGroupProject? item)
    {
        var reason = _run.Message.Length > 0 ? Service.I18n.KoreanTextPatcher.TranslateNotification(_run.Message) : null;
        if (item != null) return $"{HomeText.Title(item)}: {reason ?? "원인은 로그에서 확인할 수 있습니다."}";
        if (_engine.IsGameConnected) return reason ?? "실행할 작업이 없거나 그룹을 읽지 못했습니다. 그룹의 작업과 로그를 확인해 주세요.";
        return $"{reason ?? "게임에 연결하지 못했거나 실행할 작업이 없습니다."} 원신을 켠 뒤 다시 실행하거나 원신 설치 위치를 확인해 주세요.";
    }

    private string FinishTitle()
    {
        var title = _run.Queue.Count > 1 ? $"그룹 {_run.Queue.Count}개를 모두 끝냈습니다" : $"{_run.Group} 완료";
        if (_run.Failed.Count == 0) return title;
        var name = _run.Queue.Count > 1 ? $"그룹 {_run.Queue.Count}개" : _run.Group;
        return $"{name} 실행 끝 · 작업 {_run.Failed.Count}개 실패";
    }

    // 한국어판: 여러 그룹을 돌렸거나 끼운 그룹의 작업이 실패했으면 그룹 이름을 붙인다.
    private string FinishText(string time)
    {
        if (_run.Failed.Count == 0) return $"걸린 시간 {time}";
        var names = _run.Failed
            .Select(fail => (fail.Group, Item: FindGroup(fail.Group)?.Projects.ElementAtOrDefault(fail.Index)))
            .Where(fail => fail.Item != null)
            .Select(fail => _run.Queue.Count > 1 || !_run.Queue.Contains(fail.Group)
                ? $"{fail.Group} › {HomeText.Title(fail.Item!)}"
                : HomeText.Title(fail.Item!))
            // 같은 이름의 작업이 여럿 실패하면 제목의 개수와 맞게 횟수를 적는다.
            .GroupBy(name => name)
            .Select(same => same.Count() > 1 ? $"{same.Key} {same.Count()}개" : same.Key);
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
        var shown = Shown;
        var busy = _run.IsActive || IsChildActive;
        CanPick = !busy && groups.Count > 1;
        if (busy) IsPicking = false;
        CanReorder = !busy && !IsPicking;

        foreach (var row in Groups)
        {
            var group = row.Group;
            var running = shown.IsActive && group.Name == shown.Group;
            var hasWork = group.Projects.Any(item => item.Status == "Enabled");
            var order = _picked.IndexOf(group.Name);
            row.Name = group.Name;
            row.RunningText = !running ? "" : shown.Phase == HomeRunPhase.Paused ? "일시정지" : "실행 중";
            row.IsRunVisible = !IsPicking && !busy;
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
        IsLocked = group != null && (_run.IsActive && (_run.Queue.Contains(group.Name) || _run.Inserted == group.Name)
                                     || IsChildActive && _child!.Queue.Contains(group.Name));
        IsEditable = group != null && !IsLocked;

        // 끝난 뒤에는 멈춘 자리만 남기고 진행 표시를 지운다.
        var shown = Shown;
        var mine = group != null && group.Name == shown.Group && shown.Phase is not (HomeRunPhase.Idle or HomeRunPhase.Finished);
        for (var i = 0; i < Items.Count; i++)
        {
            var row = Items[i];
            var item = row.Project;
            row.Number = $"{i + 1}";
            row.IsOn = item.Status == "Enabled";
            row.Title = HomeText.Title(item);
            row.State = shown.Phase != HomeRunPhase.Idle && shown.Failed.Contains((group!.Name, i)) ? HomeItemState.Failed
                : item.Status != "Enabled" ? HomeItemState.Off
                : !mine || i > shown.Index ? HomeItemState.Waiting
                : i < shown.From ? HomeItemState.Skipped
                : i < shown.Index ? HomeItemState.Done
                : shown.Phase switch
                {
                    HomeRunPhase.Failed => HomeItemState.Failed,
                    HomeRunPhase.Paused or HomeRunPhase.Stopped => HomeItemState.Paused,
                    _ => HomeItemState.Running,
                };
            var detail = HomeText.Detail(item);
            row.Detail = row.State != HomeItemState.Skipped ? detail
                : detail.Length > 0 ? $"이번에는 건너뜀 · {detail}" : "이번에는 건너뜀";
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

    private Task RunAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from = null)
    {
        if (!ChildOwnsRun || groups.Count == 0) return RunHereAsync(groups, from);
        if (!IsChildConnected) return RefuseHere();
        if (_run.IsActive || IsChildActive)
        {
            ShowToast("이미 실행 중인 작업이 있습니다.");
            return Task.CompletedTask;
        }

        _tracker.Clear(); // 이 화면의 지난 결과가 남으면 분리 데스크톱의 결과를 가린다.
        Send(ChildRunAction.Run, groups.Select(group => group.Name).ToArray(), from == null ? -1 : groups[0].Projects.IndexOf(from));
        CancelPick();
        return Task.CompletedTask;
    }

    private Task RefuseHere()
    {
        ShowToast("분리 데스크톱의 BetterGI가 응답하지 않아 작업을 실행하지 않았습니다. 홈에서 ‘분리 데스크톱의 BetterGI 켜기’를 눌러 주세요.");
        return Task.CompletedTask;
    }

    private async Task RunHereAsync(IReadOnlyList<ScriptGroup> groups, ScriptGroupProject? from = null)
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
        if (_childShown)
        {
            Send(ChildRunAction.Resume);
            return Task.CompletedTask;
        }

        // 분리 데스크톱을 열기 전에 이 화면에서 멈춘 작업도 이어서 돌리지 않는다.
        if (ChildOwnsRun) return RefuseHere();

        var rest = _run.Queue.SkipWhile(name => name != _run.Group).Select(FindGroup).OfType<ScriptGroup>().ToList();
        return RunHereAsync(rest, StoppedItem);
    }

    private ScriptGroupProject? StoppedItem => FindGroup(_run.Group)?.Projects.ElementAtOrDefault(_run.Index);

    [RelayCommand]
    private void TogglePause()
    {
        if (_childShown)
        {
            Send(Phase == HomeRunPhase.Paused ? ChildRunAction.Continue : ChildRunAction.Pause);
            return;
        }

        if (!_run.IsActive) return;
        _engine.TogglePause();
        Refresh();
    }

    [RelayCommand]
    private void Stop()
    {
        if (_childShown)
        {
            Send(ChildRunAction.Stop);
            return;
        }

        _tracker.StopRequested();
        _engine.Stop();
        Refresh();
    }

    [RelayCommand]
    private void CloseResult()
    {
        if (_childShown) _childRunClosed = DateTime.UtcNow;
        else _tracker.Clear();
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

        try
        {
            ScheduledGroup.Rename(old, name);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowToast($"끼워 넣기 설정의 그룹 이름을 바꾸지 못했습니다: {e.Message}");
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
            ShowToast("받은 스크립트가 없습니다. BetterGI를 끄고 프로그램 폴더의 ‘스크립트_받기.cmd’를 실행해 주세요.");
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
    private void OpenNotification() => _navigation.Navigate(typeof(NotificationSettingsPage));

    // 단축키는 ‘설정 및 정보’에서 정한다.
    [RelayCommand]
    private void OpenHotKey() => _navigation.Navigate(typeof(KoreanGuidePage));

    [RelayCommand]
    private void OpenGamePath() => _navigation.Navigate(typeof(HomePage));

    // ‘스크립트_받기.cmd’가 있는 곳을 연다.
    [RelayCommand]
    private void OpenAppFolder() =>
        Process.Start(new ProcessStartInfo(Global.Absolute(".")) { UseShellExecute = true });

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
