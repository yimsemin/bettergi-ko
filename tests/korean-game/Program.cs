// 한국어판: 실행 명령 dotnet run --project tests/korean-game
// 한국어판: 화면 판정 규칙과 정한 시각에 멈추는 순서 검사. 입력은 만든 예시이며 게임에서 읽은 값이 아니다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.Service.Ui;
using Rules = BetterGenshinImpact.GameTask.KoreanGame.KoreanScreenRules;

var failed = 0;
void Check(string name, bool ok)
{
    if (ok) return;
    failed++;
    Console.WriteLine($"실패: {name}");
}

static ScreenText At(string text, double x, double y) => new(text, x - 50, y - 15, 100, 30);
static ScreenText[] Screen(params ScreenText[] texts) => texts;

// 파이몬 메뉴
Check("중국어 메뉴", Rules.IsPaimonMenu(Screen(At("背包", 300, 400), At("角色", 420, 400), At("图鉴", 540, 400))));
Check("한국어 메뉴(공백 포함)", Rules.IsPaimonMenu(Screen(At("가방", 300, 400), At("캐릭터", 420, 400), At("파티 편성", 540, 400))));
Check("임무 추적만 보이는 주 화면", !Rules.IsPaimonMenu(Screen(At("任务", 100, 300), At("地图", 100, 100))));

// 설정 화면
var zhSettings = Screen(At("设置", 150, 40), At("控制", 200, 200), At("语言", 200, 500));
var koSettings = Screen(At("설정", 150, 40), At("조작", 200, 200), At("언어", 200, 500));
Check("중국어 설정 화면", Rules.FindLanguageTab(zhSettings) is { } zh && Rules.UiLanguageOf(zh) == Rules.Chinese);
Check("한국어 설정 화면", Rules.FindLanguageTab(koSettings) is { } ko && Rules.UiLanguageOf(ko) == Rules.Korean);
Check("언어 탭 글자만 있으면 설정 화면이 아니다", Rules.FindLanguageTab(Screen(At("语言", 200, 500))) == null);
Check("오른쪽의 '语言'은 탭이 아니다", Rules.FindLanguageTab(Screen(At("设置", 150, 40), At("语言", 1500, 500))) == null);

// 언어 선택 칸과 목록. 한국어 화면은 음성 언어도 '한국어'로 보일 수 있다.
var closed = Screen(At("한국어", 1630, 210), At("한국어", 1630, 310));
Check("선택 칸은 위쪽", Rules.FindCurrentLanguage(closed) is { } c && c.Item.CenterY == 210 && c.Name == Rules.Korean);
Check("닫힌 목록", !Rules.IsLanguageListOpen(closed));
var selectBox = At("한국어", 1630, 210);
Check("닫힌 목록에서는 고르지 않는다", Rules.FindListItem(closed, Rules.Korean, selectBox) == null);

var open = Screen(selectBox, At("简体中文", 1630, 260), At("繁體中文", 1630, 310), At("English", 1630, 360),
    At("한국어", 1630, 410), At("日本語", 1630, 460));
Check("펼친 목록", Rules.IsLanguageListOpen(open));
Check("간체 중국어 항목", Rules.FindListItem(open, Rules.Chinese, selectBox)?.CenterY == 260);
Check("선택 칸이 아닌 목록의 한국어", Rules.FindListItem(open, Rules.Korean, selectBox)?.CenterY == 410);
Check("번체는 간체가 아니다", Rules.FindListItem(open.Where(t => t.Text != "简体中文").ToArray(), Rules.Chinese, selectBox) == null);
Check("왼쪽 글자는 언어 항목이 아니다", Rules.FindCurrentLanguage(Screen(At("English", 200, 200))) == null);

// 로그인 화면
foreach (var text in new[] { "게임 시작", "클릭하여 게임 시작", "화면을 터치하면 시작합니다", "클릭하여 접속", "화면을 클릭해 주세요", "PRESS TO START" })
    Check($"시작 안내: {text}", Rules.IsKoreanEnterPrompt(text));
