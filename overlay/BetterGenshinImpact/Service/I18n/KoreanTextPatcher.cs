using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using BetterGenshinImpact.Core.Config;
using Newtonsoft.Json;

namespace BetterGenshinImpact.Service.I18n;

// 한국어판: 원본 XAML에 중국어가 직접 적힌 문구를, 원본 파일을 고치지 않고 화면에서 바꾼다.
// 번역표는 User/I18n/ko.extra.json 이며 문구를 맞추는 방법은 KoreanTextTranslator에 있다.
// 화면 글자만 바꾸며 입력란의 내용과 저장되는 값(콤보박스 선택값 등)은 건드리지 않는다.
public static class KoreanTextPatcher
{
    // 한국어판: 문자열이면 번역할 속성 이름
    private static readonly string[] PropertyNames =
        ["Title", "Header", "Content", "ToolTip", "PlaceholderText", "Description", "OnContent", "OffContent"];

    // 한국어판: 형식별로 찾은 속성 캐시
    private static readonly Dictionary<Type, DependencyProperty[]> PropertyCache = new();

    // 한국어판: 중국어 원문 → 한국어
    private static KoreanTextTranslator? _translator;

    // 한국어판: 새로 나타난 화면을 주기적으로 확인하는 타이머
    private static DispatcherTimer? _timer;

