using System;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Service.ExternalAccess.Logging;
using Serilog.Events;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>한국어판: 원본이 외부 프로그램에 로그를 전하는 통로에서 스크립트의 진행 상황을 읽어 홈에 알린다.</summary>
public static class RunProgressListener
{
    private const string ScriptLog = "BetterGenshinImpact.Core.Script.Dependence.Log";

    /// <summary>프로그램이 끝날 때까지 듣는다. 한 번만 부른다.</summary>
    public static void Start(ExternalLogHub hub)
    {
        var subscription = hub.Subscribe(LogEventLevel.Information);
        _ = Task.Run(async () =>
        {
            await foreach (var entry in subscription.ReadAllAsync(CancellationToken.None))
            {
                if (entry.Source == ScriptLog && RunProgress.Parse(entry.Message) is { } progress)
                {
                    HomeRunTracker.Instance.ReportProgress(progress);
                }
            }
        });
    }
}