foreach (var text in new[] { "게임 종료", "데이터를 불러오는 중", "업데이트 확인 중", "클릭하여 다운로드 시작", "点击进入", "" })
    Check($"시작 안내 아님: {text}", !Rules.IsKoreanEnterPrompt(text));
Check("팝업 단추", Rules.IsKoreanEnterButton("게임 시작"));
Check("다른 팝업 단추", !Rules.IsKoreanEnterButton("게임 종료"));

// 파티 이름 판정. 읽은 값은 2026-12-18 게임 화면 확인에서 실제로 나온 잡음 형태를 따른 것이다.
static bool Party(string target, params string[] read) =>
    BetterGenshinImpact.GameTask.KoreanGame.PartyNameMatcher.Matches(
        BetterGenshinImpact.GameTask.KoreanGame.PartyNameMatcher.Normalize(target), read);
Check("이름 그대로", Party("얼음여", "얼음여"));
Check("공백·기호 잡음", Party("탐사", "탐사 ≤") && Party("마비카", "마비카 √") && Party("탐사", " 탐사 © "));
Check("자모 한 글자 잡음", Party("네페르", "네페르 ㄷ"));
Check("숫자만 다른 이름은 다르다", !Party("파티1", "파티2") && !Party("파티1", "파티12"));
Check("접두사만 같은 이름은 다르다", !Party("탐사", "탐사팀") && !Party("폐지런", "폐지"));
Check("다른 모델의 읽은 글자 중 하나만 맞아도 된다", Party("호감도", "立", "호감도"));
Check("빈 이름은 맞지 않는다", !Party("", "얼음여") && !Party("  ", ""));
Check("영문·한자 이름", Party("Farm", "Farm") && Party("锄地", "锄地"));

// 생일 편지: 다음에 멈출 때
static DateTime T(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0);
static DateTime Due(DateTime now, DateTime? handled = null) => BirthdayMailTime.NextStart(now, handled);
Check("전날 저녁에 시작하면 다음 날 0:50", Due(T(23, 20, 0)) == T(24, 0, 50));
Check("0:49에 시작하면 오늘 0:50", Due(T(24, 0, 49)) == T(24, 0, 50));
Check("1:05에 시작하면 지난 0:50을 바로 처리", Due(T(24, 1, 5)) == T(24, 0, 50));
Check("1:09까지는 바로, 1:10부터는 다음 날", Due(T(24, 1, 9)) == T(24, 0, 50) && Due(T(24, 1, 10)) == T(25, 0, 50));
Check("이미 처리했으면 되풀이하지 않는다", Due(T(24, 1, 5), T(24, 0, 50)) == T(25, 0, 50));
Check("다음 날에는 다시 처리한다", Due(T(25, 0, 55), T(24, 0, 50)) == T(25, 0, 50));

// '이번만 건너뛰기'
static DateTime SkipDue(DateTime now, DateTime? handled = null) => BirthdayMailTime.NextStart(now, handled, new DateTime(2026, 12, 24));
Check("건너뛴 날은 그다음 날로 넘긴다", SkipDue(T(23, 20, 0)) == T(25, 0, 50) && SkipDue(T(24, 0, 50)) == T(25, 0, 50));
Check("건너뛴 날이 지나면 저절로 멈춘다", SkipDue(T(24, 1, 10)) == T(25, 0, 50) && SkipDue(T(25, 0, 55)) == T(25, 0, 50));
Check("건너뛰지 않으면 그대로다", BirthdayMailTime.NextStart(T(23, 20, 0), null, null) == T(24, 0, 50));

