using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using BetterGenshinImpact.Core.Config;

namespace BetterGenshinImpact.Service.I18n;

// 한국어판: 필드 토벌 설정 창의 대상 입력 칸 아래에 "한국어로 고르기" 단추를 붙인다.
// 스크립트 파일은 고치지 않는다. 고른 결과는 스크립트가 쓰는 중국어 값으로 입력 칸에 넣는다.
public static class MonsterPicker
{
    private const string ScriptFolder = "AutoHoeingOneDragon";

    // 한국어판: 스크립트 설정 창의 입력 칸 이름 → 창 제목
    private static readonly Dictionary<string, string> Fields = new()
    {
        ["priorityTags"] = "우선 대상",
        ["excludeTags"] = "제외 대상",
        ["targetMonsters"] = "목표 몬스터"
    };

    private static readonly DependencyProperty AttachedProperty =
        DependencyProperty.RegisterAttached("MonsterPickerAttached", typeof(bool), typeof(MonsterPicker));

    // 한국어판: 대상 칸이면 한 번만 단추를 붙인다. 화면 문구를 바꾸는 순회 중에 불리므로 붙이는 일은 뒤로 미룬다.
    public static void Attach(TextBox textBox)
    {
        if (!Fields.ContainsKey(textBox.Name) || (bool)textBox.GetValue(AttachedProperty))
        {
            return;
        }

        textBox.SetValue(AttachedProperty, true);
        textBox.Dispatcher.BeginInvoke(() =>
        {
            try
            {
                Add(textBox, Global.Absolute(Path.Combine("User", "JsScript", ScriptFolder)),
                    Global.Absolute(Path.Combine("User", "I18n", "ko.monsters.json")));
            }
            catch (Exception exception)
            {
                // 한국어판: 실패해도 원래 입력 칸은 그대로 쓸 수 있다.
                Debug.WriteLine($"몬스터 고르기 단추를 붙이지 못함: {exception}");
            }
        });
    }

    // 한국어판: 입력 칸 아래에 고른 항목의 한국어 이름과 단추를 넣는다.
    public static void Add(TextBox textBox, string scriptDirectory, string tableFile)
    {
        // 한국어판: 같은 이름의 칸을 쓰는 다른 스크립트와 구분하기 위해 세 칸이 함께 있는지 본다.
        if (textBox.Parent is not Panel panel
            || !Fields.Keys.All(name => panel.Children.OfType<TextBox>().Any(box => box.Name == name))
            || !File.Exists(Path.Combine(scriptDirectory, "assets", "monsterInfo.json"))
            || !File.Exists(tableFile))
        {
            return;
        }

        var catalog = MonsterKeywordCatalog.Load(scriptDirectory, tableFile);
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) };
        var button = new Button
        {
            Content = $"{Fields[textBox.Name]} 한국어로 고르기",
            Margin = new Thickness(0, 0, 0, 14)
        };

        void Refresh()
        {
            var names = MonsterKeywordCatalog.Split(textBox.Text).Select(catalog.Korean).ToList();
            summary.Text = names.Count == 0 ? "고른 항목 없음" : "고른 항목: " + string.Join(", ", names);
        }

        textBox.TextChanged += (_, _) => Refresh();
        button.Click += (_, _) => Pick(textBox, catalog);
        Refresh();

        textBox.Margin = new Thickness(textBox.Margin.Left, textBox.Margin.Top, textBox.Margin.Right, 5);
        var index = panel.Children.IndexOf(textBox);
        panel.Children.Insert(index + 1, summary);
        panel.Children.Insert(index + 2, button);
    }

    private static void Pick(TextBox textBox, MonsterKeywordCatalog catalog)
    {
        var dialog = new MonsterPickerWindow(catalog, textBox.Name == "targetMonsters",
            MonsterKeywordCatalog.Split(textBox.Text))
        {
            Title = Fields[textBox.Name] + " 고르기",
            Owner = Window.GetWindow(textBox)
        };
        if (dialog.ShowDialog() == true)
        {
            Apply(textBox, dialog.Result);
        }
    }

    // 한국어판: 입력 칸의 바인딩은 초점을 잃을 때 저장하므로, 고른 값은 바로 저장한다.
    public static void Apply(TextBox textBox, string value)
    {
        textBox.Text = value;
        var expression = textBox.GetBindingExpression(TextBox.TextProperty);
        expression?.UpdateSource();
        if (expression?.DataItem is IDictionary<string, object?> settings)
        {
            settings[textBox.Name] = value;
        }
    }
}

