using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class ScenarioPickerWindow : Window
{
    private readonly IReadOnlyList<ScenarioItem> _items;
    private readonly List<(ScenarioItem Item, bool Selected, int Repeat, int Concurrency, int Budget)> _snapshot;
    private ScenarioItem? _current;
    private bool _loading;

    public bool Confirmed { get; private set; }

    public ScenarioPickerWindow(IReadOnlyList<ScenarioItem> items)
    {
        InitializeComponent();
        _items = items;
        _snapshot = items.Select(i => (i, i.IsSelected,
            i.Scenario.RepeatOverride, i.Scenario.ConcurrencyOverride, i.Scenario.MaxTokensOverride)).ToList();
        ScenarioListBox.ItemsSource = items;
        foreach (var item in items) item.PropertyChanged += Item_PropertyChanged;
        Loc.Changed += OnLanguageChanged;
        UpdateCount();
        Loaded += (_, _) =>
        {
            var first = items.FirstOrDefault(i => i.IsSelected) ?? items.FirstOrDefault();
            if (first is not null) ScenarioListBox.SelectedItem = first;
        };
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScenarioItem.IsSelected)) UpdateCount();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        UpdateCount();
        if (_current is null)
            ScenarioName.Text = Loc.T("未选择测试项", "No test item selected");
    }

    private void UpdateCount()
    {
        SelectedCount.Text = Loc.F("已选 {0} / {1} 项", "{0} of {1} selected",
            _items.Count(i => i.IsSelected), _items.Count);
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items) item.IsSelected = true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _items) item.IsSelected = false;
    }

    private void ScenarioCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ScenarioItem item })
            ScenarioListBox.SelectedItem = item;
    }

    private void ScenarioListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _current = ScenarioListBox.SelectedItem as ScenarioItem;
        _loading = true;
        ParamPanel.IsEnabled = _current is not null;
        if (_current is null)
        {
            ScenarioName.Text = Loc.T("未选择测试项", "No test item selected");
            ScenarioGroup.Text = "";
            ScenarioDesc.Text = "";
            ScenarioRepeatBox.Text = "0";
            ScenarioConcurrencyBox.Text = "0";
            ScenarioBudgetBox.Text = "0";
        }
        else
        {
            ScenarioName.Text = _current.Name;
            ScenarioGroup.Text = StressService.GroupLabel(_current.Scenario);
            ScenarioDesc.Text = _current.Description;
            ScenarioRepeatBox.Text = _current.Scenario.RepeatOverride.ToString();
            ScenarioConcurrencyBox.Text = _current.Scenario.ConcurrencyOverride.ToString();
            ScenarioBudgetBox.Text = _current.Scenario.MaxTokensOverride.ToString();
        }
        _loading = false;
    }

    private void ScenarioParam_Changed(object sender, TextChangedEventArgs e)
    {
        if (_loading || _current is null) return;
        _current.Scenario.RepeatOverride = Parse(ScenarioRepeatBox);
        _current.Scenario.ConcurrencyOverride = Parse(ScenarioConcurrencyBox);
        _current.Scenario.MaxTokensOverride = Parse(ScenarioBudgetBox);
    }

    private static int Parse(TextBox box)
        => int.TryParse(box.Text.Trim(), out var value) && value > 0 ? value : 0;

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        if (!Confirmed)
        {
            foreach (var (item, selected, repeat, concurrency, budget) in _snapshot)
            {
                item.IsSelected = selected;
                item.Scenario.RepeatOverride = repeat;
                item.Scenario.ConcurrencyOverride = concurrency;
                item.Scenario.MaxTokensOverride = budget;
            }
        }
        foreach (var item in _items) item.PropertyChanged -= Item_PropertyChanged;
        Loc.Changed -= OnLanguageChanged;
        base.OnClosed(e);
    }
}
