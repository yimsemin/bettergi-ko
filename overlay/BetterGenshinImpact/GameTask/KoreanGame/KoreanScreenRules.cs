using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 화면에서 읽은 글자 한 덩어리. 좌표는 모두 1920x1080 기준이다.
public readonly record struct ScreenText(string Text, double X, double Y, double Width, double Height)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

// 한국어판: 글자 인식 결과만으로 화면을 판정하는 규칙. 게임과 프로그램에 의존하지 않아
// tests/korean-game 에서 게임 없이 검사한다. 한국어 화면의 문구는 게임에서 확인하지 않은 값이다.
public static class KoreanScreenRules
{
    public const string Chinese = "简体中文";
    public const string Korean = "한국어";

    // 언어 목록에 나오는 이름. 각 언어는 자기 글자로 표시된다.
    private static readonly string[] LanguageNames =
    [
        Chinese, "繁體中文", "繁体中文", "English", Korean, "日本語", "Français", "Deutsch",
        "Español", "Português", "Pусский", "Русский", "Tiếng Việt", "ไทย", "Bahasa Indonesia", "Türkçe", "Italiano",
    ];

    // 파이몬 메뉴의 항목 이름
    private static readonly string[] PaimonMenuLabels =
    [
        "背包", "角色", "队伍配置", "编队", "图鉴", "成就", "邮件", "冒险之证", "纪行", "多人游戏", "地图", "任务", "祈愿", "商城",
        "가방", "캐릭터", "파티편성", "파티설정", "도감", "업적", "우편", "모험핸드북", "기행", "멀티플레이", "지도", "임무", "기원", "상점",
    ];

    // 설정 화면에서 언어 탭 말고 함께 보여야 하는 글자
    private static readonly string[] SettingsPageLabels =
    [
        "设置", "控制", "图像", "声音", "账户", "帐户", "消息", "其他",
        "설정", "조작", "그래픽", "화면", "음향", "사운드", "계정", "알림", "기타",
    ];

    public static string Normalize(string text) =>
        new(text.Where(c => !char.IsWhiteSpace(c) && !char.IsPunctuation(c) && !char.IsSymbol(c)).ToArray());

    private static bool Same(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    public static string? LanguageNameOf(string text) => LanguageNames.FirstOrDefault(name => Same(name, text));

    private static int CountLabels(IEnumerable<ScreenText> texts, string[] labels) =>
        labels.Count(label => texts.Any(t => Same(t.Text, label)));

    // 파이몬 메뉴가 열렸는가. 열렸다고 확인한 뒤에만 설정 아이콘 자리를 누른다.
    public static bool IsPaimonMenu(IReadOnlyList<ScreenText> texts) => CountLabels(texts, PaimonMenuLabels) >= 3;

    // 설정 화면이면 왼쪽의 "언어" 탭을 돌려준다.
    public static ScreenText? FindLanguageTab(IReadOnlyList<ScreenText> texts)
    {
        var tabs = texts.Where(t => t.CenterX < 560 && (Same(t.Text, "语言") || Same(t.Text, "언어"))).ToList();
        if (tabs.Count == 0 || CountLabels(texts, SettingsPageLabels) < 1)
        {
            return null;
        }

        return tabs.OrderBy(t => t.CenterX).First();
    }

    // 언어 탭 글자가 어느 언어로 표시돼 있는가. 화면 언어가 실제로 바뀌었는지 확인할 때 쓴다.
    public static string? UiLanguageOf(ScreenText languageTab) =>
        Same(languageTab.Text, "语言") ? Chinese : Same(languageTab.Text, "언어") ? Korean : null;

    private static IEnumerable<(ScreenText Item, string Name)> LanguageItems(IEnumerable<ScreenText> texts) =>
        texts.Where(t => t.CenterX > 960)
            .Select(t => (Item: t, Name: LanguageNameOf(t.Text)))
            .Where(x => x.Name != null)
            .Select(x => (x.Item, x.Name!));

    // 게임 언어 선택 칸: 오른쪽에서 가장 위에 있는 언어 이름이다. 그 아래의 음성 언어 칸은 고르지 않는다.
    public static (ScreenText Item, string Name)? FindCurrentLanguage(IReadOnlyList<ScreenText> texts)
    {
        var items = LanguageItems(texts).OrderBy(x => x.Item.CenterY).ToList();
        return items.Count == 0 ? null : items[0];
    }

    // 언어 목록이 펼쳐졌는가. 닫힌 화면에서는 서로 다른 언어 이름이 3개 이상 보이지 않는다.
    public static bool IsLanguageListOpen(IReadOnlyList<ScreenText> texts) =>
        LanguageItems(texts).Select(x => x.Name).Distinct().Count() >= 3;

    // 펼친 목록에서 고를 항목. 목록이 펼쳐지지 않았으면 고르지 않는다.
    public static ScreenText? FindListItem(IReadOnlyList<ScreenText> texts, string target, ScreenText selectBox)
    {
        if (!IsLanguageListOpen(texts))
        {
            return null;
        }

        var matches = LanguageItems(texts)
            .Where(x => x.Name == target && x.Item.CenterY > selectBox.CenterY + 20)
            .OrderBy(x => x.Item.CenterY)
            .ToList();
        return matches.Count == 0 ? null : matches[0].Item;
    }

    // 전투 불능 화면 아래 가운데의 부활 단추. 단추 그림이 글자로 섞여 읽힐 수 있어 짧은 글자까지 받는다.
    public static ScreenText? FindReviveButton(IReadOnlyList<ScreenText> texts)
    {
        foreach (var t in texts)
        {
            var s = Normalize(t.Text);
            if (s.Length <= 3 && ContainsAny(s, "부활", "复苏") && t.CenterX is > 760 and < 1160 && t.CenterY > 850)
            {
                return t;
            }
        }

        return null;
    }

    // 문 앞 시작 화면의 안내. 한국어 게임에서도 영어로 표시된다.
    public static bool IsPressToStart(string text) =>
        Normalize(text).Contains("PRESSTOSTART", StringComparison.OrdinalIgnoreCase);

    // 로그인 화면 아래쪽 가운데의 시작 안내인가.
    public static bool IsKoreanEnterPrompt(string text)
    {
        var s = Normalize(text);
        if (ContainsAny(s, "종료", "삭제", "결제", "구매", "설치", "다운로드"))
        {
            return false;
        }

        return IsPressToStart(s)
               || ContainsAny(s, "게임시작", "게임접속", "게임진입")
               || (ContainsAny(s, "클릭", "터치", "눌러") && ContainsAny(s, "시작", "접속", "진입", "계속", "화면"));
    }

    // 다시 로그인할 때 뜨는 팝업의 단추
    public static bool IsKoreanEnterButton(string text) => Same(text, "게임시작") || Same(text, "게임접속");

    // 중국어 간체 화면. 원본은 글자 그림으로 찾는데 밝은 배경에서는 놓칠 수 있어 글자로도 읽는다.
    public static bool IsChineseEnterPrompt(string text) => Same(text, "点击进入");

    public static bool IsChineseEnterButton(string text) => Same(text, "进入游戏");

    private static bool ContainsAny(string text, params string[] words) =>
        words.Any(w => text.Contains(w, StringComparison.Ordinal));
}