// 생일 목록과 홈에 보일 문구
static long Unix(DateTime time) => new DateTimeOffset(time).ToUnixTimeSeconds();
static string Avatars(params string[] items) => "{\"data\":{\"items\":{" + string.Join(",",
    items.Concat(Enumerable.Repeat("{\"name\":\"나무\",\"birthday\":[6,1]}", 100)).Select((item, i) => $"\"{i}\":{item}")) + "}}}";
var calendar = BirthdayCalendar.Parse(Avatars(
    "{\"name\":\"여행자\",\"birthday\":[0,0]}",
    "{\"name\":\"모름\"}",
    "{\"name\":\"가\",\"birthday\":[12,24],\"release\":1601251200}",
    "{\"name\":\"나\",\"birthday\":[12,29],\"release\":null}",
    "{\"name\":\"나\",\"birthday\":[12,29]}",
    "{\"name\":\"다\",\"birthday\":[12,29]}",
    "{\"name\":\"윤\",\"birthday\":[2,29]}",
    $"{{\"name\":\"아직\",\"birthday\":[12,26],\"release\":{Unix(new DateTime(2027, 3, 1))}}}"), T(23, 20, 0));
string Notice(DateTime now, bool skipped = false) => BirthdayNotice.Create(calendar, now, skipped) is var n ? $"{n.Text}|{n.Button}" : "";
Check("생일 전날 저녁", Notice(T(23, 20, 0)) == "오늘 밤 생일: 가|");
Check("기다리는 중에는 그날 생일", Notice(T(24, 1, 5)) == "오늘 밤 생일: 가|");
Check("지나면 다음 생일과 건너뛰기", Notice(T(24, 1, 10)) == "오늘 밤 생일 없음 · 다음: 12월 29일 나, 다|이번만 건너뛰기");
Check("출시 전 캐릭터는 보이지 않는다", Notice(T(25, 20, 0)).Contains("다음: 12월 29일"));
Check("일주일이 지나면 새로 받는다", !calendar.NeedsRefresh(T(29, 23, 0)) && calendar.NeedsRefresh(T(30, 0, 0)));
Check("제때 받지 못한 목록은 받은 날을 보인다", !Notice(T(30, 20, 0)).Contains("받은 목록")
                                        && Notice(T(31, 20, 0)).Contains("(12월 23일에 받은 목록)"));
Check("건너뛰면 되돌리기", Notice(T(24, 20, 0), true) == "오늘 밤은 멈추지 않습니다|되돌리기");
Check("건너뛴 날에 생일이 있으면 알린다", Notice(T(23, 20, 0), true) == "오늘 밤 생일: 가 · 멈추지 않습니다|되돌리기");
Check("6주가 지난 목록은 쓰지 않는다", Notice(T(23, 20, 0).AddDays(42)).StartsWith("오늘 밤 생일 없음")
                                && Notice(T(23, 20, 0).AddDays(43)) == "생일을 확인하지 못했습니다|");
Check("목록이 없으면 건너뛰기를 권하지 않는다", BirthdayNotice.Create(null, T(23, 20, 0), false) == new BirthdayNotice("생일을 확인하지 못했습니다", ""));
var player = new CharacterBirthday("플레이어", 12, 26, null);
Check("플레이어 생일도 알리고 건너뛰기를 권하지 않는다", BirthdayNotice.Create(calendar, T(25, 20, 0), false, player) == new BirthdayNotice("오늘 밤 생일: 플레이어", "")
    && BirthdayNotice.Create(calendar, T(24, 20, 0), false, player).Text == "오늘 밤 생일 없음 · 다음: 12월 26일 플레이어");
Check("목록이 없어도 플레이어 생일은 안다", BirthdayNotice.Create(null, T(25, 20, 0), false, player).Text == "오늘 밤 생일: 플레이어"
    && BirthdayNotice.Create(null, T(23, 20, 0), false, player) == new BirthdayNotice("생일을 확인하지 못했습니다", "")
    && BirthdayNotice.Create(null, T(23, 20, 0), true, player).Button == "되돌리기");
