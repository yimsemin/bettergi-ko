using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Model;
using BetterGenshinImpact.GameTask.AutoPathing.Handler;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>한국어판: 편지나 끼운 그룹 때문에 JS 엔진을 다시 만들어도 같은 채집 작업의 진행을 이어 간다.</summary>
public sealed class SpecialtyGatherRun
{
    // 한국어판: 함께 실행되는 다른 작업이나 다음 채집 항목과 기록을 공유하지 않는다.
    internal static readonly AsyncLocal<SpecialtyGatherRun?> Current = new();
    private readonly HashSet<string> _completed = new(StringComparer.Ordinal);

    /// <summary>한국어판: 길찾기를 실행한 시간만 분으로 누적한다.</summary>
    public double ElapsedMinutes { get; set; }

    /// <summary>한국어판: 재생성 기록 무시를 켜도 같은 작업에서 끝낸 경로는 건너뛴다.</summary>
    public bool HasCompleted(string path) => _completed.Contains(path);

    /// <summary>한국어판: 길찾기가 성공을 반환한 경로를 기억한다.</summary>
    public void Complete(string path) => _completed.Add(path);

    /// <summary>한국어판: 경로가 요구하는 버전을 원본 길찾기와 같은 방식으로 비교한다.</summary>
    public bool RequiresNewVersion(string version) => Global.IsNewVersion(version);

    /// <summary>한국어판: 원본 채집기가 지원하는 캐릭터를 현재 파티에서 찾는다.</summary>
    public bool Supports(string action, string party)
    {
        var avatars = party.Split('\n');
        return action switch
        {
            "nahida_collect" => avatars.Contains("纳西妲"),
            "linnea_mining" => avatars.Contains("莉奈娅"),
            "mining" => avatars.Any(name => MiningHandler.AvatarNames.Contains(name)),
            "hydro_collect" => HasElement(ElementalType.Hydro),
            "electro_collect" => HasElement(ElementalType.Electro),
            "anemo_collect" => HasElement(ElementalType.Anemo),
            "pyro_collect" => HasElement(ElementalType.Pyro),
            _ => false,
        };

        bool HasElement(ElementalType element) =>
            avatars.Any(name => ElementalCollectAvatarConfigs.Get(name, element) != null);
    }
}