// 한국어판: 한국어나 중국어로 찾아 고르는 창
public sealed class MonsterPickerWindow : Window
{
    private readonly List<string> _previous;
    private readonly List<(MonsterKeywordCatalog.Entry Entry, CheckBox Box)> _items = [];

    // 한국어판: 확인을 누르면 저장할 값
    public string Result => MonsterKeywordCatalog.Join(_previous,
        _items.Where(item => item.Box.IsChecked == true).Select(item => item.Entry.Value).ToList());

    public MonsterPickerWindow(MonsterKeywordCatalog catalog, bool targetMode, List<string> previous)
    {
        _previous = previous;
        Width = 560;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");

        var known = catalog.Entries.Select(entry => entry.Value).ToHashSet();
        // 한국어판: 목록에 없는 말(직접 적은 것)도 남긴다.
        var entries = previous.Where(value => !known.Contains(value))
            .Select(value => new MonsterKeywordCatalog.Entry(value, catalog.Korean(value), false))
            .Concat(catalog.Entries)
            .Select(entry => (Entry: entry, Routes: catalog.CountRoutes(entry.Value, targetMode)))
            // 한국어판: 경로가 없는 말은 골라도 달라지는 것이 없어 숨긴다. 이미 고른 값은 남긴다.
            .Where(item => item.Routes > 0 || previous.Contains(item.Entry.Value))
            // 한국어판: 고른 것, 분류, 몬스터 순
            .OrderByDescending(item => previous.Contains(item.Entry.Value))
            .ThenBy(item => item.Entry.IsMonster);

        var list = new StackPanel();
        foreach (var (entry, routes) in entries)
        {
            var label = entry.Korean == entry.Value ? entry.Value : $"{entry.Korean} ({entry.Value})";
            var text = $"{label} · 경로 {routes}개" + (entry.IsMonster ? "" : " · 분류·직접 입력");
            var others = catalog.AlsoMatched(entry.Value)
                .Where(other => catalog.CountRoutes(other.Value, targetMode) > 0).ToList();
            if (others.Count > 0)
            {
                text += $"\n이름이 겹쳐 함께 걸림: {string.Join(", ", others.Take(3).Select(other => other.Korean))}"
                        + (others.Count > 3 ? $" 등 {others.Count}종" : "");
            }

            var box = new CheckBox
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                IsChecked = previous.Contains(entry.Value),
                Margin = new Thickness(0, 2, 0, 2)
            };
            _items.Add((entry, box));
            list.Children.Add(box);
        }

        var search = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
        search.TextChanged += (_, _) =>
        {
            foreach (var (entry, box) in _items)
            {
                box.Visibility = MonsterKeywordCatalog.Matches(entry, search.Text) ? Visibility.Visible : Visibility.Collapsed;
            }
        };

        var header = new TextBlock
        {
            Text = "이름을 한국어나 중국어로 검색해 고릅니다. 저장되는 값은 중국어입니다."
                   + (targetMode
                       ? "\n실행 방식이 지정 몬스터 전용일 때만 쓰입니다."
                       : "\n경로 그룹 1이 아닌 설정에서는 이 값 대신 경로 그룹 1에서 저장한 값이 쓰입니다."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var confirm = new Button { Content = "확인", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        confirm.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "취소", IsCancel = true, MinWidth = 90 };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { confirm, cancel }
        };

        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(search, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(header);
        root.Children.Add(search);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        Loaded += (_, _) => search.Focus();
    }
}