Check("해를 넘겨 다음 생일을 찾는다", calendar.NextAfter(new DateTime(2026, 12, 30))?.Date == new DateTime(2027, 2, 28));
Check("윤년에는 2월 29일만", calendar.NamesOn(new DateTime(2028, 2, 29)).Count == 1 && calendar.NamesOn(new DateTime(2028, 2, 28)).Count == 0);
static bool Rejects(string json)
{
    try { BirthdayCalendar.Parse(json, T(23, 20, 0)); return false; }
    catch (FormatException) { return true; }
}
Check("형식이 바뀐 목록은 받지 않는다", Rejects("<html>") && Rejects("[]") && Rejects("{\"data\":{\"items\":{}}}") && Rejects("{\"data\":null}"));

// 정한 시각에 멈추기: 실행 순서. 시계는 시험이 직접 움직인다.
async Task<string> Run(DateTime start, Func<Action<DateTime>, CancellationToken, int, Task> item, bool canStop = true,
    Func<bool>? paused = null, Action? onStuck = null, Func<Task>? interrupt = null, CancellationToken ct = default)
{
    var steps = new List<string>();
    long ticks = start.Ticks;
    DateTime? handled = null;
    var runs = 0;
    DateTime Clock() => new(Interlocked.Read(ref ticks));
    try
    {
        await ScheduledInterrupt.RunAsync(
            async token =>
            {
                lock (steps) steps.Add("작업");
                await item(now => Interlocked.Exchange(ref ticks, now.Ticks), token, ++runs);
                lock (steps) steps.Add("끝");
            },
            async stopped =>
            {
                lock (steps) steps.Add(stopped ? "멈추고 그룹" : "그룹");
                if (interrupt != null) await interrupt();
            },
            () => Due(Clock(), handled), due => handled = due, canStop, paused ?? (() => false),
            onStuck ?? (() => { }), ct, Clock, TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(50))
            .WaitAsync(TimeSpan.FromSeconds(10));
    }
    catch (Exception e)
    {
        lock (steps) steps.Add(e is OperationCanceledException ? "취소" : e.GetType().Name + ":" + e.Message);
    }

    return string.Join(" ", steps);
}

async Task Expect(string name, string expected, Task<string> run)
{
    var actual = await run;
    Check($"{name} (기대 {expected} / 실제 {actual})", actual == expected);
}

static Task Forever(CancellationToken token) => Task.Delay(Timeout.Infinite, token);
Task UntilDue(Action<DateTime> set, CancellationToken token, int run)
{
    if (run > 1) return Task.CompletedTask;
    set(T(24, 0, 50));
    return Forever(token);
}

await Expect("시각 전에 끝난 작업", "작업 끝", Run(T(23, 20, 0), (_, _, _) => Task.CompletedTask));
await Expect("멈추고 그룹을 실행한 뒤 다시 시작", "작업 멈추고 그룹 작업 끝", Run(T(23, 20, 0), UntilDue));
await Expect("늦게 시작하면 그룹부터", "그룹 작업 끝", Run(T(24, 1, 5), (_, _, _) => Task.CompletedTask));
await Expect("이틀 이어지면 날마다", "작업 멈추고 그룹 작업 멈추고 그룹 작업 끝", Run(T(23, 20, 0), (set, token, run) =>
{
    if (run > 2) return Task.CompletedTask;
    set(T(23 + run, 0, 50));
    return Forever(token);
}));
await Expect("멈추면서 다른 오류를 내도 다시 시작", "작업 멈추고 그룹 작업 끝", Run(T(23, 20, 0), async (set, token, run) =>
{
    try { await UntilDue(set, token, run); }
    catch (OperationCanceledException) { throw new InvalidOperationException("정리 오류"); }
}));
await Expect("작업 자체의 오류는 그대로 전한다", "작업 InvalidOperationException:작업 오류",
    Run(T(23, 20, 0), (_, _, _) => throw new InvalidOperationException("작업 오류")));
