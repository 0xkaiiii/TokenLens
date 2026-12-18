using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class ModelPickerWindow : Window
{
    private readonly IReadOnlyList<ModelItem> _items;
    private readonly List<(ModelItem Item, bool Selected)> _snapshot;
    private readonly ListCollectionView? _view;

    public bool Confirmed { get; private set; }

    public ModelPickerWindow(IReadOnlyList<ModelItem> items)
    {
        InitializeComponent();
        _items = items;
        _snapshot = items.Select(i => (i, i.IsSelected)).ToList();
        _view = new ListCollectionView(items.ToList());
        ModelListBox.ItemsSource = _view;
        foreach (var item in items) item.PropertyChanged += Item_PropertyChanged;
        Loc.Changed += OnLanguageChanged;
        UpdateState();
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ModelItem.IsSelected)) UpdateCount();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        UpdateState();
    }

    private void UpdateState()
    {
        UpdateCount();
        var visible = _view?.Cast<object>().Count() ?? 0;
        EmptyHint.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Text = _items.Count == 0
            ? Loc.T("还没有可选的文本模型。先在主界面点「拉取模型」，再回来选择。",
                "No text models available yet. Click \"Fetch Models\" on the main window, then come back to select.")
            : Loc.T("没有匹配的模型，换个关键字试试。", "No matching models. Try another keyword.");
    }

    private void UpdateCount()
    {
        SelectedCount.Text = _items.Count == 0
            ? Loc.T("暂无模型", "No models")
            : Loc.F("已选 {0} / {1} 个模型", "{0} of {1} models selected",
                _items.Count(i => i.IsSelected), _items.Count);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_view is null) return;
        var query = SearchBox.Text.Trim();
        _view.Filter = o => query.Length == 0
                            || ((ModelItem)o).Name.Contains(query, StringComparison.OrdinalIgnoreCase);
        UpdateState();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        if (_view is null) return;
        foreach (var item in _view.Cast<ModelItem>()) item.IsSelected = true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_view is null) return;
        foreach (var item in _view.Cast<ModelItem>()) item.IsSelected = false;
    }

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
            foreach (var (item, selected) in _snapshot) item.IsSelected = selected;
        }
        foreach (var item in _items) item.PropertyChanged -= Item_PropertyChanged;
        Loc.Changed -= OnLanguageChanged;
        base.OnClosed(e);
    }
}
