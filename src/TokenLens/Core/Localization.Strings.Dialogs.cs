namespace MultimodalTool.Core;

public static partial class Loc
{
    static partial void RegisterDialogs()
    {
        Add("Dlg_Close", "关闭", "Close");
        Add("Dlg_Cancel", "取消", "Cancel");
        Add("Dlg_Ok", "确定", "OK");
        Add("Dlg_SelectAll", "全选", "Select All");
        Add("Dlg_Clear", "清空", "Clear");
        Add("Dlg_MetricGuide", "指标说明", "Metric Guide");
        Add("Dlg_GlossarySubtitle", "统一口径 · 指标释义", "Unified Definitions · Metric Guide");

        Add("Dlg_ModelPicker_Title", "选择待测模型", "Select Models to Test");
        Add("Dlg_ModelPicker_Subtitle", "只显示文本模型；取消不会保存本次勾选变更", "Text models only; cancel discards selection changes");
        Add("Dlg_ModelPicker_Section", "模型清单", "Models");
        Add("Dlg_ModelPicker_Filter", "筛选", "Filter");
        Add("Dlg_ModelPicker_SearchTip", "输入关键字筛选模型", "Type a keyword to filter models");

        Add("Dlg_ScenarioPicker_Title", "选择测试项", "Select Test Items");
        Add("Dlg_ScenarioPicker_Subtitle", "勾选要执行的场景；选中一行可设置单项参数", "Check scenarios to run; select a row to set per-item parameters");
        Add("Dlg_ScenarioPicker_Items", "测试项", "Test Items");
        Add("Dlg_ScenarioPicker_Params", "选中项参数", "Selected Item Parameters");
        Add("Dlg_ScenarioPicker_NoSelection", "未选择测试项", "No test item selected");
        Add("Dlg_ScenarioPicker_Repeat", "重复", "Repeat");
        Add("Dlg_ScenarioPicker_RepeatTip", "当前测试项单独执行的次数", "Number of times this item runs individually");
        Add("Dlg_ScenarioPicker_Concurrency", "并发", "Concurrency");
        Add("Dlg_ScenarioPicker_ConcurrencyTip", "当前测试项单独使用的并发数", "Concurrency used by this item alone");
        Add("Dlg_ScenarioPicker_Output", "输出", "Output");
        Add("Dlg_ScenarioPicker_OutputTip", "当前测试项单独使用的最大输出 tokens", "Max output tokens used by this item alone");
        Add("Dlg_ScenarioPicker_ParamHint", "0 = 使用全局值或场景默认值。B 组为定时长场景，忽略重复次数。", "0 = use global value or scenario default. Group B is fixed-duration and ignores repeat count.");
    }
}