await Expect("멈추지 않는 항목은 마친다", "작업 끝", Run(T(23, 20, 0), async (set, token, _) =>
{
    set(T(24, 0, 51));
    await Task.Delay(50, token);
}, canStop: false));
await Expect("그룹이 실패하면 다시 시작하지 않는다", "작업 멈추고 그룹 InvalidOperationException:그룹 오류",
    Run(T(23, 20, 0), UntilDue, interrupt: () => throw new InvalidOperationException("그룹 오류")));

using (var user = new CancellationTokenSource(50))
{
    await Expect("사용자가 정지하면 그룹을 실행하지 않는다", "작업 취소",
        Run(T(23, 20, 0), (_, token, _) => Forever(token), ct: user.Token));
}

using (var user = new CancellationTokenSource())
{
    await Expect("그룹을 실행하다 정지하면 다시 시작하지 않는다", "작업 멈추고 그룹 취소", Run(T(23, 20, 0), UntilDue, interrupt: () =>
    {
        user.Cancel();
        return Task.CompletedTask;
    }, ct: user.Token));
}

var pausedUntil = DateTime.MaxValue;
var askedWhilePaused = false;
var pausedNow = true;
await Expect("일시정지 중에는 미루고 재개하면 실행", "작업 멈추고 그룹 작업 끝", Run(T(23, 20, 0), UntilDue, paused: () =>
{
    if (!askedWhilePaused) pausedUntil = DateTime.Now.AddMilliseconds(50);
    askedWhilePaused = true;
    return DateTime.Now < pausedUntil;
}));
Check("일시정지를 확인했다", askedWhilePaused);
await Expect("1시 10분을 넘겨 재개하면 멈추지 않는다", "작업 끝", Run(T(23, 20, 0), async (set, token, _) =>
{
    set(T(24, 0, 55));
    await Task.Delay(50, token);
    set(T(24, 1, 30));
    pausedNow = false;
    await Task.Delay(50, token);
}, paused: () => pausedNow));

var stuck = false;
await Expect("멈추지 않는 작업은 알리고 기다린다", "작업 끝 멈추고 그룹 작업 끝", Run(T(23, 20, 0), async (set, _, run) =>
{
    if (run > 1) return;
    set(T(24, 0, 50));
    await Task.Delay(300);
}, onStuck: () => stuck = true));
Check("멈추지 않는다고 알렸다", stuck);

// 본창에 보이는 분리 데스크톱의 실행 상태
var childNow = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
var child = new ChildRunStatus(HomeRunPhase.Running, "가 실행 중", "나 · 작업 3/5", 0.4, childNow.AddMinutes(-84), childNow);
ChildRunView? Seen(ChildRunStatus? status, int seconds, int closed = -60) => ChildRunView.Create(status,
    childNow.AddSeconds(seconds), childNow.AddSeconds(closed), time => $"{(int)time.TotalMinutes}분 {time.Seconds}초");
Check("진행 상황과 걸린 시간", Seen(child, 0) == new ChildRunView(HomeRunPhase.Running, "분리 데스크톱: 가 실행 중", "나 · 작업 3/5 · 84분 0초", 0.4));
Check("새로 알리기 전에도 시간이 간다", Seen(child, 3)?.Text == "나 · 작업 3/5 · 84분 3초");
Check("한동안 알리지 않으면 끊긴 것으로 본다", Seen(child, 30) is { IsActive: true }
    && Seen(child, 31) is { IsActive: false, Phase: HomeRunPhase.Failed, Title: "분리 데스크톱: 연결이 끊겼습니다" });
