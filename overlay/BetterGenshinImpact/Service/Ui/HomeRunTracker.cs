using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>한국어판: 홈에 보이는 실행 단계</summary>
public enum HomeRunPhase
{
    Idle,
    Connecting,
    Running,
    Paused,
    Finished,
    Stopped,
    Failed,
}

/// <summary>한국어판: 홈이 읽는 실행 상태. Index 는 그룹 안의 자리(0부터)이며 모르면 -1이다.</summary>
public sealed record HomeRunSnapshot(
    HomeRunPhase Phase,
    IReadOnlyList<string> Queue,
    string Group,
    int Index,
    string? Interlude,
    IReadOnlyList<(string Group, int Index)> Failed,
    string Message,
    TimeSpan Elapsed)
{
    public bool IsActive => Phase is HomeRunPhase.Connecting or HomeRunPhase.Running or HomeRunPhase.Paused;

    /// <summary>지금 하는 작업이 알린 진행 상황. 알리지 않으면 빈 문자열</summary>
    public string Progress { get; init; } = "";

    /// <summary>지금 하는 작업의 진행 정도(0~1). 남은 시간을 모르면 null</summary>
    public double? Fraction { get; init; }
}

/// <summary>한국어판: 그룹의 항목 하나를 찾을 때 쓰는 값. Settings 는 같은 객체인지로만 비교한다.</summary>
public readonly record struct HomeRunItem(string Folder, string Name, object? Settings);

// 한국어판: 설정 그룹이 어디까지 갔는지 모은다. 홈, 스케줄러, 명령줄 중 어디서 시작했든 ScriptService 가 알려 준다.
// 화면과 게임을 모르는 규칙만 있어 tests/korean-game 에서 검사한다.
public sealed class HomeRunTracker(Func<DateTime> now)
{
    public static HomeRunTracker Instance { get; } = new(() => DateTime.Now);

    private readonly object _lock = new();
    private readonly List<(string Group, int Index)> _failed = [];
    private List<string> _queue = [];
    private HomeRunPhase _phase = HomeRunPhase.Idle;
    private string _group = "";
    private int _index = -1;
    private string? _interlude;
    private string _message = "";
    private string? _stopMessage;
    private bool _paused;
    private bool _startedHere;
    private bool _sawItem;
    private DateTime _started;
    private DateTime? _ended;
    private RunProgress? _progress;
    private DateTime _itemStarted;
    private DateTime? _finish;
    private DateTime? _pausedAt;

    public HomeRunSnapshot Current
    {
        get
        {
            lock (_lock)
            {
                var phase = _phase is HomeRunPhase.Running or HomeRunPhase.Connecting && _paused ? HomeRunPhase.Paused : _phase;
                var elapsed = _phase == HomeRunPhase.Idle ? TimeSpan.Zero : (_ended ?? now()) - _started;
                var snapshot = new HomeRunSnapshot(phase, _queue.ToArray(), _group, _index, _interlude, _failed.ToArray(), _message, elapsed);
                if (_progress == null || !snapshot.IsActive) return snapshot;
                var at = _pausedAt ?? now();
                double? fraction = _finish is not { } finish ? null
                    : finish <= at ? 1
                    : Math.Clamp((at - _itemStarted) / (finish - _itemStarted), 0, 1);
                return snapshot with { Progress = _progress.ToText(at, _finish, _pausedAt != null), Fraction = fraction };
            }
        }
    }

    /// <summary>실행하는 작업이 진행 상황을 알렸다.</summary>
    public void ReportProgress(RunProgress progress)
    {
        lock (_lock)
        {
            if (_phase != HomeRunPhase.Running || _interlude != null) return;
            _progress = progress;
            _finish = (_pausedAt ?? now()) + progress.Remaining;
        }
    }

    private void ClearProgress()
    {
        _progress = null;
        _finish = null;
        _itemStarted = now();
        _pausedAt = _paused ? _itemStarted : null;
    }

    /// <summary>홈에서 실행을 눌렀다. 끝나면 Complete 를 부른다.</summary>
    public void Begin(IEnumerable<string> queue)
    {
        lock (_lock)
        {
            Reset(HomeRunPhase.Connecting);
            _startedHere = true;
            _queue = queue.ToList();
            _group = _queue.FirstOrDefault() ?? "";
        }
    }

