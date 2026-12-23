// 한국어판: 실행 명령 dotnet run --project tests/korean-game
// 한국어판: 화면 판정 규칙과 정한 시각에 멈추는 순서 검사. 입력은 만든 예시이며 게임에서 읽은 값이 아니다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.GameTask.KoreanGame;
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

// 정한 시각에 멈추기: 다음에 멈출 때
static DateTime T(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0);
static DateTime Due(DateTime now, DateTime? handled = null) => ScheduledInterrupt.NextDue(now, new TimeSpan(0, 50, 0), handled);
Check("전날 저녁에 시작하면 다음 날 0:50", Due(T(23, 20, 0)) == T(24, 0, 50));
Check("0:49에 시작하면 오늘 0:50", Due(T(24, 0, 49)) == T(24, 0, 50));
Check("1:05에 시작하면 지난 0:50을 바로 처리", Due(T(24, 1, 5)) == T(24, 0, 50));
Check("1:19까지는 바로, 1:20부터는 다음 날", Due(T(24, 1, 19)) == T(24, 0, 50) && Due(T(24, 1, 20)) == T(25, 0, 50));
Check("이미 처리했으면 되풀이하지 않는다", Due(T(24, 1, 10), T(24, 0, 50)) == T(25, 0, 50));
Check("다음 날에는 다시 처리한다", Due(T(25, 0, 55), T(24, 0, 50)) == T(25, 0, 50));
Check("자정 직전 시각은 자정을 넘겨도 바로 처리", ScheduledInterrupt.NextDue(T(24, 0, 10), new TimeSpan(23, 50, 0), null) == T(23, 23, 50));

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
await Expect("일시정지 중에는 미루고 재개하면 실행", "작업 멈추고 그룹 작업 끝", Run(T(23, 20, 0), UntilDue, paused: () =>
{
    if (!askedWhilePaused) pausedUntil = DateTime.Now.AddMilliseconds(50);
    askedWhilePaused = true;
    return DateTime.Now < pausedUntil;
}));
Check("일시정지를 확인했다", askedWhilePaused);

var stuck = false;
await Expect("멈추지 않는 작업은 알리고 기다린다", "작업 끝 멈추고 그룹 작업 끝", Run(T(23, 20, 0), async (set, _, run) =>
{
    if (run > 1) return;
    set(T(24, 0, 50));
    await Task.Delay(300);
}, onStuck: () => stuck = true));
Check("멈추지 않는다고 알렸다", stuck);

Console.WriteLine(failed == 0 ? "검사 통과" : $"검사 실패 {failed}건");
return failed == 0 ? 0 : 1;