Check("끊겼다는 알림도 닫을 수 있다", Seen(child, 40, closed: 35) == null);
Check("본창을 나중에 켜도 실행 중이면 보인다", Seen(child, 1, closed: 1) is { IsActive: true });
var childEnded = child with { Phase = HomeRunPhase.Finished, Title = "가 완료", Text = "걸린 시간 1시간 24분" };
Check("끝난 결과는 닫을 때까지 그대로 보인다", Seen(childEnded, 9999) is { IsActive: false, Text: "걸린 시간 1시간 24분" });
Check("닫은 결과와 본창을 켜기 전의 결과는 보이지 않는다", Seen(childEnded, 5, closed: 0) == null);
Check("실행한 것이 없으면 보이지 않는다", Seen(null, 0) == null && Seen(child with { Phase = HomeRunPhase.Idle }, 0) == null);
Check("바뀌면 바로, 아니면 몇 초마다 알린다", child.ShouldReplace(null)
    && !(child with { Updated = childNow.AddSeconds(4) }).ShouldReplace(child)
    && (child with { Updated = childNow.AddSeconds(5) }).ShouldReplace(child)
    && (child with { Text = "다" }).ShouldReplace(child)
    && (childEnded with { Updated = childNow.AddSeconds(5) }).ShouldReplace(childEnded)
    && (child with { Index = 3 }).ShouldReplace(child) && (child with { Queue = ["가"] }).ShouldReplace(child));
var childAlive = (childEnded with { Updated = childNow.AddHours(1), Changed = childNow.AddHours(1) }).Following(childEnded);
Check("끝난 뒤 계속 알려도 닫은 결과는 다시 나타나지 않는다", Seen(childAlive, 3600, closed: 5) == null
    && Seen(childAlive, 3600, closed: -5) is { Phase: HomeRunPhase.Finished });
Check("새 결과는 닫은 뒤에도 보인다", Seen((childEnded with { Text = "새 결과", Updated = childNow.AddMinutes(2), Changed = childNow.AddMinutes(2) })
    .Following(childEnded), 120, closed: 5) is { Text: "새 결과" });
Check("켜져 있을 때만 일을 시킨다", childAlive.IsConnected(childNow.AddHours(1)) && !childEnded.IsConnected(childNow.AddSeconds(31)));
var order = ChildRunCommand.Create(ChildRunAction.Stop, childNow);
Check("오래된 일은 하지 않는다", !order.IsExpired(childNow.AddSeconds(10)) && order.IsExpired(childNow.AddSeconds(11)));

// 보상 받기 작업의 결과와 홈에 보일 설정
Check("길드 처음 값", DailyRewardText.Summary("GuildRewards", null) == "폰타인 길드");
Check("길드 나라", DailyRewardText.Summary("GuildRewards", new Dictionary<string, object?> { ["country"] = "수메르" }) == "수메르 길드");
Check("합성은 길 있는 나라에서", DailyRewardText.Summary("CraftResin", new Dictionary<string, object?> { ["country"] = "수메르", ["craftCount"] = "5" }) == "폰타인에서 5개");
Check("설정 없는 작업", DailyRewardText.Summary("BattlePass", null) == "");
Check("만들 것이 없으면 실패가 아니다", DailyRewardText.Crafted(0).Contains("만들지 않음") && DailyRewardText.Crafted(2) == "2개" && DailyRewardText.Crafted(null) == "");
Check("원본의 결과", DailyRewardText.Result("没有邮件奖励。") == "받을 것 없음" && DailyRewardText.Result("?") == "" && DailyRewardText.IsMissed("已打开邮件页，但未找到全部领取按钮。"));

// 스크립트가 로그에 남긴 진행 상황. 앞의 둘은 실제 로그의 형식이다.
Check("필드 토벌의 남은 시간", RunProgress.Parse("当前进度：第 1 组第 7/40 个  H003至冬曙光车站.json已完成，该组预计剩余: 0 时 37 分 55 秒")
    == new RunProgress(7, 40, new TimeSpan(0, 37, 55)));
