using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Infrastructure.Network;
using BetterGenshinImpact.Service.Instance;
using BetterGenshinImpact.Service.Ui;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BetterGenshinImpact.Service;

/// <summary>
/// 한국어판: 내 저장소의 main 에 새 버전이 있는지 확인하고, 저장소가 있는 PC에서는 업데이트 스크립트를 연다.
/// 빌드한 커밋은 make-package.ps1 이 korean-version.json 에 적는다.
/// </summary>
public partial class KoreanUpdate : ObservableObject
{
    private const string Repository = "yimsemin/bettergi-ko";
    public const string RepositoryUrl = "https://github.com/" + Repository;

    public static KoreanUpdate Instance { get; } = new();

    [ObservableProperty] private string _status = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isAvailable;

    // 업데이트 창이 떠 있는 동안 두 번 실행하지 않는다.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isInstalling;

    /// <summary>단추만으로는 알 수 없을 때 할 일</summary>
    public string Hint => IsInstalling ? "업데이트 창에서 진행 중입니다."
        : !IsAvailable || CanInstall ? ""
        : InstanceBootstrap.Current.Context.IsRoot ? "이 PC에서는 설치할 수 없습니다. 관리자에게 업데이트를 요청하세요."
        : "분리 데스크톱 창을 닫고 바깥 창에서 업데이트하세요.";

    public IReadOnlyList<KeyValuePair<int, string>> Intervals { get; } =
        [new(0, "켤 때마다"), new(1, "하루에 한 번"), new(7, "일주일에 한 번"), new(30, "한 달에 한 번"), new(-1, "확인 안 함")];

    private bool ReadyToInstall => CanInstall && IsAvailable && !IsInstalling;

    private static string StatePath => Global.Absolute(@"User\korean-update.json");

    // 확인 주기(일). User 폴더에 두어 업데이트해도 남는다.
    [ObservableProperty] private int _intervalDays = 7;

    private string _commit = "";
    private bool _checking;
    private bool _checkedSinceStart;
    private DateTime? _lastChecked;
    private DateTime _tried;

    private sealed record State(int IntervalDays, DateTime? LastChecked, string Commit, bool Available);

    // 만든 날짜. 커밋 번호는 문제를 알릴 때만 쓰므로 말풍선에 둔다.
    public string Version { get; private set; } = "알 수 없음";

    public string? Commit => _commit.Length > 0 ? _commit[..Math.Min(7, _commit.Length)] : null;

    // 사용 폴더(dist\BetterGI)가 저장소 안에 있을 때만 여기서 설치할 수 있다.
    private static string Script => Path.GetFullPath(Path.Combine(Global.Absolute("."), @"..\..\scripts\ko-update.ps1"));

    public bool CanInstall => InstanceBootstrap.Current.Context.IsRoot && File.Exists(Script);

    private KoreanUpdate()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Global.Absolute("korean-version.json")));
            _commit = document.RootElement.GetProperty("commit").GetString() ?? "";
            Version = document.RootElement.GetProperty("date").GetString() ?? Version;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                      or System.Collections.Generic.KeyNotFoundException)
        {
            // 컴파일만 한 빌드에는 버전 파일이 없다.
        }

        Load();
    }

    /// <summary>정한 주기가 지났으면 확인한다. 홈이 자주 부르며, 실패하면 한 시간 뒤에 다시 한다.</summary>
    public void CheckIfDue()
    {
        var now = DateTime.Now;
        if (_commit.Length == 0 || _checking || (now - _tried).Duration() < TimeSpan.FromHours(1)
            || !KoreanUpdateRule.IsDue(_lastChecked, IntervalDays, now, _checkedSinceStart)) return;
        _ = CheckAsync();
    }

    partial void OnIntervalDaysChanged(int value) => Save();

    private void Load()
    {
        try
        {
            if (JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath)) is not { } state) return;
            _intervalDays = state.IntervalDays;
            // 업데이트해서 빌드가 바뀌었으면 지난 결과를 버린다.
            if (state.Commit != _commit) return;
            _lastChecked = state.LastChecked;
            IsAvailable = state.Available;
            if (_lastChecked is { } last) Status = $"{Describe()} (확인한 날: {last:yyyy-MM-dd})";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // 처음이거나 읽지 못하면 기본값으로 쓴다.
        }
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(StatePath, JsonSerializer.Serialize(new State(IntervalDays, _lastChecked, _commit, IsAvailable)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 남기지 못하면 다음에 켤 때 다시 확인할 뿐이다.
        }
    }

    private string Describe() => IsAvailable ? "새 버전이 있습니다." : "최신 버전입니다.";

    [RelayCommand]
    public async Task CheckAsync()
    {
        if (_checking) return;
        if (_commit.Length == 0)
        {
            Status = "새 버전을 확인할 수 없습니다.";
            return;
        }

        _checking = true;
        _tried = DateTime.Now;
        Status = "확인하는 중…";
        try
        {
            using var client = App.GetService<IHttpClientFactory>()!.CreateClient(HttpClientNames.Default);
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{Repository}/compare/{_commit}...main");
            request.Headers.UserAgent.ParseAdd("bettergi-ko");
            using var response = await client.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // 저장소에 올리지 않은 커밋으로 만든 빌드
                Status = "새 버전을 확인할 수 없습니다.";
                return;
            }

            response.EnsureSuccessStatusCode();
            IsAvailable = KoreanUpdateRule.Read(await response.Content.ReadAsStringAsync()) == KoreanUpdateState.Available;
            Status = Describe();
            _lastChecked = DateTime.Now;
            _checkedSinceStart = true;
            Save();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            Status = "확인하지 못했습니다. 인터넷 연결을 확인하고 다시 시도하세요.";
        }
        finally
        {
            _checking = false;
        }
    }

    [RelayCommand(CanExecute = nameof(ReadyToInstall))]
    private void Install()
    {
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = true };
        foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Script, "-FromApp" })
            start.ArgumentList.Add(argument);
        try
        {
            if (Process.Start(start) is not { } process) return;
            IsInstalling = true;
            process.EnableRaisingEvents = true;
            process.Exited += (_, _) => Application.Current.Dispatcher.BeginInvoke(() => IsInstalling = false);
        }
        catch (Win32Exception)
        {
            Status = "업데이트 창을 열지 못했습니다.";
        }
    }
}
