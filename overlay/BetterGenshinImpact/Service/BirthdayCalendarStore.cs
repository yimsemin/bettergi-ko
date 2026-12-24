using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.Infrastructure.Network;
using BetterGenshinImpact.Service.Instance;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service;

/// <summary>
/// 한국어판: 캐릭터 생일 목록을 일주일에 한 번 받아 User 폴더에 둔다. 받지 못하면 있던 목록을 쓴다.
/// 받는 일은 본창만 하고, 분리 데스크톱의 BetterGI는 저장된 파일을 읽는다.
/// </summary>
public static class BirthdayCalendarStore
{
    // 사이트의 캐시가 최대 16일 된 목록을 주기도 해서 날짜를 붙여 지금 목록을 받는다.
    private static string Url => $"https://gi.yatta.moe/api/v2/kr/avatar?d={DateTime.Now:yyyyMMdd}";
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);

    private static string FilePath => Global.Absolute(@"User\korean-birthdays.json");

    private static BirthdayCalendar? _calendar;
    private static DateTime _read;
    private static DateTime _tried;

    /// <summary>지금 가진 목록. 받은 지 일주일이 지났으면 뒤에서 새로 받기 시작한다. 화면 스레드에서만 부른다.</summary>
    public static BirthdayCalendar? Get()
    {
        Read();
        var now = DateTime.Now;
        if (_calendar?.NeedsRefresh(now) != false && (now - _tried).Duration() > RetryAfter
            && InstanceBootstrap.Current.Context.IsRoot)
        {
            _tried = now;
            _ = Task.Run(Download);
        }

        return _calendar;
    }

    private static void Read()
    {
        try
        {
            var written = File.GetLastWriteTimeUtc(FilePath); // 파일이 없으면 1601년
            if (written == _read) return;
            _calendar = File.Exists(FilePath) ? JsonConvert.DeserializeObject<BirthdayCalendar>(File.ReadAllText(FilePath)) : null;
            if (_calendar?.Characters == null) _calendar = null;
            _read = written;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 쓰는 중이면 다음에 다시 읽는다.
        }
        catch (JsonException)
        {
            _calendar = null; // 새로 받으면 덮어쓴다.
        }
    }

    private static async Task Download()
    {
        try
        {
            using var client = App.GetService<IHttpClientFactory>()!.CreateClient(HttpClientNames.Default);
            var calendar = BirthdayCalendar.Parse(await client.GetStringAsync(Url), DateTime.Now);
            var temporary = FilePath + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonConvert.SerializeObject(calendar));
            File.Move(temporary, FilePath, true);
        }
        catch (Exception e)
        {
            App.GetLogger<BirthdayCalendar>().LogDebug(e, "생일 목록을 받지 못했습니다");
        }
    }
}