    // 한국어판: 앱 시작 시 한 번 호출한다. UI 언어가 한국어일 때만 동작한다.
    public static void Start()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
        _timer.Tick += (_, _) => PatchWindows();
        _timer.Start();
    }

    // 한국어판: 번역표를 한 번 읽어 둔다.
    private static KoreanTextTranslator GetTranslator() =>
        _translator ??= new KoreanTextTranslator(JsonConvert.DeserializeObject<Dictionary<string, string>>(
            File.ReadAllText(Global.Absolute(Path.Combine("User", "I18n", "ko.extra.json"))))!);

    // 한국어판: 알림 본문과 Windows가 직접 그리는 창(자격 증명·파일 선택 등)의 중국어를 번역표로 바꾼다.
    // UI 언어가 한국어일 때만 바꾸며, 실패하면 원문 그대로 돌려준다.
    public static string? TranslateNotification(string? message)
    {
        if (string.IsNullOrEmpty(message)
            || !string.Equals(ConfigService.Config?.OtherConfig.UiCultureInfoName, "ko", StringComparison.OrdinalIgnoreCase))
        {
            return message;
        }

        try
        {
            return GetTranslator().Translate(message);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"알림 문구 번역 실패: {exception}");
            return message;
        }
    }

    // 한국어판: 파일·폴더 선택 창은 Windows가 그려 화면 훑기가 닿지 않으므로 열기 전에 바꾼다.
    public static void Localize(Microsoft.Win32.FileDialog dialog)
    {
        dialog.Title = TranslateNotification(dialog.Title)!;
        dialog.Filter = TranslateNotification(dialog.Filter)!;
    }

    public static void Localize(Wpf.Ui.Violeta.Win32.OpenFolderDialog dialog) =>
        dialog.Description = TranslateNotification(dialog.Description)!;

    // 한국어판: 보이는 창을 모두 훑는다. 게임 위에 겹치는 오버레이 창은 제외한다.
    private static void PatchWindows()
    {
        if (!string.Equals(ConfigService.Config?.OtherConfig.UiCultureInfoName, "ko", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            GetTranslator(); // 한국어판: 번역표가 없으면 여기서 읽는다
            var visited = new HashSet<DependencyObject>();
            foreach (var window in Application.Current.Windows.OfType<Window>().ToList())
            {
                if (window.IsVisible && window.WindowState != WindowState.Minimized && window.GetType().Name != "MaskWindow")
                {
                    Patch(window, visited);
                }
            }
        }
        catch (Exception exception)
        {
            // 한국어판: 번역 실패가 프로그램에 영향을 주지 않도록 중지한다.
            Debug.WriteLine($"한국어 화면 문구 적용 실패: {exception}");
            _timer?.Stop();
        }
    }

    // 한국어판: 요소와 하위 요소의 문구를 바꾼다.
    private static void Patch(DependencyObject element, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(element))
        {
            return;
        }

        switch (element)
        {
            case TextBlock textBlock:
                // 한국어판: TextBlock은 내부 Run까지 여기서 처리한다. 하위로 내려가면 바인딩 값의 Run이 바뀐다.
                PatchTextBlock(textBlock);
                return;
            case TextBox textBox:
                // 한국어판: 필드 토벌의 대상 칸에는 한국어로 고르는 단추를 붙인다.
                MonsterPicker.Attach(textBox);
                break;
            case DataGrid dataGrid:
                foreach (var column in dataGrid.Columns)
                {
                    PatchProperty(column, DataGridColumn.HeaderProperty);
                }

                break;
        }

        // 한국어판: 콤보박스·목록 항목의 Content는 설정값일 수 있어 제외한다.
        if (element is FrameworkElement frameworkElement and not ComboBoxItem and not ListBoxItem)
        {
            foreach (var property in GetProperties(frameworkElement.GetType()))
            {
                PatchProperty(frameworkElement, property);
            }

            if (frameworkElement.ContextMenu is { } contextMenu)
            {
                Patch(contextMenu, visited);
            }
        }

        if (element is Visual)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                Patch(VisualTreeHelper.GetChild(element, i), visited);
            }
        }

        // 한국어판: 아직 화면에 펼쳐지지 않은 메뉴 항목과 Run은 논리 트리에만 있다.
        foreach (var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())
        {
            Patch(child, visited);
        }
    }

    // 한국어판: 글자 블록의 문구와 도구 설명을 바꾼다.
    private static void PatchTextBlock(TextBlock textBlock)
    {
        PatchProperty(textBlock, FrameworkElement.ToolTipProperty);
        if (BindingOperations.IsDataBound(textBlock, TextBlock.TextProperty))
        {
            PatchBoundText(textBlock);
            return;
        }

        if (textBlock.Inlines.Count <= 1)
        {
            PatchProperty(textBlock, TextBlock.TextProperty);
            return;
        }

        // 한국어판: 문구를 바꾸면 목록 순회가 무효가 되므로 복사본을 순회한다.
        foreach (var run in textBlock.Inlines.OfType<Run>().ToList())
        {
            PatchProperty(run, Run.TextProperty);
        }
    }

    // 한국어판: 바인딩 글자(스크립트 이름, 코드가 만든 목록 값 등)는 표시만 바꾼다.
    // 원본 값에 되쓰지 않는 단방향 바인딩만 대상이며, 값이 갱신되면 다음 주기에 다시 바뀐다.
    private static void PatchBoundText(TextBlock textBlock)
    {
        var mode = BindingOperations.GetBinding(textBlock, TextBlock.TextProperty)?.Mode;
        if (mode is BindingMode.TwoWay or BindingMode.OneWayToSource)
        {
            return;
        }

        var translated = _translator!.Translate(textBlock.Text);
        if (translated != textBlock.Text)
        {
            textBlock.SetCurrentValue(TextBlock.TextProperty, translated);
        }
    }

    // 한국어판: 문자열 값이 번역표에 있으면 바꾼다. 바인딩 값은 표시 전용인 도구 설명과 제목줄만 바꾼다.
    private static void PatchProperty(DependencyObject target, DependencyProperty property)
    {
        if (target.GetValue(property) is not string text || text.Length == 0)
        {
            return;
        }

        if (BindingOperations.IsDataBound(target, property)
            && (property.Name is not ("ToolTip" or "Header" or "Title")
                || BindingOperations.GetBinding(target, property)?.Mode is BindingMode.TwoWay or BindingMode.OneWayToSource))
        {
            return;
        }

        var translated = _translator!.Translate(text);
        if (translated == text)
        {
            translated = I18nService.Instance.Translate(text);
        }

        if (translated != text)
        {
            target.SetCurrentValue(property, translated);
        }
    }

    // 한국어판: 해당 형식이 가진 대상 속성을 찾는다.
    private static DependencyProperty[] GetProperties(Type type)
    {
        if (!PropertyCache.TryGetValue(type, out var properties))
        {
            properties = PropertyNames
                .Select(name => DependencyPropertyDescriptor.FromName(name, type, type))
                .Where(descriptor => descriptor is { IsReadOnly: false })
                .Select(descriptor => descriptor!.DependencyProperty)
                .ToArray();
            PropertyCache[type] = properties;
        }

        return properties;
    }
}
