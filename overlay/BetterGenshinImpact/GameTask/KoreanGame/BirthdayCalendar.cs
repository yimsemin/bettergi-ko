using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <param name="Released">출시 시각. 모르면 null</param>
public sealed record CharacterBirthday(string Name, int Month, int Day, DateTime? Released);

/// <summary>한국어판: 캐릭터 생일 목록. 화면에 알려 주기만 하고, 멈출 날을 정하는 데는 쓰지 않는다.</summary>
/// <param name="Fetched">받은 날</param>
public sealed record BirthdayCalendar(DateTime Fetched, IReadOnlyList<CharacterBirthday> Characters)
{
    // 이보다 적으면 사이트의 형식이 바뀐 것으로 본다.
    private const int MinCharacters = 100;

    // 새 캐릭터는 원신이 업데이트될 때만 늘어난다. 업데이트한 주 안에는 새 목록을 갖도록 일주일마다 받는다.
    private static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(7);

    // 원신 업데이트 주기. 이보다 오래된 목록에는 새 캐릭터가 빠졌을 수 있다.
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(42);

    public bool IsUsable(DateTime now) => now.Date - Fetched.Date <= MaxAge;

    public bool NeedsRefresh(DateTime now) => (now.Date - Fetched.Date).Duration() >= RefreshAfter;

    /// <summary>gi.yatta.moe 의 캐릭터 목록을 읽는다. 형식이 다르면 FormatException 을 던진다.</summary>
    public static BirthdayCalendar Parse(string json, DateTime now)
    {
        var characters = new List<CharacterBirthday>();
        try
        {
            using var document = JsonDocument.Parse(json);
            foreach (var entry in document.RootElement.GetProperty("data").GetProperty("items").EnumerateObject())
            {
                var item = entry.Value;
                if (!item.TryGetProperty("birthday", out var birthday) || birthday.ValueKind != JsonValueKind.Array
                    || birthday.GetArrayLength() != 2) continue;
                int month = birthday[0].GetInt32(), day = birthday[1].GetInt32();
                // 여행자는 생일이 0월 0일로 적혀 있다.
                if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(2024, month)) continue;
                DateTime? released = item.TryGetProperty("release", out var release) && release.ValueKind == JsonValueKind.Number
                    ? DateTimeOffset.FromUnixTimeSeconds(release.GetInt64()).LocalDateTime
                    : null;
                characters.Add(new CharacterBirthday(item.GetProperty("name").GetString() ?? "", month, day, released));
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or FormatException)
        {
            throw new FormatException("생일 목록의 형식이 다릅니다.", e);
        }

        if (characters.Count < MinCharacters) throw new FormatException($"생일이 {characters.Count}개뿐입니다.");
        return new BirthdayCalendar(now, characters);
    }

    public IReadOnlyList<string> NamesOn(DateTime date) => Characters
        .Where(character => IsBirthday(character, date) && !(character.Released > date.AddDays(1)))
        .Select(character => character.Name).Distinct().ToList();

    /// <summary>date 다음 날부터 1년 안의 가장 가까운 생일</summary>
    public (DateTime Date, IReadOnlyList<string> Names)? NextAfter(DateTime date) => Enumerable.Range(1, 366)
        .Select(days => date.Date.AddDays(days))
        .Select(day => ((DateTime, IReadOnlyList<string>)?)(day, NamesOn(day)))
        .FirstOrDefault(found => found!.Value.Item2.Count > 0);

    // 2월 29일 생일의 편지가 평년에 언제 오는지 몰라 앞뒤 날을 모두 생일로 본다.
    private static bool IsBirthday(CharacterBirthday character, DateTime date)
    {
        if (character is { Month: 2, Day: 29 } && !DateTime.IsLeapYear(date.Year))
        {
            return date is { Month: 2, Day: 28 } or { Month: 3, Day: 1 };
        }

        return character.Month == date.Month && character.Day == date.Day;
    }
}

/// <summary>홈의 생일 편지 줄에 보일 내용</summary>
/// <param name="Button">단추 이름. 없으면 빈 문자열</param>
public sealed record BirthdayNotice(string Text, string Button)
{
    /// <param name="player">사용자가 넣은 플레이어 생일. 넣지 않았으면 null</param>
    public static BirthdayNotice Create(BirthdayCalendar? calendar, DateTime now, bool skipped, CharacterBirthday? player = null)
    {
        const string undo = "되돌리기";
        var night = BirthdayMailTime.NextStart(now, null).Date;
        var known = calendar?.IsUsable(now) == true;
        if (!known) calendar = new BirthdayCalendar(now, []);
        if (player != null) calendar = calendar! with { Characters = [.. calendar.Characters, player] };

        var names = calendar!.NamesOn(night);
        // 건너뛰기로 한 뒤에 받은 새 목록에 생일이 있을 수 있다.
        if (names.Count > 0)
        {
            var today = $"오늘 밤 생일: {string.Join(", ", names)}";
            return skipped ? new($"{today} · 멈추지 않습니다", undo) : new(today, "");
        }

        if (skipped) return new("오늘 밤은 멈추지 않습니다", undo);
        if (!known) return new("생일을 확인하지 못했습니다", "");
        var text = "오늘 밤 생일 없음";
        if (calendar.NextAfter(night) is { } next) text += $" · 다음: {next.Date:M월 d일} {string.Join(", ", next.Names)}";
        // 제때 새로 받지 못한 목록
        if ((now.Date - calendar.Fetched.Date).Days > 7) text += $" ({calendar.Fetched:M월 d일}에 받은 목록)";
        return new(text, "이번만 건너뛰기");
    }
}