Check("폐지런의 경로 수", RunProgress.Parse("当前进度：429须弥-花海锋刃林泽3.json为assets/ArtifactsPath/普通98点2号线/执行第12/33个") == new RunProgress(12, 33, null));
Check("남은 시간을 못 구하면 경로 수만", RunProgress.Parse("当前进度：第 1 组第 1/40 个  가.json已完成，该组预计剩余: NaN 时 NaN 分 NaN 秒") == new RunProgress(1, 40, null)
    && RunProgress.Parse("当前进度：第 1 组第 1/40 个  가.json已完成，该组预计剩余: Infinity 时 0 分 0 秒") == new RunProgress(1, 40, null));
Check("다른 로그와 한 개짜리 묶음은 무시", RunProgress.Parse("开始处理第 1 组第 7/40 个가.json") == null
    && RunProgress.Parse("当前进度：가.json为나第1/1个") == null && RunProgress.Parse("当前进度：120/480个") == null);
var seven = new RunProgress(7, 40, new TimeSpan(0, 37, 55));
Check("진행 상황 문구", seven.ToText(T(25, 13, 0), T(25, 13, 38), false) == "경로 7/40 · 이 작업 약 38분 남음(13:38쯤)"
    && seven.ToText(T(25, 13, 0), T(25, 14, 5), true) == "경로 7/40 · 이 작업 약 1시간 5분 남음"
    && seven.ToText(T(25, 13, 0), T(25, 12, 50), false) == "경로 7/40 · 이 작업 곧 끝남"
    && seven.ToText(T(25, 13, 0), null, false) == "경로 7/40");

// 홈의 실행 상태
var clock = new DateTime(2026, 1, 1, 12, 0, 0);
var home = new HomeRunTracker(() => clock);
home.Begin(["가"]);
home.ItemStarted("가", 0);
home.ConnectionLost();
home.Complete(cancelled: true, error: null);
Check("게임 연결이 끊기면 실패다", home.Current.Phase == HomeRunPhase.Failed);
home.Begin(["가", "나"]);
Check("홈에서 시작하면 연결 중", home.Current is { Phase: HomeRunPhase.Connecting, Group: "가" });
home.Observe(busy: false, paused: false);
Check("연결 전에는 엔진이 비어 있어도 끝난 것으로 보지 않는다", home.Current.IsActive);
home.ItemStarted("가", 2);
clock = clock.AddMinutes(3);
home.Observe(busy: true, paused: true);
Check("단축키로 멈춘 것도 일시정지로 보인다", home.Current is { Phase: HomeRunPhase.Paused, Index: 2 });
home.Observe(busy: true, paused: false);
home.ItemFailed("가", 2);
home.ItemStarted("나", 0);
home.Complete(cancelled: false, error: null);
clock = clock.AddMinutes(5);
Check("오류가 난 작업을 남기고 끝난다", home.Current is { Phase: HomeRunPhase.Finished, Group: "나" } ended
    && ended.Failed.SequenceEqual([("가", 2)]) && ended.Elapsed == TimeSpan.FromMinutes(3));
home.Clear();
Check("결과를 닫으면 대기", home.Current is { Phase: HomeRunPhase.Idle, Failed.Count: 0 });

home.Observe(busy: true, paused: false);
home.ItemStarted("다", 0);
Check("다른 화면에서 시작한 실행도 보인다", home.Current is { Phase: HomeRunPhase.Running, Group: "다" });
home.StopRequested();
home.Observe(busy: false, paused: false);
Check("다른 화면에서 시작해 정지한 실행", home.Current.Phase == HomeRunPhase.Stopped);
home.Observe(busy: true, paused: false);
home.Observe(busy: false, paused: false);
Check("그룹이 아닌 작업은 결과를 남기지 않는다", home.Current.Phase == HomeRunPhase.Idle);

