using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace BetterGenshinImpact.Service.I18n;

// 한국어판: 필드 토벌의 대상 칸(제외·우선·목표 몬스터)에서 고를 수 있는 말과 그 말에 걸리는 경로를 모은다.
// 몬스터와 경로는 받아둔 스크립트 폴더에서 읽고, 한국어 표기는 ko.monsters.json에서 찾는다.
// 걸리는 기준은 스크립트(main.js)의 실행 기준을 따른다.
public sealed class MonsterKeywordCatalog
{
    // 한국어판: 스크립트는 중국어 쉼표로만 나눈다.
    public const string Separator = "，";

    private static readonly Regex MonsterList = new("包含以下怪物：(.*?)。");

    private readonly Dictionary<string, string> _names;
    private readonly Dictionary<string, string> _keywords;
    private readonly List<Route> _routes;

    private sealed record Route(string Path, string Description, string[] Monsters, string[] Tags);

    // 한국어판: 고를 수 있는 말. Value는 저장하는 중국어 값이다.
    public sealed record Entry(string Value, string Korean, bool IsMonster);

    // 한국어판: 분류 이름과 몬스터 이름 순서
    public IReadOnlyList<Entry> Entries { get; }

    private MonsterKeywordCatalog(Dictionary<string, string> names, Dictionary<string, string> keywords,
        IReadOnlyList<(string Name, string Type, int MoraRate, string[] Tags)> monsters, List<Route> routes)
    {
        _names = names;
        _keywords = keywords;
        _routes = routes;
        var tags = monsters.SelectMany(monster => monster.Tags).Concat(routes.SelectMany(route => route.Tags)).Distinct();
        var monsterNames = monsters.Select(monster => monster.Name).ToHashSet();
        Entries = tags.Where(tag => !monsterNames.Contains(tag))
            .Select(tag => new Entry(tag, Korean(tag), false))
            .Concat(monsters.Select(monster => new Entry(monster.Name, Korean(monster.Name), true)))
            .ToList();
    }

    public static MonsterKeywordCatalog Load(string scriptDirectory, string tableFile)
    {
        var table = JObject.Parse(File.ReadAllText(tableFile));
        var monsters = JArray.Parse(File.ReadAllText(Path.Combine(scriptDirectory, "assets", "monsterInfo.json")))
            .Select(item => (
                Name: (string)item["name"]!,
                Type: (string?)item["type"] ?? "",
                MoraRate: (int?)item["moraRate"] ?? 1,
                Tags: item["tags"]?.Values<string>().OfType<string>().ToArray() ?? []))
            .ToList();
        var byName = monsters.ToDictionary(monster => monster.Name);

        var routes = new List<Route>();
        var pathing = Path.Combine(scriptDirectory, "pathing");
        foreach (var file in Directory.Exists(pathing)
                     ? Directory.EnumerateFiles(pathing, "*.json", SearchOption.AllDirectories)
                     : [])
        {
            JObject? info;
            try
            {
                info = JObject.Parse(File.ReadAllText(file))["info"] as JObject;
            }
            catch (Exception exception) when (exception is IOException or Newtonsoft.Json.JsonException)
            {
                continue;
            }

            var description = (string?)info?["description"] ?? "";
            var names = MonsterList.Match(description).Groups[1].Value.Split('、')
                .Select(item => item.Split('只'))
                .Where(parts => parts.Length >= 2 && parts[1].Trim().Length > 0)
                .Select(parts => parts[1].Trim())
                .Distinct()
                .ToArray();
            var tags = new HashSet<string>(info?["tags"]?.Values<string>().OfType<string>() ?? []);
            foreach (var name in names)
            {
                if (!byName.TryGetValue(name, out var monster))
                {
                    continue;
                }

                if (monster.MoraRate > 1)
                {
                    tags.Add("高收益");
                    if (monster.Type == "精英")
                    {
                        tags.Add("精英高收益");
                    }
                }

                tags.UnionWith(monster.Tags);
            }

            routes.Add(new Route(Path.GetRelativePath(scriptDirectory, file), description, names, tags.ToArray()));
        }

        return new MonsterKeywordCatalog(ReadMap(table["names"]), ReadMap(table["keywords"]), monsters, routes);
    }

    private static Dictionary<string, string> ReadMap(JToken? token) =>
        token?.ToObject<Dictionary<string, string>>() ?? new Dictionary<string, string>();

    // 한국어판: 한국어 표기. 없으면 중국어를 그대로 돌려준다.
    public string Korean(string value)
    {
        if (_keywords.TryGetValue(value, out var korean) || _names.TryGetValue(value, out korean))
        {
            return korean;
        }

        // 한국어판: 스크립트가 덧붙인 색 구분(猎刀鳐·绿)과 체력 구분(深邃拟覆叶_400)
        var match = Regex.Match(value, "^(.+?)(?:·([绿蓝红黄紫褐])|_(\\d+))$");
        if (match.Success && _names.TryGetValue(match.Groups[1].Value, out var name))
        {
            var suffix = match.Groups[2].Value switch
            {
                "绿" => "초록", "蓝" => "파랑", "红" => "빨강", "黄" => "노랑", "紫" => "보라", "褐" => "갈색",
                _ => match.Groups[3].Value
            };
            return $"{name} ({suffix})";
        }

        return value;
    }

    // 한국어판: 제외·우선 대상은 경로 파일 이름·태그·몬스터 이름, 목표 몬스터는 경로 파일 이름·설명에 들어 있는지로 거른다.
    public int CountRoutes(string value, bool targetMode) => _routes.Count(route => targetMode
        ? $"{route.Path} {route.Description}".Contains(value, StringComparison.Ordinal)
        : route.Path.Contains(value, StringComparison.Ordinal)
          || route.Tags.Any(tag => tag.Contains(value, StringComparison.Ordinal))
          || route.Monsters.Any(monster => monster.Contains(value, StringComparison.Ordinal)));

    // 한국어판: 이 말이 이름에 들어 있어 함께 걸리는 다른 몬스터
    public IReadOnlyList<Entry> AlsoMatched(string value) => Entries
        .Where(entry => entry.IsMonster && entry.Value != value && entry.Value.Contains(value, StringComparison.Ordinal))
        .ToList();

    // 한국어판: 저장된 값을 나눈다. 다른 쉼표로 적은 값도 받아 다시 저장할 때 바로잡는다.
    public static List<string> Split(string? text) => (text ?? "")
        .Split(['，', ',', '、', ';', '；', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct()
        .ToList();

    // 한국어판: 원래 있던 순서를 지키고 새로 고른 것은 뒤에 붙인다.
    public static string Join(IEnumerable<string> previous, IReadOnlyCollection<string> selected) =>
        string.Join(Separator, previous.Where(selected.Contains).Concat(selected).Distinct());

    // 한국어판: 한국어나 중국어로 찾는다. 띄어쓰기와 가운뎃점은 무시한다.
    public static bool Matches(Entry entry, string query)
    {
        static string Simplify(string text) => text.Replace(" ", "").Replace("·", "");
        var needle = Simplify(query);
        return Simplify(entry.Korean).Contains(needle, StringComparison.OrdinalIgnoreCase)
               || Simplify(entry.Value).Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}
