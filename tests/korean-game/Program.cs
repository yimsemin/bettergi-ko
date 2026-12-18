// 한국어판: 실행 명령 dotnet run --project tests/korean-game
// 한국어판: 화면 판정 규칙 검사. 입력은 만든 예시이며 게임에서 읽은 값이 아니다.
using System;
using System.Linq;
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

Console.WriteLine(failed == 0 ? "화면 판정 검사 통과" : $"화면 판정 검사 실패 {failed}건");
return failed == 0 ? 0 : 1;
