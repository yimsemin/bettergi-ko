using System.Windows.Controls;
using BetterGenshinImpact.View.Controls.HotKey;

namespace BetterGenshinImpact.View.Controls;

/// <summary>한국어판: 키가 없으면 원본의 '&lt; None &gt;' 대신 '없음'을 보인다.</summary>
public sealed class KoreanHotKeyBox : HotKeyTextBox
{
    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        if (Hotkey.IsEmpty && Text != "없음") Text = "없음";
    }
}
