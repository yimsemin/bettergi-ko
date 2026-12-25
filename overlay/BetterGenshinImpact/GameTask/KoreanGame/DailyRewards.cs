using System;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Plugins;
using BetterGenshinImpact.Core.Script;
using BetterGenshinImpact.GameTask.AutoTrackPath;
using BetterGenshinImpact.GameTask.Common.Job;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.GameTask.SoloTask;
using Microsoft.Extensions.Logging;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: '매일 하는 일' 스크립트가 dailyRewards 로 부른다. genshin 으로 부르면 버려지는 원본의 결과를 한국어로 돌려준다.
/// 실패하면 한국어 이유로 예외를 던진다.
/// </summary>
public class DailyRewards(GameRuntime runtime, AllConfig config, CancellationToken ct)
{
    // 원본은 포롱이에게 걸어가는 동안 제한 시간이 없다. 찾는 데만 2분 가까이 걸릴 수 있다.
    private static readonly TimeSpan PotLimit = TimeSpan.FromMinutes(5);

    private readonly ILogger<DailyRewards> _logger = App.GetLogger<DailyRewards>();

    public async Task<string> ClaimEncounterPoints()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        return Read(await new ClaimEncounterPointsRewardsTask(runtime, config).RunAsync(NoParam.Instance, ct),
            "모험 지침서의 의뢰 화면을 찾지 못함");
    }

    public async Task<string> ClaimBattlePass()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        return Read(await new ClaimBattlePassRewardsTask(runtime, config).RunAsync(NoParam.Instance, ct), "기행 화면을 처리하지 못함");
    }

    public async Task<string> ClaimMail()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        return Read(await new ClaimMailRewardsTask(runtime).RunAsync(NoParam.Instance, ct), "우편 화면을 처리하지 못함");
    }

    /// <param name="country">원본이 쓰는 나라 이름</param>
    /// <param name="count">만들 개수. 레진과 농축 레진의 빈자리에 맞춰 줄인다.</param>
    public async Task<string> CraftCondensedResin(string country, int count)
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        var result = await new GoToCraftingBenchTask(runtime, config)
            .RunAsync(new CraftCondensedResinParam { Country = country, CraftCount = count }, ct);
        if (result.Kind == SoloTaskResultKind.Failed) throw Failure(result.Message, "합성대에서 농축 레진을 만들지 못함");
        return DailyRewardText.Crafted(result.Data?.CraftedCount);
    }

    public async Task<string> ClaimSereniteaPot()
    {
        using var scriptOperation = ScriptHostOperations.Enter();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(PotLimit);
        try
        {
            return Read(await new GoToSereniteaPotTask(runtime, config)
                .RunAsync(SereniteaPotParam.FromSelectedOneDragonConfig(config), limit.Token), "주전자에 들어가지 못했거나 포롱이를 찾지 못함");
        }
        catch (Exception e) when (limit.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            _logger.LogDebug(e, "주전자 제한 시간 초과");
            await LeavePot();
            throw new TimeoutException($"{PotLimit.TotalMinutes:0}분 안에 끝나지 않아 그만둠. 포롱이에게 가는 길이 막혔을 수 있음");
        }
    }

    // 다음 작업이 주전자 안에서 시작하지 않게 한다. 실패해도 다음 단계는 해 본다.
    private async Task LeavePot()
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            await new ReturnMainUiTask(runtime).Start(limit.Token);
            await Pluggable.Get<ITpTaskFactory>().Create(runtime, config, limit.Token).TpToStatueOfTheSeven();
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("주전자에서 나오지 못했습니다: {Reason}", e.Message);
        }
    }

    private string Read(SoloTaskResult<NoData> result, string failure)
    {
        if (result.Kind == SoloTaskResultKind.Failed) throw Failure(result.Message, failure);
        if (DailyRewardText.IsMissed(result.Message)) throw Failure(result.Message, "받기 단추를 찾지 못함");
        return DailyRewardText.Result(result.Message);
    }

    private InvalidOperationException Failure(string original, string reason)
    {
        _logger.LogDebug("원본이 알린 이유: {Reason}", original);
        return new InvalidOperationException(reason);
    }
}
