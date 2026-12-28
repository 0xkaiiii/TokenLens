using System.Globalization;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

/// <summary>
/// 结果表格数值排序辅助：把格式化后的显示文本（千分位、%、单位、横杠占位等）解析为数值排序。
/// 纯逻辑实现，不依赖 WPF UI 状态，可独立单测。
/// </summary>
public static class GridSortHelper
{
    /// <summary>
    /// 把显示字符串解析成排序用数值：null / 空 / 空白 / 横杠占位（如 "—"、"-"）→ null（无数据）；
    /// 忽略千分位逗号、百分号、常见单位与空格，取字符串里第一个数字（支持负数与小数），解析不出 → null。
    /// </summary>
    public static double? ParseNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var normalized = text
            .Replace('−', '-')
            .Replace('－', '-')
            .Replace(",", string.Empty)
            .Replace("，", string.Empty)
            .Replace("%", string.Empty)
            .Replace("％", string.Empty);

        if (normalized.Trim() is "-" or "—" or "–" or "－") return null;

        var match = Regex.Match(normalized, @"[-+]?\d+(?:\.\d+)?");
        if (!match.Success) return null;

        if (!double.TryParse(match.Value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            return null;
        return value;
    }

    /// <summary>
    /// 按 <see cref="ParseNumber"/> 的结果对元素排序：无数据（null）无论升序降序都排在最后；
    /// 数值相同保持原相对顺序（按原索引 tiebreak，稳定排序）。
    /// </summary>
    public static List<T> Sort<T>(IEnumerable<T> items, Func<T, string?> selector, bool ascending)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(selector);

        var keyed = items.Select((item, index) => (Item: item, Index: index, Value: ParseNumber(selector(item))));
        var ordered = ascending
            ? keyed.OrderBy(x => x.Value.HasValue ? 0 : 1).ThenBy(x => x.Value ?? 0d)
            : keyed.OrderBy(x => x.Value.HasValue ? 0 : 1).ThenByDescending(x => x.Value ?? 0d);

        return ordered.ThenBy(x => x.Index).Select(x => x.Item).ToList();
    }
}
