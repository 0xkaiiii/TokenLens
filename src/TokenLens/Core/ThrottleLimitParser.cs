using System.Globalization;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

/// <summary>
/// 从限流响应（429 响应体 / 响应头）里解析平台明示的配额上限。
/// 例如「分组 common 已达到每分钟请求数上限 1000」可解析出 RPM = 1000。
/// 解析失败或未出现单位关键词时返回 null，不猜测。
/// </summary>
public static class ThrottleLimitParser
{
    private const RegexOptions Opts =
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;

    /// <summary>响应头里直接给出的 RPM 上限。</summary>
    private static readonly Regex[] RpmRules =
    {
        new(@"x-ratelimit-limit-requests\s*[:=]\s*([\d,]+(?:\.\d+)?)", Opts),
        // 中文：每分钟请求数上限 1000 / 每分钟请求上限为 1,000 / 每分钟最多 1000 次请求
        new(@"每分钟\s*(?:最多|不超过|允许)?\s*请求(?:数|次数|速率)?\s*(?:上限|限制)?\s*(?:为|是|[:：=])?\s*([\d,]+(?:\.\d+)?)", Opts),
        new(@"每分钟\s*(?:最多|不超过|允许)?\s*([\d,]+(?:\.\d+)?)\s*次\s*(?:请求|调用)", Opts),
        // 英文：requests per minute limit 1000 / 1000 requests per minute / RPM: Limit 500
        new(@"requests?\s+per\s+min(?:ute)?[^\d\n]{0,40}?([\d,]+(?:\.\d+)?)", Opts),
        new(@"([\d,]+(?:\.\d+)?)\s*(?:requests?|reqs?)\s*(?:/|per)\s*min(?:ute)?", Opts),
        new(@"\bRPM\b[^\d\n]{0,30}?([\d,]+(?:\.\d+)?)", Opts),
        new(@"requests?\s*(?:rate\s*)?limit[^\d\n]{0,20}?([\d,]+(?:\.\d+)?)", Opts),
    };

    /// <summary>响应头里直接给出的 TPM 上限。</summary>
    private static readonly Regex[] TpmRules =
    {
        new(@"x-ratelimit-limit-tokens\s*[:=]\s*([\d,]+(?:\.\d+)?)", Opts),
        // 中文：每分钟 token 上限 100000 / 每分钟最多 100000 token / 每分钟令牌上限
        new(@"每分钟\s*(?:总)?\s*(?:tokens?|令牌)\s*数?\s*(?:上限|限制)\s*(?:为|是|[:：=])?\s*([\d,]+(?:\.\d+)?)", Opts),
        new(@"每分钟\s*(?:最多|不超过|允许)?\s*([\d,]+(?:\.\d+)?)\s*(?:tokens?|令牌)", Opts),
        // 英文：tokens per minute limit 100000 / TPM: Limit 60000
        new(@"tokens?\s+per\s+min(?:ute)?[^\d\n]{0,40}?([\d,]+(?:\.\d+)?)", Opts),
        new(@"([\d,]+(?:\.\d+)?)\s*tokens?\s*(?:/|per)\s*min(?:ute)?", Opts),
        new(@"\bTPM\b[^\d\n]{0,30}?([\d,]+(?:\.\d+)?)", Opts),
        new(@"tokens?\s*(?:rate\s*)?limit[^\d\n]{0,20}?([\d,]+(?:\.\d+)?)", Opts),
    };

    /// <summary>解析文本中明示的 RPM/TPM 上限；多个声明时取最小值（最保守的硬上限）。</summary>
    public static (double? Rpm, double? Tpm) Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (null, null);
        return (MinMatch(RpmRules, text), MinMatch(TpmRules, text));
    }

    private static double? MinMatch(Regex[] rules, string text)
    {
        double? best = null;
        foreach (var rule in rules)
        {
            foreach (Match match in rule.Matches(text))
            {
                if (!TryNumber(match.Groups[1].Value, out var value)) continue;
                if (best is null || value < best.Value) best = value;
            }
        }
        return best;
    }

    /// <summary>把数字限制在合理区间，避免把时间戳、请求 id 片段误当成配额。</summary>
    private static bool TryNumber(string raw, out double value)
    {
        value = 0;
        var cleaned = raw.Replace(",", "", StringComparison.Ordinal);
        if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
        if (!double.IsFinite(value) || value <= 0) return false;
        // 上限通常在 1 ~ 10 亿之间；更离谱的数字视为误匹配。
        return value >= 1 && value <= 1_000_000_000;
    }
}
