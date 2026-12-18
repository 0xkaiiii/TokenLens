using System.ComponentModel;

namespace MultimodalTool.Core;

/// <summary>模型清单里的一行（基础性能测试的待测模型）。</summary>
public sealed class ModelItem : INotifyPropertyChanged
{
    private bool _isSelected = true;
    public string Name { get; init; } = "";
    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>测试项清单里的一行（深度性能测试的场景选择）。</summary>
public sealed class ScenarioItem : INotifyPropertyChanged
{
    private bool _isSelected = true;
    public required StressScenario Scenario { get; init; }
    public string Name => Scenario.Name;
    public string Group => StressService.GroupLabel(Scenario);
    public string Description => Scenario.Description;
    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}