    /// <summary>항목을 시작한다.</summary>
    public void ItemStarted(string group, int index)
    {
        lock (_lock)
        {
            if (_phase is not (HomeRunPhase.Connecting or HomeRunPhase.Running)) Reset(HomeRunPhase.Running);
            _phase = HomeRunPhase.Running;
            _sawItem = true;
            ClearProgress();
            _group = group;
            _index = index;
            if (!_queue.Contains(group)) _queue.Add(group);
        }
    }

    /// <summary>항목에서 오류가 났다. 원본은 다음 항목으로 넘어간다.</summary>
    public void ItemFailed(string group, int index)
    {
        lock (_lock)
        {
            if (!_failed.Contains((group, index))) _failed.Add((group, index));
        }
    }

    /// <summary>항목이 그룹 전체를 멈췄다.</summary>
    public void GroupStopped(string message)
    {
        lock (_lock)
        {
            _stopMessage = message;
        }
    }

    /// <summary>하던 작업을 멈추고 끼워 넣은 일. 화면에 보일 문구이며, 끝나면 null 을 넣는다.</summary>
    public void SetInterlude(string? text)
    {
        lock (_lock)
        {
            // 끼워 넣은 일이 끝나면 작업을 처음부터 다시 한다.
            if (_interlude != text) ClearProgress();
            _interlude = text;
        }
    }

    /// <summary>홈에서 시작한 실행이 끝났다.</summary>
    public void Complete(bool cancelled, string? error)
    {
        lock (_lock)
        {
            End(cancelled, error);
        }
    }

    /// <summary>주기적으로 엔진 상태를 알린다. 홈이 아닌 곳에서 시작한 실행의 시작과 끝을 여기서 안다.</summary>
    public void Observe(bool busy, bool paused)
    {
        lock (_lock)
        {
            _paused = paused && busy;
            if (_paused) _pausedAt ??= now();
            else if (_pausedAt is { } since)
            {
                // 멈춰 있던 만큼 끝나는 시각도 늦어진다.
                _itemStarted += now() - since;
                _finish += now() - since;
                _pausedAt = null;
            }

            if (_startedHere) return;
            if (busy)
            {
                if (_phase is not (HomeRunPhase.Running or HomeRunPhase.Connecting)) Reset(HomeRunPhase.Connecting);
            }
            else if (_phase is HomeRunPhase.Running or HomeRunPhase.Connecting)
            {
                // 설정 그룹이 아닌 작업이었으면 남길 결과가 없다.
                if (_sawItem) End(false, null);
                else Reset(HomeRunPhase.Idle);
            }
        }
    }

    /// <summary>사용자가 정지했다.</summary>
    public void StopRequested()
    {
        lock (_lock)
        {
            _stoppedByUser = true;
        }
    }

    private bool _stoppedByUser;

    /// <summary>끝난 결과를 닫는다.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            if (_phase is not (HomeRunPhase.Running or HomeRunPhase.Connecting)) Reset(HomeRunPhase.Idle);
        }
    }

    private void End(bool cancelled, string? error)
    {
        _startedHere = false;
        _paused = false;
        _interlude = null;
        _ended = now();
        if (cancelled || _stoppedByUser)
        {
            _phase = HomeRunPhase.Stopped;
        }
        else if (_stopMessage != null || error != null || !_sawItem)
        {
            _phase = HomeRunPhase.Failed;
            _message = _stopMessage ?? error ?? "";
        }
        else
        {
            _phase = HomeRunPhase.Finished;
        }
    }

    private void Reset(HomeRunPhase phase)
    {
        _phase = phase;
        _queue = [];
        _failed.Clear();
        _group = "";
        _index = -1;
        _interlude = null;
        _message = "";
        _stopMessage = null;
        _paused = false;
        _startedHere = false;
        _sawItem = false;
        ClearProgress();
        _stoppedByUser = false;
        _started = now();
        _ended = null;
    }

    /// <summary>
    /// 실행하는 항목이 그룹의 몇 번째인지 찾는다. 원본은 항목의 사본을 실행하므로 설정 객체로 먼저 맞추고,
    /// 설정이 없는 항목은 앞에서 실행한 자리 다음부터 같은 이름을 찾는다.
    /// </summary>
    public static int FindIndex(IReadOnlyList<HomeRunItem> items, HomeRunItem target, int last)
    {
        if (target.Settings != null)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (ReferenceEquals(items[i].Settings, target.Settings)) return i;
            }
        }

        var same = Enumerable.Range(0, items.Count)
            .Where(i => items[i].Folder == target.Folder && items[i].Name == target.Name).ToList();
        if (same.Count == 0) return -1;
        var next = same.FindIndex(i => i > last);
        return next >= 0 ? same[next] : same[0];
    }
}