home.Begin(["가"]);
home.ItemStarted("가", 0);
Check("알리기 전에는 진행 정도가 없다", home.Current is { Progress: "", Fraction: null });
clock = clock.AddMinutes(10);
home.ReportProgress(new RunProgress(1, 4, TimeSpan.FromMinutes(30)));
Check("걸린 시간과 남은 시간으로 진행 정도를 센다", home.Current is { Fraction: 0.25 });
clock = clock.AddMinutes(10);
Check("다시 알리기 전에도 나아간다", home.Current is { Fraction: 0.5 } half && half.Progress.Contains("약 20분 남음("));
home.Observe(busy: true, paused: true);
clock = clock.AddMinutes(60);
Check("일시정지하는 동안에는 그대로다", home.Current is { Fraction: 0.5 } held && held.Progress.EndsWith("약 20분 남음"));
home.Observe(busy: true, paused: false);
clock = clock.AddMinutes(10);
Check("재개하면 멈춘 만큼 늦어진다", home.Current is { Fraction: 0.75 } resumed && resumed.Progress.Contains("약 10분 남음("));
home.SetInterlude("편지");
Check("끼워 넣은 일을 하면 지운다", home.Current is { Progress: "", Fraction: null });
home.SetInterlude(null);
home.ReportProgress(new RunProgress(2, 4, null));
Check("남은 시간을 모르면 경로 수만", home.Current is { Progress: "경로 2/4", Fraction: null });
home.ItemStarted("가", 1);
Check("다음 작업으로 가면 지운다", home.Current is { Progress: "", Fraction: null });
home.GroupStopped("이유");
home.Complete(cancelled: false, error: null);
Check("그룹이 스스로 멈추면 실패와 이유", home.Current is { Phase: HomeRunPhase.Failed, Message: "이유", Index: 1 });
home.Begin(["가"]);
home.ItemStarted("가", 2);
home.ItemStarted("가", 3);
Check("처음 시작한 자리를 남긴다", home.Current is { From: 2, Index: 3 });
home.GroupStopped("파티 없음");
home.StopRequested();
home.Complete(cancelled: true, error: null);
Check("그룹을 멈추려고 정지해도 실패와 이유가 남는다", home.Current is { Phase: HomeRunPhase.Failed, Message: "파티 없음" });
home.Begin(["가"]);
home.ItemStarted("가", 0);
home.StopRequested();
home.Complete(cancelled: true, error: null);
Check("다음 실행에는 앞의 이유가 남지 않는다", home.Current is { Phase: HomeRunPhase.Stopped, Message: "", From: 0 });
home.Begin(["가"]);
home.Complete(cancelled: false, error: null);
Check("한 작업도 시작하지 못하면 완료가 아니다", home.Current.Phase == HomeRunPhase.Failed);

home.Begin(["가"]);
home.ItemStarted("가", 0);
home.SetInterlude("편지");
home.GroupStopped("전환 실패");
home.Complete(cancelled: true, error: null);
Check("끼워 넣은 일에서 멈추면 그 일을 적는다", home.Current is { Phase: HomeRunPhase.Failed, Message: "(편지) 전환 실패" });
home.Begin(["가", "나"]);
home.ItemStarted("가", 0);
home.GroupEntered("나");
home.Complete(cancelled: false, error: "읽지 못함");
Check("다음 그룹을 읽지 못하면 그 그룹의 실패다", home.Current is { Phase: HomeRunPhase.Failed, Group: "나", Index: -1, Message: "읽지 못함" });
Check("편지를 기다리는 시간", BirthdayMailTime.IsWaiting(new DateTime(2026, 1, 1, 0, 50, 0)) && !BirthdayMailTime.IsWaiting(new DateTime(2026, 1, 1, 1, 10, 0))
    && !BirthdayMailTime.IsWaiting(new DateTime(2026, 1, 1, 0, 10, 0)));


Console.WriteLine(failed == 0 ? "검사 통과" : $"검사 실패 {failed}건");
return failed == 0 ? 0 : 1;
