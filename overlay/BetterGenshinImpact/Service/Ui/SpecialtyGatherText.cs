using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace BetterGenshinImpact.Service.Ui;

/// <summary>한국어판: 홈의 특산물 채집 작업 줄에 고른 재료를 표시한다.</summary>
public static class SpecialtyGatherText
{
    /// <summary>한국어판: 긴 선택 목록은 처음 세 이름과 나머지 개수로 줄인다.</summary>
    public static string Summary(IDictionary<string, object?>? settings)
    {
        var materials = (settings ?? new Dictionary<string, object?>())
            .Where(pair => pair.Key.StartsWith("materials_", StringComparison.Ordinal))
            .SelectMany(pair => pair.Value is IEnumerable list and not string ? list.OfType<string>() : [])
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToArray();
        if (materials.Length == 0) return "채집할 재료를 골라 주세요";

        var text = string.Join(", ", materials.Take(3));
        return materials.Length > 3 ? $"{text} 외 {materials.Length - 3}종" : text;
    }
}
