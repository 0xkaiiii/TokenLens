using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class MainWindow : Window
{
    private void BenchProfile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (BenchProfileBox.SelectedItem is BenchmarkService.BenchProfile profile)
            ApplyBenchProfile(profile, setMaxTokens: true);
    }

    private void BenchReasoning_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        UpdateBenchEffortState();
    }

    /// <summary>报告用的推理口径说明：写明统一档位如何映射到各厂商实际字段。</summary>
    private string BuildBenchReasoningLabel(IReadOnlyList<string> models,
        IReadOnlyDictionary<string, ModelCapability>? capabilities = null)
    {
        if (_benchOfficialReasoning) return "对标官方（按各模型官方默认口径，不额外干预强度）";
        if (_benchReasoningOn != true)
            return (_benchReasoningOn == false ? "关闭" : "按模型默认（不干预）") + "；思考强度不干预";
        var level = BenchEffortBox.SelectedIndex switch
        {
            1 => "低", 2 => "中", 3 => "高", 4 => "最高", _ => "默认",
        };
        if (_benchEffort is null)
            return "开启；强度 官方默认（DeepSeek high / Kimi K3 max / GLM max / OpenAI medium）";
        var pairs = models
            .Select(m =>
            {
                var capability = capabilities is not null && capabilities.TryGetValue(m, out var found)
                    ? found
                    : ModelCapabilityRegistry.Resolve(m);
                return (Family: capability.FamilyLabel, Wire: capability.MapEffort(_benchEffort));
            })
            .Where(p => p.Wire is not null)
            .Select(p => $"{p.Family}→{p.Wire}")
            .Distinct()
            .ToList();
        return pairs.Count > 0
            ? $"开启；强度 {level}（{string.Join("、", pairs)}）"
            : $"开启；强度 {level}（所选模型未识别到强度参数，未下发）";
    }

    /// <summary>
    /// 测试开始前解析模型能力：本机缓存新鲜的直接使用；缺失或过期的用最小请求实测（并发上限 3）。
    /// 拉取模型时不做探测，避免用户无感知地发请求。
    /// </summary>
    private async Task<Dictionary<string, ModelCapability>> ResolveCapabilitiesAsync(
        IReadOnlyList<string> models, string baseUrl, string apiKey, string proto,
        Action<string>? status, CancellationToken ct, bool forceProbe = false)
    {
        var result = new Dictionary<string, ModelCapability>(StringComparer.OrdinalIgnoreCase);
        var todo = new List<string>();
        foreach (var model in models.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var key = ModelCapabilityRegistry.CacheKey(baseUrl, model, proto);
            _capabilityCache.TryGetValue(key, out var entry);
            result[model] = ModelCapabilityRegistry.Resolve(model, entry);
            if (forceProbe || entry is null || !entry.IsFresh)
                todo.Add(model);
        }
        if (todo.Count == 0) return result;

        status?.Invoke($"正在实测模型能力（0/{todo.Count}）…");
        var done = 0;
        var gate = new SemaphoreSlim(3);
        var tasks = todo.Select(async model =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var index = Interlocked.Increment(ref done);
                status?.Invoke($"正在实测模型能力（{index}/{todo.Count}）：{model}");
                var hypothesis = ModelCapabilityRegistry.Resolve(model);
                var entry = await CapabilityProbe.ProbeAsync(baseUrl, apiKey, model, proto,
                    hypothesis, ct);
                if (entry is null) return; // 网络/鉴权问题：沿用能力库
                lock (_capabilityCache)
                    _capabilityCache[ModelCapabilityRegistry.CacheKey(baseUrl, model, proto)] = entry;
                lock (result) result[model] = ModelCapabilityRegistry.Resolve(model, entry);
            }
            finally
            {
                gate.Release();
            }
        }).ToList();
        await Task.WhenAll(tasks);
        try { ConfigStore.Save(CollectConfig()); } catch { /* 缓存保存失败不阻断测试 */ }
        return result;
    }

    /// <summary>能力探测结果摘要，写入报告/状态栏，说明结论来自实测还是能力库。</summary>
    private static string DescribeCapabilities(IEnumerable<(string Model, ModelCapability Cap)> capabilities)
    {
        var parts = capabilities
            .Where(p => p.Cap.Source.StartsWith("probe", StringComparison.Ordinal))
            .Select(p =>
            {
                var mode = p.Cap.Mode switch
                {
                    ThinkingMode.Always => "强制思考",
                    ThinkingMode.Optional when p.Cap.DefaultOn == true => "可关闭（默认开）",
                    ThinkingMode.Optional => "可关闭（默认关）",
                    ThinkingMode.None => "无思考",
                    _ => "未判定",
                };
                return $"{p.Model}={mode}";
            })
            .Distinct()
            .ToList();
        return parts.Count > 0 ? "实测：" + string.Join("、", parts) : "";
    }

    /// <summary>只有显式「开启」推理时强度才有意义；关闭 / 按模型默认 / 对标官方都不下发强度。</summary>
    private void UpdateBenchEffortState()
    {
        BenchEffortBox.IsEnabled = BenchReasoningBox.SelectedIndex == 1;
        BenchEffortBox.ToolTip = BenchEffortBox.IsEnabled
            ? "思考强度（按厂商映射：DeepSeek low/high/max，Kimi K3 low/high/max，GLM low/high/max，OpenAI low/medium/high/xhigh）；选「默认」则用官方默认档。"
            : "仅在「推理」选择「开启」时可调；关闭或按模型默认时不干预强度。";
    }

    private void ApplyBenchProfile(BenchmarkService.BenchProfile profile, bool setMaxTokens)
    {
        BenchProfileHint.Text = $"{profile.InputTokens / 1000.0:0.#}K in · ≤{profile.MaxTokens} out";
        BenchProfileHint.ToolTip = profile.Description;
        if (setMaxTokens) BenchMaxTokensBox.Text = profile.MaxTokens.ToString();
    }

    public sealed class BenchRow
    {
        public string 模型 { get; set; } = "";
        public string 首Token { get; set; } = "";
        public string 生成速率 { get; set; } = "";
        public string 每Token { get; set; } = "";
        public string Tokens { get; set; } = "";
        public string 官方口径 { get; set; } = "";
        public string 状态 { get; set; } = "";
    }

    public sealed class LoadRow
    {
        public string 模型 { get; set; } = "";
        public string 模式 { get; set; } = "";
        public string 并发 { get; set; } = "";
        public string 请求成功 { get; set; } = "";
        public string 成功率 { get; set; } = "";
        public string QPS { get; set; } = "";
        public string RPM { get; set; } = "";
        public string TPM { get; set; } = "";
        public string 输出TPM { get; set; } = "";
        public string 输出速率 { get; set; } = "";
        public string TTFT_P50 { get; set; } = "";
        public string TTFT_P90 { get; set; } = "";
        public string TTFT_P95 { get; set; } = "";
        public string TTFT_P99 { get; set; } = "";
        public string TPOT_P50 { get; set; } = "";
        public string 单请求速率 { get; set; } = "";
        public string TPS_P95 { get; set; } = "";
        public string TPS_P99 { get; set; } = "";
        public string 平均在途 { get; set; } = "";
        public string 时长_P90 { get; set; } = "";
        public string 限流 { get; set; } = "";
        public string 错误 { get; set; } = "";
    }

    public sealed class StressRow
    {
        public string 轮次 { get; set; } = "";
        public string 场景 { get; set; } = "";
        public string 分组 { get; set; } = "";
        public string 并发 { get; set; } = "";
        public string 成功总 { get; set; } = "";
        public string 错误率 { get; set; } = "";
        public string 平均 { get; set; } = "";
        public string P95 { get; set; } = "";
        public string TTFT_P50 { get; set; } = "";
        public string TTFT_P99 { get; set; } = "";
        public string 解码速率 { get; set; } = "";
    }

    private readonly ObservableCollection<ModelItem> _models = new();
    private List<string> _allModelNames = new();
    private readonly ObservableCollection<ScenarioItem> _scenarios = new();
    private CancellationTokenSource? _benchCts;
    private CancellationTokenSource? _stressCts;
    private CancellationTokenSource? _authCts;
    private AuthenticityReport? _authReport;
    private CancellationTokenSource? _genCts;

    private List<StreamResult>? _benchResults;
    private List<LevelResult>? _loadResults;
    private bool _benchViewIsLoad;
    private LoadOptions? _loadOptions;
    private string _loadStopReason = "";
    private DateTime _loadTime;
    private int _loadConcurrency = 16;
    private int _loadRounds = 1;
    private LatencyResult? _benchLatency;
    private string _benchPrompt = "";
    private string _benchSystem = "";
    private string _benchProfileName = "";
    private string _benchProfileDetail = "";
    private bool _benchAgent;
    private int _benchConcurrency = 1;
    private int _benchRepeat = 1;
    private int _benchMaxTokens = 1500;
    private DateTime _benchTime;
    private bool? _benchReasoningOn;
    private bool _benchOfficialReasoning;
    private string? _benchEffort;
    private string _benchReasoningLabel = "";
    private string _benchReasoningNote = "";
    private Dictionary<string, ModelCapability> _benchCapabilities = new(StringComparer.OrdinalIgnoreCase);
    private ModelCapability? _stressCapability;
    private Dictionary<string, CapabilityCacheEntry> _capabilityCache = new(StringComparer.OrdinalIgnoreCase);

    private List<StressScenarioResult> _stressResults = new();
    private StressSummary? _stressSummary;
    private List<PerfRow> _stressPerf = new();
    private bool _stressReasoningModel;
    private bool _stressReasoningOn;
    private bool _stressBudgetRaised;
    private string _stressReasoningBasis = "";
    private int _stressAutoBudget;
    private string _stressOverall = "";
    private string _stressModel = "";
    private string _stressProtocol = "";
    private int _stressRepeat = 1;
    private int _stressRounds = 1;
    private DateTime _stressTime;
    private int _stressMaxTokens;
    private ModelTier _stressTier = ModelTier.Standard;
    private ModelTier _stressEvalTier = ModelTier.Standard;
    private PerfBaseline? _stressBaseline;
    private string _stressBaselineKey = "";
    private Dictionary<string, PerfBaseline> _perfBaselines = new();
    private DateTime _stressStartedAt;
    private DateTime _benchStartedAt;

    private GenResult? _lastGenResult;
    private readonly List<GenResult> _genHistory = new();
    private string _apiKey = "";
    private bool _initializing = true;
    private List<string> _gatewayHistory = new();
    private List<string> _keyHistory = new();
    private bool _historyForApiKey;

    /// <summary>连接条历史记录下拉中的一行。</summary>
    public sealed class ConnectionHistoryItem
    {
        public string Value { get; init; } = "";
        public string Display { get; init; } = "";
    }

    public MainWindow()
    {
        InitializeComponent();
        // XAML 解析时 Checked 早于参数控件创建，初始化完成后按当前选中项应用一次视图
        BenchView_Changed(this, new RoutedEventArgs());
        NavTest.SelectedIndex = 0;
        // 可编辑 ComboBox 的 TextChanged 是内部事件，必须挂到 TextBoxBase 的路由事件上
        StressModelBox.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler((_, _) => UpdateOfficialLabel()));
        AssessmentMaxConcurrencyBox.AddHandler(
            System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
            new TextChangedEventHandler((_, _) => UpdateAssessmentEstimate()));
        var config = ConfigStore.Load();
        _capabilityCache = config.ModelCapabilityCache ?? new Dictionary<string, CapabilityCacheEntry>();
        ApiClient.RouteMode = string.IsNullOrWhiteSpace(config.RouteMode)
            ? (config.IntranetDirect ? "auto" : "proxy")
            : config.RouteMode;
        GatewayBox.Text = config.Gateway;
        ApiKeyBox.Password = config.ApiKey;
        _apiKey = config.ApiKey;
        _gatewayHistory = config.GatewayHistory ?? new();
        _keyHistory = config.ApiKeyHistory ?? new();
        ProtocolBox.SelectedIndex = config.Protocol == "anthropic" ? 1 : config.Protocol == "auto" ? 2 : 0;
        UpdateConnectionSummary();
        if (string.IsNullOrWhiteSpace(config.Gateway) || string.IsNullOrWhiteSpace(config.ApiKey))
            SetConnectionPanel(true);
        BenchConcurrencyBox.Text = config.BenchConcurrency.ToString();
        BenchRepeatBox.Text = config.BenchRepeat.ToString();
        BenchMaxTokensBox.Text = config.BenchMaxTokens.ToString();
        BenchLoadConcurrencyBox.Text = Math.Clamp(config.BenchLoadConcurrency, 1, 1024).ToString();
        BenchLoadRoundsBox.Text = Math.Clamp(config.BenchLoadRounds, 1, 10).ToString();
        BenchLoadModeBox.SelectedIndex = config.BenchLoadMode switch
        {
            "rate" => 1, "ladder" => 2, "burst" => 3, "mixed" => 4, _ => 0,
        };
        BenchLoadRateBox.Text = Math.Clamp(config.BenchLoadRate, 0.1, 1000).ToString("0.#");
        BenchBurstRampBox.Text = Math.Clamp(config.BenchBurstRamp, 0.1, 3600).ToString("0.#");
        BenchBurstHoldBox.Text = Math.Clamp(config.BenchBurstHold, 0.1, 3600).ToString("0.#");
        BenchLoadTotalBox.Text = Math.Clamp(config.BenchLoadTotal, 1, 5000).ToString();
        BenchLoadNonceBox.IsChecked = config.BenchLoadNonce;
        GenOutDirBox.Text = string.IsNullOrWhiteSpace(config.GenOutDir) ? ConfigStore.DefaultOutputDir : config.GenOutDir;
        GenPromptBox.Text = string.IsNullOrWhiteSpace(config.Prompt)
            ? GenService.RandomPrompt(false)
            : config.Prompt;
        BenchProfileBox.ItemsSource = BenchmarkService.Profiles;
        BenchProfileBox.SelectedIndex = 1;
        ApplyBenchProfile(BenchProfileBox.SelectedItem as BenchmarkService.BenchProfile
                          ?? BenchmarkService.DefaultProfile, setMaxTokens: true);

        GenSizeBox.ItemsSource = GenService.ImageSizes;
        GenSizeBox.SelectedIndex = 0;
        GenSecondsBox.ItemsSource = GenService.VideoSeconds;
        GenSecondsBox.SelectedIndex = 1;

        _perfBaselines = config.PerfBaselines ?? new Dictionary<string, PerfBaseline>();
        StressTierBox.ItemsSource = new[]
        {
            "自动识别", "极速档 · flash/lite/mini", "标准档", "旗舰档 · pro/plus/max",
            "验收标准 99.9%",
        };
        StressTierBox.SelectedIndex = 0;
        StressReasoningBox.ItemsSource = new[] { "关闭（默认）", "开启", "自动判断", "对标官方" };
        StressReasoningBox.SelectedIndex = (config.StressReasoningMode ?? "off").ToLowerInvariant() switch
        {
            "on" => 1,
            "auto" => 2,
            "official" => 3,
            _ => 0,
        };
        StressRoundsBox.Text = Math.Max(1, config.StressRounds).ToString();
        BenchReasoningBox.ItemsSource = new[] { "关闭（默认）", "开启", "按模型默认", "对标官方" };
        BenchReasoningBox.SelectedIndex = (config.BenchReasoningMode ?? "off").ToLowerInvariant() switch
        {
            "on" => 1,
            "auto" => 2,
            "official" => 3,
            _ => 0,
        };
        BenchReasoningBox.SelectionChanged += BenchReasoning_Changed;
        BenchEffortBox.ItemsSource = ReasoningControl.EffortOptions;
        BenchEffortBox.SelectedIndex =
            ReasoningControl.EffortOptionIndex((config.BenchReasoningEffort ?? "").ToLowerInvariant());
        UpdateBenchEffortState();
        _stressTier = StressService.ClassifyTier(config.Model ?? "");
        _stressEvalTier = _stressTier;
        UpdateStressBaselineLabel();

        foreach (var scenario in StressService.DefaultScenarios())
            _scenarios.Add(new ScenarioItem { Scenario = scenario, IsSelected = scenario.EnabledByDefault });
        UpdateModelSelectionLabel();
        UpdateScenarioSelectionLabel();

        BuildBenchGrid();
        BuildBenchLoadGrid();
        BuildStressGrid();
        BuildQuotaGrid();
        QuotaModelBox.ItemsSource = _models;
        QuotaModelBox.DisplayMemberPath = "Name";
        AssessmentModelBox.ItemsSource = _models;
        AssessmentModelBox.DisplayMemberPath = "Name";
        AssessmentProfileBox.ItemsSource = BenchmarkService.Profiles;
        AssessmentProfileBox.SelectedIndex = 1;

        if (!string.IsNullOrWhiteSpace(config.Model))
        {
            ChatModelBox.Text = config.Model;
            GenModelBox.Text = config.Model;
            StressModelBox.Text = config.Model;
            BenchLoadModelBox.Text = config.Model;
        }
        ApplyDefaultQuotaScenario();
        SampleAssets.EnsureAtExeDir();
        _initializing = false;
        if (MainTabs.SelectedIndex < 0)
        {
            NavTest.SelectedIndex = 0;
        }
        StatusBar.Text = "就绪";
        VersionText.Text = $"Token Lens v{ReportBrand.Version}";
        UpdateThemeGlyph();

        // 自检：--selftest-capabilities=<txt> 打印能力库解析结果（不联网）
        var capArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-capabilities="));
        if (capArg is not null)
        {
            var outPath = capArg["--selftest-capabilities=".Length..].Trim('"');
            var models = new[]
            {
                "k3.1-pro-highspeed", "k3", "kimi-k2.7", "deepseek-chat", "deepseek-reasoner",
                "glm-5.3", "glm-4.6", "qwen3.8-max", "gpt-5.2", "gpt-5", "o3-mini", "MEM-27B",
            };
            var lines = models.Select(m =>
            {
                var cap = ModelCapabilityRegistry.Resolve(m);
                var efforts = new[] { "low", "medium", "high", "max" }
                    .Select(l => $"{l}→{cap.MapEffort(l) ?? "-"}");
                return $"{m}\tid={cap.Id}\tmode={cap.Mode}\tcanDisable={cap.CanDisable}" +
                       $"\tdefaultOn={cap.DefaultOn?.ToString() ?? "?"}\tdefaultEffort={cap.DefaultEffort ?? "-"}" +
                       $"\tminOutput={cap.MinOutput}\t{string.Join(",", efforts)}";
            }).ToList();
            lines.Add($"routeMode: {ApiClient.RouteMode}（连接方式为实测选路，不再按内网 IP 硬编码）");
            try { File.WriteAllText(outPath, string.Join("\n", lines)); } catch { }
            Loaded += async (_, _) =>
            {
                await Task.Delay(120);
                Close();
            };
        }

        // 自检：--selftest-probe=<url>|<model>|<out> 对指定端点跑一次能力探测（可指向本地 mock）
        var probeArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-probe="));
        if (probeArg is not null)
        {
            var parts = probeArg["--selftest-probe=".Length..].Trim('"').Split('|');
            if (parts.Length >= 3)
            {
                var (probeUrl, probeModel, probeOut) = (parts[0], parts[1], parts[2]);
                Loaded += async (_, _) =>
                {
                    try
                    {
                        var hypothesis = ModelCapabilityRegistry.Resolve(probeModel);
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                        var entry = await CapabilityProbe.ProbeAsync(probeUrl, "", probeModel, "openai",
                            hypothesis, cts.Token);
                        File.WriteAllText(probeOut, entry is null
                            ? "PROBE FAILED (null)"
                            : $"mode={entry.Mode}\ndefaultOn={entry.DefaultOn}\n" +
                              $"disable={entry.DisableParam}={entry.DisableValue}\n" +
                              $"enable={entry.EnableParam}={entry.EnableValue}\n" +
                              $"minOutput={hypothesis.MinOutput}\nevidence={entry.Evidence}");
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(probeOut, "ERROR " + ex);
                    }
                    await Task.Delay(120);
                    Close();
                };
            }
        }

        // 自检：--selftest-auth=<url>|<model>|<out> 跑一遍掺水检测（可指向本地 mock）
        var authArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-auth="));
        if (authArg is not null)
        {
            var parts = authArg["--selftest-auth=".Length..].Trim('"').Split('|');
            if (parts.Length >= 3)
            {
                var (authUrl, authModel, authOut) = (parts[0], parts[1], parts[2]);
                Loaded += async (_, _) =>
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                        var report = await AuthenticityTest.RunAsync(authUrl, "", authModel,
                            "anthropic", null, cts.Token);
                        var lines = report.Checks.Select(c =>
                            $"{c.Name}\t{c.StatusText}\t{c.Summary}\n{c.Detail}\n");
                        File.WriteAllText(authOut,
                            $"model={report.Model}\nreturned={report.ReturnedModel}\n" +
                            $"elapsed={report.ElapsedMs}ms\n\n" + string.Join("\n", lines));
                        File.WriteAllText(authOut + ".html", Reports.AuthenticityHtml(report));
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(authOut, "ERROR " + ex);
                    }
                    await Task.Delay(120);
                    Close();
                };
            }
        }

        // 自检：--selftest-load=<url>|<model>|<并发>|<轮次>|<txt>[|<mode>|<rate>|<total>|<slo>|<nonce>]
        //   mode = fixed（默认）/ rate / ladder；rate/total 仅开环模式使用；slo 单位毫秒（默认 2000）
        var loadArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-load="));
        if (loadArg is not null)
        {
            var parts = loadArg["--selftest-load=".Length..].Trim('"').Split('|');
            if (parts.Length >= 5)
            {
                var (loadUrl, loadModel, loadOut) = (parts[0], parts[1], parts[4]);
                var loadConc = Math.Clamp(IntOf(parts[2], 16), 1, 1024);
                var loadRounds = Math.Clamp(IntOf(parts[3], 1), 1, 10);
                var loadMode = parts.Length > 5 ? parts[5].Trim().ToLowerInvariant() : "fixed";
                var loadRate = parts.Length > 6 && double.TryParse(parts[6].Trim(), out var r) ? r : 5;
                var loadTotal = Math.Clamp(parts.Length > 7 ? IntOf(parts[7], 64) : 64, 1, 5000);
                var loadSlo = Math.Clamp(parts.Length > 8 ? IntOf(parts[8], 2000) : 2000, 1, 600000);
                var loadNonce = !(parts.Length > 9 && parts[9].Trim() == "0");
                Loaded += async (_, _) =>
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));
                        var options = new LoadOptions
                        {
                            Mode = loadMode switch
                            {
                                "rate" => LoadMode.Rate,
                                "ladder" => LoadMode.Ladder,
                                "burst" => LoadMode.Burst,
                                "mixed" => LoadMode.Mixed,
                                _ => LoadMode.Fixed,
                            },
                            Concurrency = loadConc,
                            Rounds = loadRounds,
                            Rate = Math.Clamp(loadRate, 0.1, 1000),
                            TotalRequests = loadTotal,
                            RandomizePrompt = loadNonce,
                            TtftSloMs = loadSlo,
                            BurstRampSeconds = 10,
                            BurstHoldSeconds = 30,
                            BurstTargetRate = Math.Clamp(loadRate, 0.1, 1000),
                        };
                        var loadModels = loadModel.Split(',', StringSplitOptions.RemoveEmptyEntries |
                                                       StringSplitOptions.TrimEntries);
                        var outcome = await ConcurrencyService.RunAsync(loadUrl, "test-key",
                            loadModels.Length > 0 ? loadModels : new[] { loadModel }, "openai", options, false,
                            "请简要回答：1+1 等于几？", "", 128, null, cts.Token);
                        File.WriteAllText(loadOut,
                            (outcome.StopReason.Length > 0 ? $"stop={outcome.StopReason}\n" : "") +
                            string.Join("\n", outcome.Levels.Select(r =>
                                $"model={r.Model} mode={r.Mode} concurrency={r.Concurrency} rounds={r.Rounds} " +
                                $"rate={r.Rate?.ToString("0.##") ?? "-"} planned={r.Planned} success={r.Success} " +
                                $"success_rate={r.SuccessRate:F1}% qps={r.Qps:F2} rpm={r.SuccessRpm:F0} " +
                                $"tpm={r.Tpm?.ToString("F0") ?? "-"} out_tpm={r.OutputTpm?.ToString("F0") ?? "-"} " +
                                $"peak_rpm={r.PeakRpm:F0} peak_tpm={r.PeakTpm:F0} usage={r.UsageSamples}/{r.Success} " +
                                $"out_tps={r.OutputTps:F1} " +
                                $"ttft_p50={r.TtftP50:F0} ttft_p95={r.TtftP95:F0} ttft_p99={r.TtftP99:F0} " +
                                $"tpot={r.TpotP50:F1} throttled={r.Throttled} wall={r.WallMs:F0} " +
                                $"verdict={r.Verdict} errors={r.ErrorSummary}")));
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(loadOut, "ERROR " + ex);
                    }
                    await Task.Delay(120);
                    Close();
                };
            }
        }

        // 自检：--selftest-report=<out.html> 生成一份并发报告样例，用于检查表格排版
        var reportArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-report="));
        if (reportArg is not null)
        {
            var reportOut = reportArg["--selftest-report=".Length..].Trim('"');
            Loaded += async (_, _) =>
            {
                try
                {
                    var list = new List<LevelResult>();
                    foreach (var model in new[] { "deepseek/deepseek-v4.1-flash", "z-ai/glm-5.3-flash" })
                        foreach (var c in new[] { 1, 2, 4, 8, 16 })
                            list.Add(new LevelResult
                            {
                                Model = model, Mode = "自动阶梯", Concurrency = c, Rounds = 1,
                                Planned = c, Success = c, WallMs = 420 + c * 30,
                                Qps = c / 0.45, OutputTps = 40 + c * 25, OutputTokens = c * 200,
                                InputTokens = c * 120, UsageSamples = c,
                                PeakRpm = c * 60000.0 / (420 + c * 30) * 1.2,
                                PeakTpm = c * 320 * 60000.0 / (420 + c * 30) * 1.2,
                                PeakOutputTpm = c * 200 * 60000.0 / (420 + c * 30) * 1.2,
                                TtftP50 = 300 + c * 60, TtftP95 = 320 + c * 100, TtftP99 = 330 + c * 110,
                                TpotP50 = 25 + c * 0.5, TpsP50 = 35 - c * 0.5, TtftSloMs = 2000,
                                Samples = c,
                                GoodCount = c <= 2 ? c : c / 2, GoodQps = (c <= 2 ? c : c / 2) / 0.5,
                                Verdict = c <= 2 ? "正常" : c == 4 ? "超 SLO" : "严重超 SLO",
                            });
                    var options = new LoadOptions { Mode = LoadMode.Ladder, Concurrency = 16, TtftSloMs = 2000 };
                    File.WriteAllText(reportOut, Reports.ConcurrencyHtml("https://api.example.com/v1", "OpenAI 兼容",
                        options, 2048, "Coding 编码 · 4K", "开启；强度 默认", DateTime.Now, list, ""));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(reportOut, "ERROR " + ex);
                }
                await Task.Delay(120);
                Close();
            };
        }

        // 自检：--selftest-stress-report=<out.html> 生成一份深度压测报告样例，用于检查表格与分位样本门槛
        var stressRepArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-stress-report="));
        if (stressRepArg is not null)
        {
            var stressOut = stressRepArg["--selftest-stress-report=".Length..].Trim('"');
            Loaded += async (_, _) =>
            {
                try
                {
                    var scenarios = StressService.DefaultScenarios()
                        .Where(s => s.Group.Contains("并发") ||
                                    s.Key is "case_sse" or "case_long_8k" or "case_math" or "case_code" or "b1_sustained")
                        .ToList();
                    const int repeat = 5, rounds = 3;
                    var all = new List<StressScenarioResult>();
                    for (var round = 1; round <= rounds; round++)
                        foreach (var scenario in scenarios)
                        {
                            var n = scenario.Group.Contains("并发")
                                ? Math.Max(1, scenario.Concurrency) * repeat
                                : repeat;
                            var runs = Enumerable.Range(0, n).Select(i => new StreamResult
                            {
                                Model = "demo-model",
                                StatusCode = 200,
                                CompletedAt = (i + 1) * 0.5,
                                Ttft = 300 + round * 20 + i * 15,
                                Ttfa = 340 + round * 20 + i * 15,
                                Elapsed = 1600 + round * 30 + i * 20,
                                Tps = 1000.0 / (25 + i % 5), Tpot = 25 + i % 5, ItlMax = 40 + i % 10,
                                Tokens = 260, CompletionTokens = 260,
                                PromptTokens = scenario.InputTokens > 0 ? scenario.InputTokens : 800,
                                Output = new string('x', 260), ContentChars = 260, Chars = 260,
                            }).ToList();
                            var result = StressService.SummarizeScenario(scenario, runs,
                                30 + n, WorkloadSpecs.StandardOutput);
                            result.Round = round;
                            all.Add(result);
                        }
                    var summary = StressService.Summarize(all);
                    var (rows, overall) = StressService.Evaluate(summary, ModelTier.Standard);
                    File.WriteAllText(stressOut, Reports.StressHtml("demo-model", "https://api.example.com/v1",
                        "OpenAI 兼容", repeat, all, summary, rows, overall, ModelTier.Standard,
                        null, DateTime.Now, effectiveMaxTokens: 2048, rounds: rounds));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(stressOut, "ERROR " + ex);
                }
                await Task.Delay(120);
                Close();
            };
        }

        // 自检：--selftest-demo-reports=<dir> 生成基础性能 / 掺水 / 配额 / 多模态报告样例
        var demoDirArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-demo-reports="));
        if (demoDirArg is not null)
        {
            var demoDir = demoDirArg["--selftest-demo-reports=".Length..].Trim('"');
            Loaded += (_, _) =>
            {
                try
                {
                    Directory.CreateDirectory(demoDir);
                    var at = DateTime.Now;
                    var benchResults = new List<StreamResult>
                    {
                        new() { Model = "demo-fast", StatusCode = 200, Ttft = 420, Tps = 86, Tpot = 11.6, Tokens = 512, CompletionTokens = 512, ContentChars = 1200, Elapsed = 6200 },
                        new() { Model = "demo-balanced", StatusCode = 200, Ttft = 760, Tps = 58, Tpot = 17.2, Tokens = 512, CompletionTokens = 512, ContentChars = 1100, Elapsed = 9100 },
                        new() { Model = "demo-slow", StatusCode = 200, Ttft = 1450, Tps = 31, Tpot = 32.2, Tokens = 512, CompletionTokens = 512, ContentChars = 900, Elapsed = 16600 },
                    };
                    var latency = new LatencyResult
                    {
                        Probes = 10, Success = true, Avg = 38.2, Min = 24.1, Max = 72.8, Jitter = 8.6,
                        Samples = new List<double> { 31, 28, 35, 42, 39, 51, 33, 29, 45, 72 },
                    };
                    File.WriteAllText(Path.Combine(demoDir, "01-模型基础性能测试.html"),
                        Reports.BenchmarkHtml("https://demo.example/v1", "OpenAI 兼容", 3, 3, 1500, false,
                            latency, benchResults, "请用简体中文完成一份结构化分析，并输出 JSON 摘要。", "",
                            at, "标准负载 · 1K", "1K 输入 · 512 输出", "按模型默认"));

                    var auth = new AuthenticityReport
                    {
                        Model = "claude-demo", BaseUrl = "https://demo.example/v1",
                        Protocol = "Anthropic", ReturnedModel = "claude-3-5-sonnet", At = at, ElapsedMs = 1820,
                    };
                    auth.Checks.Add(new AuthCheckResult { Name = "响应格式", Status = AuthCheckStatus.Pass, Summary = "官方 Messages 结构", Detail = "type=message，id=msg_ 开头，usage 含 input/output_tokens。", Raw = "{\"type\":\"message\",\"id\":\"msg_demo\"}" });
                    auth.Checks.Add(new AuthCheckResult { Name = "提示缓存", Status = AuthCheckStatus.Warn, Summary = "第二次未读到相近 cache_read", Detail = "第一次有 cache_creation，第二次 cache_read 明显偏低，需复测。", Raw = "{\"usage\":{\"cache_read_input_tokens\":0}}" });
                    auth.Checks.Add(new AuthCheckResult { Name = "思考签名", Status = AuthCheckStatus.Pass, Summary = "签名校验通过", Detail = "原样回传通过，篡改一个字符被 400 拒绝。", Raw = "HTTP 400 invalid signature" });
                    File.WriteAllText(Path.Combine(demoDir, "05-模型掺水检测.html"), Reports.AuthenticityHtml(auth));

                    var rpmStages = new List<QuotaStageResult>
                    {
                        new() { Pressure = 2, Label = "2 req/s", Issued = 12, Success = 12, PeakRpm = 120, PeakTpm = 120000 },
                        new() { Pressure = 4, Label = "4 req/s", Issued = 16, Success = 13, Throttled = 3, PeakRpm = 240, PeakTpm = 240000 },
                    };
                    var quota = new QuotaOutcome
                    {
                        StartedAt = at.AddMinutes(-2), FinishedAt = at, TotalRequests = 28,
                        Options = new QuotaOptions { Dimensions = QuotaDimension.Rpm | QuotaDimension.Tpm | QuotaDimension.Concurrency },
                        Results = new List<QuotaDimensionResult>
                        {
                            new() { Dimension = QuotaDimension.Rpm, Stages = rpmStages, LastSuccessValue = 120, First429Value = 240, Count429 = 3, Behavior = QuotaThrottleBehavior.HardReject, RetryAfter = "2s", Note = "2 req/s 正常，4 req/s 开始 429。" },
                            new() { Dimension = QuotaDimension.Tpm, Stages = new List<QuotaStageResult> { new() { Pressure = 2, Label = "2 req/s", Issued = 12, Success = 12, PeakRpm = 120, PeakTpm = 120000 } }, LastSuccessValue = 120000, Note = "未触发 TPM 429。" },
                            new() { Dimension = QuotaDimension.Concurrency, Stages = new List<QuotaStageResult> { new() { Pressure = 16, Label = "16 路", Issued = 16, Success = 16 }, new() { Pressure = 32, Label = "32 路", Issued = 32, Success = 27, Throttled = 5 } }, LastSuccessValue = 16, First429Value = 32, Count429 = 5, Behavior = QuotaThrottleBehavior.Queue, RetryAfter = "30s", Note = "16 路正常，32 路出现排队和 429。" },
                        },
                        Timeline = new List<QuotaTimelineEntry>
                        {
                            new(3, QuotaDimension.Rpm, "2 req/s", "12/12 成功", 200, 820),
                            new(9, QuotaDimension.Rpm, "4 req/s", "429×3", 429, 35),
                            new(15, QuotaDimension.Concurrency, "16 路", "16/16 成功", 200, 1200),
                            new(21, QuotaDimension.Concurrency, "32 路", "429×5", 429, 900),
                        },
                        SafeEnvelope = new QuotaSafeEnvelope { RecommendedRpm = 84, RecommendedTpm = 84000, RecommendedConcurrency = 11, Factor = 0.7 },
                    };
                    File.WriteAllText(Path.Combine(demoDir, "06-配额与限流探测.html"),
                        QuotaReport.Html(quota, "https://demo.example/v1", "demo-model", "Anthropic", at));

                    var mediaDir = Path.Combine(Directory.GetCurrentDirectory(), "assets", "demo-gen");
                    var gen = new List<GenResult>();
                    foreach (var file in Directory.Exists(mediaDir)
                                 ? Directory.GetFiles(mediaDir, "*.png").Take(2)
                                 : Array.Empty<string>())
                        gen.Add(new GenResult { Kind = "image", Model = "demo-image", Ok = true, ElapsedMs = 8200, Files = new() { file }, Prompt = "一张未来城市夜景，霓虹与雨水反射", Size = "1024x1024", At = at });
                    gen.Add(new GenResult { Kind = "image", Model = "demo-image", Ok = false, StatusCode = 429, Error = "rate limit exceeded", Prompt = "一张未来城市夜景，霓虹与雨水反射", Size = "1024x1024", At = at });
                    File.WriteAllText(Path.Combine(demoDir, "07-多模态生成对比.html"), Reports.GenCompareHtml("https://demo.example/v1", gen, at));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.Combine(demoDir, "ERROR.txt"), ex.ToString());
                }
                Close();
            };
        }

        // 自检：--selftest-quota=<url>|<model>|<out.html> 跑一次 RPM 配额探测
        var quotaArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-quota="));
        if (quotaArg is not null)
        {
            var qp = quotaArg["--selftest-quota=".Length..].Trim('"').Split('|');
            if (qp.Length >= 3)
            {
                Loaded += async (_, _) =>
                {
                    try
                    {
                        var options = new QuotaOptions
                        {
                            Dimensions = QuotaDimension.Rpm,
                            MaxRequestsPerProbe = 12,
                            StartRate = 2,
                            MaxRate = 8,
                            RampHoldSeconds = 2,
                            CooldownMs = 100,
                            StopOnFirst429 = false,
                        };
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                        var outcome = await QuotaService.RunAsync(qp[0], "test-key", qp[1], "openai",
                            options, null, cts.Token);
                        File.WriteAllText(qp[2], outcome.Error is { Length: > 0 }
                            ? "ERROR " + outcome.Error
                            : QuotaReport.Html(outcome, qp[0], qp[1], "openai", DateTime.Now));
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(qp[2], "ERROR " + ex);
                    }
                    await Task.Delay(120);
                    Close();
                };
            }
        }

        // 自检：--selftest-assessment=<out.html> 生成模型服务能力评估样例
        var assessArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-assessment="));
        if (assessArg is not null)
        {
            var assessOut = assessArg["--selftest-assessment=".Length..].Trim('"');
            Loaded += async (_, _) =>
            {
                try
                {
                    var levels = new List<LevelResult>();
                    foreach (var c in new[] { 1, 8, 32, 64 })
                        levels.Add(new LevelResult
                        {
                            Model = "demo-model", Mode = "自动阶梯", Concurrency = c, Rounds = 1,
                            Planned = c * 3, Success = c * 3, WallMs = 6000 + c * 50,
                            Qps = c * 3 / 6.0,
                            InputTokens = c * 3 * 800L, OutputTokens = c * 3 * 16L, UsageSamples = c * 3,
                            OutputTps = 16 * c * 3 / 6.0, Samples = c * 3,
                            TtftP50 = 350 + c * 10, TtftP95 = 380 + c * 30, TpotP50 = 12, TpsP50 = 60 - c * 0.1,
                            TpsP95 = 55, AvgInflight = c * 0.6, DurationP90 = 500 + c * 10,
                            TtftSloMs = 2000, GoodCount = c <= 32 ? c * 3 : c * 3 / 2,
                            GoodQps = (c <= 32 ? c * 3 : c * 3 / 2) / 6.0,
                            OutputLenP50 = 16, OutputLenP90 = 20, OutputLenP99 = 24, OutputLenMax = 32,
                            Strict = new StrictMetrics(
                                30, 40, 50, 350, 400, 450,
                                12, 15, 18, 500, 600, 700,
                                100, 900, 50, 500, 600, 700,
                                450, 550, 650, 500, 600, 700,
                                300, 500, 50, 40, 50, 60,
                                50, 60, 70, 8),
                        });
                    var quota = new AssessmentQuotaSnapshot(3000, 200000, 180000, 20000, 48);
                    var assessment = ServiceAssessmentService.Build(
                        "https://api.example.com/v1", "demo-model", "OpenAI 兼容", DateTime.Now, levels, quota,
                        null, 0.7, 1000, 23_000_000, null, 0, 1.0, "自动（轻量 / 日常 / 重度）", "",
                        "内置场景命中率（默认）", 0, 0.1, 0,
                        "标准负载 · 32K", 32000, 4096,
                        new[]
                        {
                            new AssessmentBucket("1k", "1K 档", 1024, 512,
                                levels.Select(l => l with { InputTokens = l.Success * 1024L }).ToList(),
                                levels[^1], null, null, "", 44.8, 1000, 23_000_000, 50000, 1000),
                            new AssessmentBucket("32k", "32K 档", 32000, 4096,
                                levels, levels[^1], null, null, "", 44.8, 1000, 23_000_000, 50000, 1000),
                        }, true);
                    File.WriteAllText(assessOut, ServiceAssessmentReport.Html(assessment));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(assessOut, "ERROR " + ex);
                }
                await Task.Delay(120);
                Close();
            };
        }

        // 自检：--selftest-calc=<out.html> 生成成本与容量测算样例
        var calcArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-calc="));
        if (calcArg is not null)
        {
            var calcOut = calcArg["--selftest-calc=".Length..].Trim('"');
            Loaded += async (_, _) =>
            {
                try
                {
                    var costInputs = new CostInputs
                    {
                        InputPricePerM = 2, OutputPricePerM = 8, CachePricePerM = 0.2m,
                        SellInputPerM = 3, SellOutputPerM = 12, SellCachePerM = 0.3m,
                        InputTokensPerRequest = 160_000, OutputTokensPerRequest = 4_000,
                        CacheHitRate = 0.6, RequestsPerMonth = 1_000_000,
                    };
                    var oversellInputs = new OversellInputs
                    {
                        PoolTpm = 30_000_000, PoolRpm = 10_000, PoolConcurrency = 500,
                        CustomerPeakTpm = 20_000_000, CustomerPeakRpm = 250, CustomerPeakConcurrency = 25,
                        CustomerCount = 1, CoincidenceFactor = 0.7,
                    };
                    var capacityInputs = new CapacityInputs
                    {
                        Users = 3000, StreamsPerUser = 2, InputTokens = 160_000, OutputTokens = 4000,
                        SingleStreamTps = 70, AvgRequestSeconds = 300, MeasuredAggregateTpsPerInstance = 2000,
                    };
                    File.WriteAllText(calcOut, CalculatorReport.Html(
                        costInputs, CalculatorService.EstimateCost(costInputs),
                        null, null,
                        oversellInputs, CalculatorService.EstimateOversell(oversellInputs),
                        capacityInputs, CalculatorService.EstimateCapacity(capacityInputs)));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(calcOut, "ERROR " + ex);
                }
                await Task.Delay(120);
                Close();
            };
        }

        // 自检：--selftest-route=<url>|<txt> 打印自动选路与路由诊断后退出
        var routeArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-route="));
        if (routeArg is not null)
        {
            var parts = routeArg["--selftest-route=".Length..].Trim('"').Split('|');
            if (parts.Length >= 2)
            {
                var (routeUrl, routeOut) = (parts[0], parts[1]);
                Loaded += async (_, _) =>
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                        var text = await ApiClient.DiagnoseAsync(new Uri(routeUrl), cts.Token);
                        string fetch;
                        try
                        {
                            var models = await ApiClient.FetchModelsAsync(routeUrl, "test-key", "openai", cts.Token);
                            fetch = $"拉取模型：成功，{models.Count} 个（{string.Join(", ", models.Take(3))}）";
                        }
                        catch (Exception ex)
                        {
                            fetch = "拉取模型：失败 " + ex.Message;
                        }
                        File.WriteAllText(routeOut, text + "\n\n" + fetch);
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(routeOut, "ERROR " + ex);
                    }
                    await Task.Delay(120);
                    Close();
                };
            }
        }

        // 自检：--selftest-refresh=<txt> 走一遍「拉取模型」的完整数据链路后退出
        var selftestArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a.StartsWith("--selftest-refresh="));
        if (selftestArg is null)
        {
            if (capArg is null && probeArg is null && authArg is null && routeArg is null && loadArg is null)
                Loaded += async (_, _) => await AutoLoadModelsAsync();
        }
        else
        {
            var outPath = selftestArg["--selftest-refresh=".Length..].Trim('"');
            Loaded += async (_, _) =>
            {
                try
                {
                    var models = await ApiClient.FetchModelsAsync(Gateway, ApiKeyBox.Password, ResolvedProtocol);
                    LoadModels(models, alignSelection: true);
                    var items = ChatModelBox.Items.Cast<object>().Select(x => x?.ToString() ?? "").ToList();
                    File.WriteAllText(outPath,
                        $"fetched={models.Count}\nchatItems={items.Count}\ntext={ChatModelBox.Text}\n" +
                        string.Join("\n", items));
                }
                catch (Exception ex)
                {
                    File.WriteAllText(outPath, "ERROR " + ex.Message);
                }
                Close();
            };
        }
        SourceInitialized += (_, _) => ApplyBackdrop();
        StateChanged += (_, _) => UpdateMaxGlyph();
        ThemeManager.Changed += (_, _) =>
        {
            ApplyBackdrop();
            UpdateThemeGlyph();
        };

        var tabArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--tab="));
        if (tabArg is not null)
        {
            var raw = tabArg[6..];
            var loadView = raw.EndsWith(":load", StringComparison.OrdinalIgnoreCase);
            var indexText = loadView ? raw[..raw.IndexOf(':')] : raw;
            if (int.TryParse(indexText, out var index) && index >= 0 && index < MainTabs.Items.Count)
            {
                MainTabs.SelectedIndex = index;
                if (index == 2)
                {
                    if (loadView) BenchViewLoadButton.IsChecked = true;
                    else BenchViewBasicButton.IsChecked = true;
                }
                SelectNavForTab(index);
                if (index == 8) LoadHistory();
            }
        }

        // 自检/自动化：导出内置示例素材后直接退出
        var sampleArg = Environment.GetCommandLineArgs()
            .FirstOrDefault(a => a == "--export-samples" || a.StartsWith("--export-samples="));
        if (sampleArg is not null)
        {
            var sampleDir = sampleArg.StartsWith("--export-samples=", StringComparison.Ordinal)
                ? sampleArg["--export-samples=".Length..].Trim('"')
                : null;
            try { SampleAssets.Export(string.IsNullOrWhiteSpace(sampleDir) ? null : sampleDir); } catch { }
            Environment.Exit(0);
        }

        // 设计走查用：--shot=<png 路径> 渲染界面截图后自动退出
        // 配合 --dialog=models|scenarios 可截取选择弹窗
        var shotArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--shot="));
        var dialogArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--dialog="));
        if (shotArg is not null)
        {
            var path = shotArg[7..].Trim('"');
            Loaded += async (_, _) =>
            {
                await Task.Delay(900);
                try
                {
                    if (dialogArg == "--dialog=models")
                    {
                        var dlg = new ModelPickerWindow(_models) { Owner = this };
                        dlg.Show();
                        await Task.Delay(600);
                        CaptureElementToFile(path, dlg.DialogRoot);
                        dlg.Close();
                    }
                    else if (dialogArg == "--dialog=scenarios")
                    {
                        var dlg = new ScenarioPickerWindow(_scenarios) { Owner = this };
                        dlg.Show();
                        await Task.Delay(600);
                        CaptureElementToFile(path, dlg.DialogRoot);
                        dlg.Close();
                    }
                    else if (dialogArg is "--dialog=help-bench" or "--dialog=help-stress")
                    {
                        var dlg = dialogArg == "--dialog=help-bench"
                            ? new HelpDialog("指标说明 · 快速摸底", MetricGlossary.BenchmarkHelp, this)
                            : new HelpDialog("指标说明 · 场景与容量", MetricGlossary.StressHelp, this);
                        dlg.Show();
                        await Task.Delay(600);
                        CaptureElementToFile(path, dlg.DialogRoot);
                        dlg.Close();
                    }
                    else if (dialogArg == "--dialog=connection")
                    {
                        SetConnectionPanel(true);
                        await Task.Delay(300);
                        CaptureToFile(path);
                    }
                    else if (dialogArg == "--dialog=history")
                    {
                        GatewayHistory_Click(GatewayHistoryButton, new RoutedEventArgs());
                        await Task.Delay(500);
                        if (ConnectionHistoryPopup.Child is FrameworkElement historyRoot)
                            CaptureElementToFile(path, historyRoot);
                        ConnectionHistoryPopup.IsOpen = false;
                    }
                    else
                    {
                        CaptureToFile(path);
                    }
                }
                catch { /* 忽略截图失败 */ }
                Close();
            };
        }
    }

    private void CaptureToFile(string path) => CaptureElementToFile(path, RootBorder);

    private void CaptureElementToFile(string path, FrameworkElement root)
    {
        var scale = VisualTreeHelper.GetDpi(root);
        var w = (int)Math.Ceiling(root.ActualWidth * scale.DpiScaleX);
        var h = (int)Math.Ceiling(root.ActualHeight * scale.DpiScaleY);
        var bmp = new RenderTargetBitmap(w, h, 96 * scale.DpiScaleX, 96 * scale.DpiScaleY, PixelFormats.Pbgra32);
        // 先在实色底上打底，再叠加窗口视觉，避免半透明毛玻璃底色导致 PNG 偏色
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            dc.DrawRectangle((Brush)FindResource("BgBrush"), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        bmp.Render(dv);
        bmp.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }
    }

    // ------------------------------------------------------------------ 标题栏 / 背景
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>按当前主题设置 Mica 底色与深浅标题栏；不支持 Mica 的系统回退为纯色。</summary>
    private void ApplyBackdrop()
    {
        try
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            // DWMWA_USE_IMMERSIVE_DARK_MODE = 20，让 Mica 跟随当前主题明暗
            var dark = ThemeManager.IsDark ? 1 : 0;
            DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));

            // DWMWA_SYSTEMBACKDROP_TYPE = 38，2 = Mica
            var mica = 2;
            var ok = DwmSetWindowAttribute(handle, 38, ref mica, sizeof(int)) == 0;
            RootBorder.Background = (Brush)FindResource(ok
                ? ThemeManager.IsDark ? "TintDarkBrush" : "TintLightBrush"
                : "BgBrush");
        }
        catch
        {
            RootBorder.Background = (Brush)FindResource("BgBrush");
        }
    }

    // ------------------------------------------------------------------ 主题
    private void ToggleTheme_Click(object sender, RoutedEventArgs e)
    {
        ThemeManager.Apply(ThemeManager.IsDark ? ThemeManager.ModeLight : ThemeManager.ModeDark);
        UpdateThemeGlyph();
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不阻断切换 */ }
    }

    /// <summary>标题栏按钮显示的是「点击后会切换到的模式」。</summary>
    private void UpdateThemeGlyph() =>
        ThemeGlyph.Text = ThemeManager.IsDark ? "" : "";

    private void UpdateMaxGlyph() =>
        MaxGlyph.Text = WindowState == WindowState.Maximized ? "" : "";

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private bool _navSyncing;

    private void SelectNavForTab(int index)
    {
        var tag = index == 2 && _benchViewIsLoad ? "2:load" : index.ToString();
        foreach (var list in new[] { NavEval, NavExperience, NavTest, NavCapacity, NavHistory })
        {
            foreach (var item in list.Items.OfType<ListBoxItem>())
            {
                if (!string.Equals(item.Tag?.ToString(), tag, StringComparison.Ordinal)) continue;
                _navSyncing = true;
                list.SelectedItem = item;
                foreach (var other in new[] { NavEval, NavExperience, NavTest, NavCapacity, NavHistory })
                    if (!ReferenceEquals(other, list)) other.SelectedItem = null;
                _navSyncing = false;
                return;
            }
        }
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_navSyncing) return;
        if (sender is not ListBox list || list.SelectedItem is not ListBoxItem item) return;
        _navSyncing = true;
        foreach (var other in new[] { NavEval, NavExperience, NavTest, NavCapacity, NavHistory })
            if (!ReferenceEquals(other, list)) other.SelectedItem = null;
        _navSyncing = false;

        var tag = item.Tag?.ToString() ?? "";
        var loadView = tag.EndsWith(":load", StringComparison.OrdinalIgnoreCase);
        var indexText = loadView ? tag[..tag.IndexOf(':')] : tag;
        if (!int.TryParse(indexText, out var index) || MainTabs is null) return;
        MainTabs.SelectedIndex = index;
        if (index == 2)
        {
            if (loadView) BenchViewLoadButton.IsChecked = true;
            else BenchViewBasicButton.IsChecked = true;
        }
        if (index == 8) LoadHistory();
    }

    private void ToggleBenchAdvanced_Click(object sender, RoutedEventArgs e)
    {
        var show = BenchAdvancedRow.Visibility != Visibility.Visible;
        BenchAdvancedRow.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        BenchAdvancedToggle.Content = show ? "收起高级参数 ▴" : "高级参数 ▾";
    }

    // ------------------------------------------------------------------ 基础
    private void OpenExportMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ToggleConnectionPanel_Click(object sender, RoutedEventArgs e)
        => SetConnectionPanel(ConnectionPanelHost.Visibility != Visibility.Visible);

    private void SetConnectionPanel(bool show)
    {
        ConnectionPanelHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ConnectionFieldsPanel.Visibility = Visibility.Visible;
    }

    private void ConnectionField_Changed(object sender, RoutedEventArgs e)
        => UpdateConnectionSummary();

    private async void SaveConnection_Click(object sender, RoutedEventArgs e)
    {
        UpdateConnectionSummary();
        try
        {
            ConfigStore.Save(CollectConfig());
            StatusBar.Text = "连接配置已保存";
            if (SaveConnectionButton is not null)
            {
                SaveConnectionButton.Content = "已保存";
                await Task.Delay(1500);
                if (SaveConnectionButton is not null && IsLoaded)
                    SaveConnectionButton.Content = "保存";
            }
        }
        catch (Exception ex)
        {
            StatusBar.Text = "连接配置保存失败";
            MessageBox.Show(this, $"保存连接配置失败：{ex.Message}", "保存失败",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateConnectionSummary()
    {
        if (ConnectionSummary is null || GatewayBox is null || ApiKeyBox is null || ProtocolBox is null)
            return;
        var gateway = GatewayBox.Text.Trim();
        var protocol = ProtocolBox.SelectedIndex switch
        {
            1 => "Anthropic",
            2 => "自动识别",
            _ => "OpenAI 兼容",
        };
        var hasKey = ApiKeyBox.Password.Length > 0;
        var host = gateway;
        if (Uri.TryCreate(ApiClient.NormalizeBase(gateway), UriKind.Absolute, out var uri))
            host = uri.Host;
        if (string.IsNullOrWhiteSpace(gateway))
        {
            ConnectionSummary.Text = "未配置连接";
            ConnectionHint.Text = "点击右侧配置端点与 API Key";
        }
        else
        {
            ConnectionSummary.Text = string.IsNullOrWhiteSpace(host) ? gateway : host;
            ConnectionHint.Text = $"{protocol} · {(hasKey ? "API Key 已配置" : "缺少 API Key")}";
        }
        ConnectionDot.Fill = (Brush)FindResource(
            !string.IsNullOrWhiteSpace(gateway) && hasKey ? "OkBrush" : "WarnBrush");
    }

    private string Gateway => GatewayBox.Text.Trim();
    private string Protocol => ProtocolBox.SelectedIndex switch
    {
        1 => "anthropic",
        2 => "auto",
        _ => "openai",
    };
    private string ResolvedProtocol => Protocol == "anthropic" ? "anthropic" : "openai";
    private string ProtocolLabel => Protocol == "anthropic" ? "Anthropic" : Protocol == "auto" ? "自动识别" : "OpenAI 兼容";

    // ------------------------------------------------------------------ 连接信息历史
    private void GatewayHistory_Click(object sender, RoutedEventArgs e)
        => ShowConnectionHistory(forApiKey: false, (Button)sender);

    private void ApiKeyHistory_Click(object sender, RoutedEventArgs e)
        => ShowConnectionHistory(forApiKey: true, (Button)sender);

    private void ShowConnectionHistory(bool forApiKey, Button anchor)
    {
        _historyForApiKey = forApiKey;
        var current = forApiKey ? ApiKeyBox.Password : GatewayBox.Text.Trim();
        var merged = MergeHistory(forApiKey ? _keyHistory : _gatewayHistory, current,
            forApiKey ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        if (forApiKey) _keyHistory = merged;
        else _gatewayHistory = merged;

        ConnectionHistoryTitle.Text = forApiKey
            ? "API Key 历史（仅保存在本机，列表中只显示首尾字符）"
            : "Base URL 历史";
        var items = merged.Select(v => new ConnectionHistoryItem
        {
            Value = v,
            Display = forApiKey ? MaskKey(v) : v,
        }).ToList();
        ConnectionHistoryList.ItemsSource = items;
        ConnectionHistoryList.SelectedItem = null;
        var empty = items.Count == 0;
        ConnectionHistoryList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        ConnectionHistoryEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ConnectionHistoryPopup.PlacementTarget = anchor;
        ConnectionHistoryPopup.IsOpen = true;
    }

    private void ConnectionHistory_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (ConnectionHistoryList.SelectedItem is not ConnectionHistoryItem item) return;
        if (_historyForApiKey)
        {
            ApiKeyBox.Password = item.Value;
            _apiKey = item.Value;
        }
        else
        {
            GatewayBox.Text = item.Value;
        }
        ConnectionHistoryPopup.IsOpen = false;
        ConnectionHistoryList.SelectedItem = null;
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响使用 */ }
    }

    private void DeleteHistory_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: ConnectionHistoryItem item }) return;
        if (_historyForApiKey)
        {
            _keyHistory.RemoveAll(v => string.Equals(v, item.Value, StringComparison.Ordinal));
            if (string.Equals(ApiKeyBox.Password, item.Value, StringComparison.Ordinal))
            {
                ApiKeyBox.Password = "";
                _apiKey = "";
            }
        }
        else
        {
            _gatewayHistory.RemoveAll(v =>
                string.Equals(v, item.Value, StringComparison.OrdinalIgnoreCase));
            if (string.Equals(GatewayBox.Text.Trim(), item.Value, StringComparison.OrdinalIgnoreCase))
                GatewayBox.Text = "";
        }
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响使用 */ }
        ShowConnectionHistory(_historyForApiKey, _historyForApiKey ? ApiKeyHistoryButton : GatewayHistoryButton);
    }

    /// <summary>历史里的 Key 只显示首尾 4 位，避免整串密钥出现在屏幕上。</summary>
    private static string MaskKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return "（空）";
        if (key.Length <= 10) return "••••" + key[^Math.Min(4, key.Length)..];
        return key[..4] + "••••••••" + key[^4..];
    }

    private static int IntOf(TextBox box, int fallback = 0) =>
        int.TryParse(box.Text.Trim(), out var value) ? value : fallback;

    private static int IntOf(string? text, int fallback = 0) =>
        int.TryParse((text ?? "").Trim(), out var value) ? value : fallback;

    private static string Save(Window owner, string title, string filter, string defaultName)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = defaultName };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : "";
    }

    private void SetBusy(bool busy, string message)
    {
        BenchStartButton.IsEnabled = !busy;
        BenchStopButton.IsEnabled = busy;
        StressStartButton.IsEnabled = !busy;
        StressStopButton.IsEnabled = busy;
        GenStartButton.IsEnabled = !busy;
        GenStopButton.IsEnabled = busy;
        StatusBar.Text = message;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        try { ConfigStore.Save(CollectConfig()); } catch { /* 关闭时保存失败不阻断退出 */ }
        base.OnClosing(e);
    }

    private ApiConfig CollectConfig() => new()
    {
        Gateway = Gateway,
        ApiKey = ApiKeyBox.Password,
        Model = new[] { ChatModelBox.Text.Trim(), StressModelBox.Text.Trim(), GenModelBox.Text.Trim() }
            .FirstOrDefault(m => m.Length > 0) ?? "",
        Prompt = GenPromptBox.Text.Trim(),
        Protocol = Protocol,
        BenchConcurrency = Math.Max(1, IntOf(BenchConcurrencyBox, 3)),
        BenchLoadConcurrency = Math.Clamp(IntOf(BenchLoadConcurrencyBox.Text, 16), 1, 1024),
        BenchLoadRounds = Math.Clamp(IntOf(BenchLoadRoundsBox, 1), 1, 10),
        BenchLoadMode = BenchLoadModeBox.SelectedIndex switch
        {
            1 => "rate", 2 => "ladder", 3 => "burst", 4 => "mixed", _ => "fixed",
        },
        BenchBurstRamp = double.TryParse(BenchBurstRampBox.Text.Trim(), out var burstRamp) ? burstRamp : 10,
        BenchBurstHold = double.TryParse(BenchBurstHoldBox.Text.Trim(), out var burstHold) ? burstHold : 60,
        BenchLoadRate = double.TryParse(BenchLoadRateBox.Text.Trim(), out var loadRate) ? loadRate : 5,
        BenchLoadTotal = Math.Clamp(IntOf(BenchLoadTotalBox, 64), 1, 5000),
        BenchLoadNonce = BenchLoadNonceBox.IsChecked == true,
        BenchRepeat = Math.Max(1, IntOf(BenchRepeatBox, 3)),
        BenchMaxTokens = Math.Max(16, IntOf(BenchMaxTokensBox, 1500)),
        StressReasoningMode = StressReasoningBox.SelectedIndex switch { 1 => "on", 2 => "auto", 3 => "official", _ => "off" },
        BenchReasoningMode = BenchReasoningBox.SelectedIndex switch { 1 => "on", 2 => "auto", 3 => "official", _ => "off" },
        StressRounds = Math.Max(1, IntOf(StressRoundsBox, 3)),
        GenMode = VideoRadio.IsChecked == true ? "video" : "image",
        GenSize = GenSizeBox.Text,
        GenCount = Math.Max(1, IntOf(GenCountBox, 1)),
        GenSeconds = GenSecondsBox.SelectedItem is int seconds ? seconds : 5,
        GenOutDir = GenOutDirBox.Text.Trim(),
        Theme = ThemeManager.Mode,
        PerfBaselines = _perfBaselines,
        GatewayHistory = MergeHistory(_gatewayHistory, Gateway, StringComparer.OrdinalIgnoreCase),
        ApiKeyHistory = MergeHistory(_keyHistory, ApiKeyBox.Password, StringComparer.Ordinal),
        ModelCapabilityCache = _capabilityCache,
        RouteMode = ApiClient.RouteMode,
        IntranetDirect = true,
    };

    /// <summary>把当前值插到历史最前面，去重并只保留最近 10 条。</summary>
    private static List<string> MergeHistory(IEnumerable<string> history, string value,
        StringComparer comparer, int max = 10)
    {
        var list = history.Where(v => !string.IsNullOrWhiteSpace(v)).ToList();
        var trimmed = (value ?? "").Trim();
        if (trimmed.Length > 0)
        {
            list.RemoveAll(v => comparer.Equals(v, trimmed));
            list.Insert(0, trimmed);
        }
        return list.Take(max).ToList();
    }

    private void CopyChatOutput_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ChatOutputBox.Text)) return;
        try { Clipboard.SetText(ChatOutputBox.Text); StatusBar.Text = "已复制模型输出"; }
        catch { StatusBar.Text = "复制失败"; }
    }

    private void CopyGenLog_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(GenLogBox.Text)) return;
        try { Clipboard.SetText(GenLogBox.Text); StatusBar.Text = "已复制运行日志"; }
        catch { StatusBar.Text = "复制失败"; }
    }

    // ------------------------------------------------------------------ 多模态对话
    private void BrowseChatFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择文件（可取消后发送纯文本）",
            Filter = "支持的文件|*.mp4;*.mov;*.avi;*.mkv;*.webm;*.flv;*.wmv;*.m4v;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.wma;*.amr;*.txt;*.md;*.json;*.csv;*.log;*.xml;*.yaml;*.yml|所有文件|*.*",
        };
        if (Directory.Exists(SampleAssets.ExeSamplesDir))
            dialog.InitialDirectory = SampleAssets.ExeSamplesDir;
        if (dialog.ShowDialog(this) == true)
            ChatFileBox.Text = dialog.FileName;
    }

    private void ClearChat_Click(object sender, RoutedEventArgs e) => ChatOutputBox.Clear();

    private async void SendChat_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }
        if (string.IsNullOrWhiteSpace(ApiKeyBox.Password))
        {
            MessageBox.Show(this, "请填写 API Key", "参数错误");
            return;
        }
        var model = ChatModelBox.Text.Trim() is { Length: > 0 } m ? m : GenModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, "请填写模型", "参数错误");
            return;
        }

        ChatOutputBox.Clear();
        ChatStatus.Text = "正在请求…";
        try
        {
            var (messages, system) = BuildChatMessages(ChatPromptBox.Text, ChatFileBox.Text);
            var result = await ApiClient.StreamChatAsync(Gateway, ApiKeyBox.Password, model,
                ResolvedProtocol, messages, system, 2000, 180);
            if (result.Ok)
            {
                ChatOutputBox.Text = result.Output;
                ChatStatus.Text = $"完成 · TTFT {result.Ttft:F0} ms · {result.Tokens} tokens · " +
                                  $"{result.Tps:F1} tok/s · {result.Elapsed / 1000:F2} s";
            }
            else
            {
                ChatStatus.Text = "请求失败";
                ChatOutputBox.Text = result.Error ?? "未知错误";
            }
        }
        catch (Exception ex)
        {
            ChatStatus.Text = "请求失败";
            ChatOutputBox.Text = ex.Message;
        }
    }

    private (JsonArray Messages, string System) BuildChatMessages(string prompt, string path)
        => MultimodalPayload.BuildMessages(prompt, path, ResolvedProtocol);

    // ------------------------------------------------------------------ 模型列表
    private async void RefreshModels_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }
        ApiClient.InvalidateRoutes();
        StatusBar.Text = "正在拉取模型列表…";
        try
        {
            var models = await ApiClient.FetchModelsAsync(Gateway, ApiKeyBox.Password, ResolvedProtocol);
            // 手动刷新以服务端列表为准：当前选中项若已不在新列表里，自动换成本类别的默认模型
            var switched = LoadModels(models, alignSelection: true);
            StatusBar.Text = $"已加载 {models.Count} 个模型" +
                             $"（对话 {ChatModelBox.Items.Count} · 文生图 {ModelCountOf(ModelKind.Image)} · 文生视频 {ModelCountOf(ModelKind.Video)}）" +
                             (switched ? "；原选中模型不在新列表，已自动切换" : "");
            try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响拉取 */ }
        }
        catch (Exception ex)
        {
            StatusBar.Text = "拉取模型失败";
            MessageBox.Show(this, await NetworkErrorHintAsync(ex), "拉取模型失败",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>连接失败时给实测诊断，而不是让用户自己猜或改配置。</summary>
    private async Task<string> NetworkErrorHintAsync(Exception ex)
    {
        var message = ex.Message;
        if (!Uri.TryCreate(Gateway, UriKind.Absolute, out var uri))
            return message;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var diagnosis = await ApiClient.DiagnoseAsync(uri, cts.Token);
            return message + "\n\n" + diagnosis;
        }
        catch
        {
            return message;
        }
    }

    private async Task AutoLoadModelsAsync()
    {
        if (_allModelNames.Count > 0) return;
        if (string.IsNullOrWhiteSpace(Gateway) || string.IsNullOrWhiteSpace(ApiKeyBox.Password)) return;
        try
        {
            var models = await ApiClient.FetchModelsAsync(Gateway, ApiKeyBox.Password, ResolvedProtocol);
            LoadModels(models);
            StatusBar.Text = $"已加载 {models.Count} 个模型";
        }
        catch
        {
            StatusBar.Text = "就绪（模型列表拉取失败，可点「拉取模型」重试）";
        }
    }

    private bool LoadModels(List<string> models, bool alignSelection = false)
    {
        _allModelNames = models.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _models.Clear();
        // 性能测评走的是 chat/completions，只放文本模型
        foreach (var model in _allModelNames.Where(m => GenService.Classify(m) == ModelKind.Chat))
            _models.Add(new ModelItem { Name = model });
        if (_models.Count > 0)
        {
            var preferred = _models.FirstOrDefault(m => m.IsSelected) ?? _models[0];
            if (QuotaModelBox.SelectedIndex < 0) QuotaModelBox.SelectedItem = preferred;
            if (AssessmentModelBox.SelectedIndex < 0) AssessmentModelBox.SelectedItem = preferred;
        }
        var switched = ApplyModelLists(alignSelection);
        UpdateModelSelectionLabel();
        return switched;
    }

    // ------------------------------------------------------------------ 弹窗选择
    // 待测模型做成「下拉框」外观：点开就是选择弹窗，而不是普通下拉列表
    private void BenchModelsBox_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenModelPicker();
    }

    private void BenchModelsBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space
            or System.Windows.Input.Key.Down)
        {
            e.Handled = true;
            OpenModelPicker();
        }
    }

    // F4 / Alt+↓ 等键盘方式打开下拉时，不显示空列表，直接转成选择弹窗
    private void BenchModelsBox_DropDownOpened(object sender, EventArgs e)
    {
        BenchModelsBox.IsDropDownOpen = false;
        OpenModelPicker();
    }

    private void OpenModelPicker()
    {
        var dialog = new ModelPickerWindow(_models) { Owner = this };
        dialog.ShowDialog();
        UpdateModelSelectionLabel();
    }

    private void UpdateModelSelectionLabel()
    {
        BenchModelsBox.Text = $"待测模型 · {_models.Count(m => m.IsSelected)}";
        BenchModelsBox.ToolTip = "点击打开待测模型选择弹窗";
    }

    private void OpenScenarioPicker_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ScenarioPickerWindow(_scenarios) { Owner = this };
        dialog.ShowDialog();
        UpdateScenarioSelectionLabel();
    }

    private void UpdateScenarioSelectionLabel()
    {
        StressScenariosButton.Content = $"选择测试项 · {_scenarios.Count(s => s.IsSelected)}";
        StressScenariosButton.ToolTip = "打开测试项选择弹窗；选中一行可设置单项重复 / 并发 / 输出";
    }

    private int ModelCountOf(ModelKind kind) => _allModelNames.Count(m => GenService.Classify(m) == kind);

    /// <summary>按当前页签把模型列表分流：文生图/文生视频只列对应模型，对话与压测只列文本模型。</summary>
    private bool ApplyModelLists(bool alignSelection = false)
    {
        var genKind = VideoRadio.IsChecked == true ? ModelKind.Video : ModelKind.Image;
        var genModels = _allModelNames.Where(m => GenService.Classify(m) == genKind).ToList();
        var chatModels = _allModelNames.Where(m => GenService.Classify(m) == ModelKind.Chat).ToList();

        // 即使服务端返回空列表，也要把旧的候选项清掉，不能继续显示上一次的模型
        GenModelBox.ItemsSource = genModels;
        ChatModelBox.ItemsSource = chatModels;
        StressModelBox.ItemsSource = chatModels;
        BenchLoadModelBox.ItemsSource = chatModels;
        AuthModelBox.ItemsSource = _allModelNames;
        if (string.IsNullOrWhiteSpace(AuthModelBox.Text) && ChatModelBox.Text.Trim().Length > 0)
            AuthModelBox.Text = ChatModelBox.Text.Trim();
        if (_allModelNames.Count == 0) return false;

        var switched = PickModel(GenModelBox, genModels, null, alignSelection);
        switched |= PickModel(ChatModelBox, chatModels, VisionHints, alignSelection);
        switched |= PickModel(StressModelBox, chatModels, null, alignSelection);
        switched |= PickModel(BenchLoadModelBox, chatModels, null, alignSelection);
        return switched;
    }

    /// <summary>多模态对话默认优先选视觉模型（这些名字的模型可接受图片输入）。</summary>
    private static readonly string[] VisionHints =
    {
        "kimi-k3", "qwen-vl", "glm-4.5v", "glm-4.6v", "doubao-seed-2.1", "hy4", "mimo-v2.6",
        "gpt-4o", "gpt-5", "gemini", "claude", "step-1v", "internvl",
    };

    /// <summary>
    /// 保留用户手填的模型名；若当前值在列表里但类型不符（如切到文生视频还留着图像模型），
    /// 或手动刷新时当前值已不在服务端列表里，则换成该类型第一个。
    /// </summary>
    private bool PickModel(ComboBox box, List<string> options, string[]? preferred = null,
        bool alignSelection = false)
    {
        string? Default()
        {
            if (preferred is not null)
            {
                foreach (var hint in preferred)
                {
                    var hit = options.FirstOrDefault(o => o.Contains(hint, StringComparison.OrdinalIgnoreCase));
                    if (hit is not null) return hit;
                }
            }
            return options.FirstOrDefault();
        }

        var current = box.Text.Trim();
        if (current.Length == 0)
        {
            box.Text = Default() ?? "";
            return false;
        }
        var known = _allModelNames.Contains(current, StringComparer.OrdinalIgnoreCase);
        var listed = options.Contains(current, StringComparer.OrdinalIgnoreCase);
        if (!((known && !listed) || (alignSelection && !listed))) return false;
        box.Text = Default() ?? "";
        return true;
    }

    // ------------------------------------------------------------------ 文生图 / 文生视频
    private void GenKind_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var video = VideoRadio.IsChecked == true;
        GenSizeBox.ItemsSource = video ? GenService.VideoSizes : GenService.ImageSizes;
        if (GenSizeBox.SelectedIndex < 0) GenSizeBox.SelectedIndex = 0;
        GenCountLabel.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        GenCountBox.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
        GenSecondsLabel.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        GenSecondsBox.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(GenPromptBox.Text) || GenService.IsPresetPrompt(GenPromptBox.Text))
            GenPromptBox.Text = GenService.RandomPrompt(video);
        ApplyModelLists();
    }

    private void RefreshGenPrompt_Click(object sender, RoutedEventArgs e)
    {
        GenPromptBox.Text = GenService.RandomPrompt(VideoRadio.IsChecked == true, GenPromptBox.Text);
    }

    private void BrowseGenOutDir_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择生成结果保存目录" };
        if (dialog.ShowDialog(this) == true)
            GenOutDirBox.Text = dialog.FolderName;
    }

    private void OpenGenDir_Click(object sender, RoutedEventArgs e)
    {
        var dir = string.IsNullOrWhiteSpace(GenOutDirBox.Text) ? ConfigStore.DefaultOutputDir : GenOutDirBox.Text;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    private async void StartGen_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }
        var model = GenModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, "请填写或拉取模型", "参数错误");
            return;
        }
        var prompt = GenPromptBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            MessageBox.Show(this, "请填写提示词", "参数错误");
            return;
        }

        var video = VideoRadio.IsChecked == true;
        var outDir = string.IsNullOrWhiteSpace(GenOutDirBox.Text) ? ConfigStore.DefaultOutputDir : GenOutDirBox.Text.Trim();
        _genCts = new CancellationTokenSource();
        GenStartButton.IsEnabled = false;
        GenStopButton.IsEnabled = true;
        GenReportButton.IsEnabled = false;
        GenLogBox.Clear();
        LogGen($"开始{(video ? "文生视频" : "文生图")}：{model}");
        LogGen($"输出目录：{outDir}");
        GenStatus.Text = "正在调用生成接口…";
        StatusBar.Text = "正在生成…";
        try
        {
            var result = video
                ? await GenService.GenerateVideoAsync(Gateway, ApiKeyBox.Password, model, prompt,
                    GenSizeBox.Text, GenSecondsBox.SelectedItem is int s ? s : 5, outDir, _genCts.Token)
                : await GenService.GenerateImageAsync(Gateway, ApiKeyBox.Password, model, prompt,
                    GenSizeBox.Text, Math.Max(1, IntOf(GenCountBox, 1)), outDir, _genCts.Token);
            FinishGen(result);
        }
        catch (OperationCanceledException)
        {
            GenStatus.Text = "已取消";
        }
        catch (Exception ex)
        {
            GenStatus.Text = "生成失败";
            LogGen($"生成失败：{ex.Message}");
        }
        finally
        {
            GenStartButton.IsEnabled = true;
            GenStopButton.IsEnabled = false;
            _genCts?.Dispose();
            _genCts = null;
        }
    }

    private void ExportSamples_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var files = SampleAssets.Export(SampleAssets.ExeSamplesDir);
            LogGen($"已导出 {files.Count} 个示例素材到 {SampleAssets.ExeSamplesDir}");
            foreach (var file in files) LogGen($"  {file}");
            GenStatus.Text = $"示例素材已导出：{files.Count} 个文件";
            try { Process.Start("explorer.exe", SampleAssets.ExeSamplesDir); } catch { /* 打开目录失败不阻断 */ }
        }
        catch (Exception ex)
        {
            GenStatus.Text = "导出示例素材失败";
            LogGen($"导出示例素材失败：{ex.Message}");
        }
    }

    private void OpenSampleDir_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SampleAssets.EnsureAtExeDir();
            Process.Start("explorer.exe", SampleAssets.ExeSamplesDir);
        }
        catch (Exception ex)
        {
            StatusBar.Text = $"打开素材目录失败：{ex.Message}";
        }
    }

    private void StopGen_Click(object sender, RoutedEventArgs e)
    {
        _genCts?.Cancel();
        LogGen("正在停止…（等待当前请求返回）");
    }

    private void FinishGen(GenResult result)
    {
        _lastGenResult = result;
        GenReportButton.IsEnabled = true;
        var kind = result.Kind == "video" ? "文生视频" : "文生图";
        if (result.Ok)
        {
            LogGen($"{kind}完成，耗时 {result.ElapsedMs / 1000:F2}s，HTTP {result.StatusCode}");
            foreach (var file in result.Files) LogGen($"已保存：{file}");
            foreach (var url in result.Urls) LogGen($"原始链接：{url}");
            GenStatus.Text = $"{kind}完成，共 {result.Files.Count} 个文件";
            if (result.Files.Count > 0) ShowGenPreview(result.Files[0]);
            _genHistory.Add(result);
            GenCompareButton.IsEnabled = GenPdfButton.IsEnabled = GenClearHistoryButton.IsEnabled = true;
            LogGen($"已加入对比记录（共 {_genHistory.Count} 条），可点「对比报告」导出");
        }
        else
        {
            LogGen($"{kind}失败：{result.Error}");
            GenStatus.Text = $"{kind}失败";
        }
    }

    private void ShowGenPreview(string path)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path);
            bitmap.DecodePixelWidth = 640;
            bitmap.EndInit();
            GenPreviewImage.Source = bitmap;
            GenPreviewEmpty.Visibility = Visibility.Collapsed;
        }
        catch
        {
            GenPreviewImage.Source = null;
            GenPreviewEmpty.Visibility = Visibility.Visible;
        }
    }

    private void LogGen(string message) => GenLogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");

    private void ExportGenReport_Click(object sender, RoutedEventArgs e)
    {
        if (_lastGenResult is null) return;
        var kind = _lastGenResult.Kind == "video" ? "文生视频" : "文生图";
        var path = Save(this, "导出 Markdown 报告", "Markdown 文件|*.md|所有文件|*.*",
            $"{kind}报告_{DateTime.Now:yyyyMMdd_HHmmss}.md");
        if (string.IsNullOrWhiteSpace(path)) return;
        var sb = new StringBuilder();
        sb.AppendLine($"# 多模态测试报告（{kind}）").AppendLine();
        sb.AppendLine($"- 生成时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- 模型：`{_lastGenResult.Model}`");
        sb.AppendLine($"- 结果：{(_lastGenResult.Ok ? "成功" : "失败")}");
        sb.AppendLine($"- 耗时：{_lastGenResult.ElapsedMs / 1000:F2} s");
        if (_lastGenResult.TaskId.Length > 0) sb.AppendLine($"- 任务 ID：`{_lastGenResult.TaskId}`");
        if (_lastGenResult.Error.Length > 0) sb.AppendLine($"- 错误：{_lastGenResult.Error}");
        foreach (var file in _lastGenResult.Files) sb.AppendLine($"- 文件：`{file}`");
        File.WriteAllText(path, sb.ToString());
        GenStatus.Text = $"报告已保存：{path}";
    }

    private void ExportGenCompare_Click(object sender, RoutedEventArgs e)
    {
        if (_genHistory.Count == 0)
        {
            MessageBox.Show(this, "还没有生成记录，先跑一次生成再导出对比报告", "提示");
            return;
        }
        var path = Save(this, "导出对比报告", "HTML 文件|*.html|所有文件|*.*",
            $"多模态对比报告_{DateTime.Now:yyyyMMdd_HHmmss}.html");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            GenStatus.Text = "正在生成对比报告…";
            var html = Reports.GenCompareHtml(Gateway, _genHistory, DateTime.Now);
            File.WriteAllText(path, html, Encoding.UTF8);
            SaveHistoryEntry("多模态对比", $"{_genHistory.Count} 条生成记录",
                string.Join(", ", _genHistory.Select(x => x.Model).Distinct().Take(5)),
                Gateway, ProtocolLabel, _genHistory.Any(x => x.Ok) ? "成功" : "失败",
                $"成功 {_genHistory.Count(x => x.Ok)} / {_genHistory.Count} 条生成记录",
                html, new { time = DateTime.Now, base_url = Gateway, protocol = ProtocolLabel, results = _genHistory });
            GenStatus.Text = $"对比报告已保存：{path}";
            LogGen($"对比报告已导出（{_genHistory.Count} 条记录）：{path}");
            if (MessageBox.Show(this, $"报告已保存，包含 {_genHistory.Count} 条生成记录。\n是否立即打开？",
                    "导出完成", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            GenStatus.Text = "对比报告导出失败";
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ExportGenComparePdf_Click(object sender, RoutedEventArgs e)
    {
        if (_genHistory.Count == 0)
        {
            MessageBox.Show(this, "还没有生成记录，先跑一次生成再导出对比报告", "提示");
            return;
        }
        GenPdfButton.IsEnabled = false;
        try
        {
            var html = Reports.GenCompareHtml(Gateway, _genHistory, DateTime.Now);
            await PdfExporter.ExportAsync(this, html,
                $"多模态对比报告_{DateTime.Now:yyyyMMdd_HHmmss}.pdf", msg =>
                {
                    GenStatus.Text = msg;
                    LogGen(msg);
                });
        }
        finally
        {
            GenPdfButton.IsEnabled = true;
        }
    }

    private void ClearGenHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_genHistory.Count == 0) return;
        if (MessageBox.Show(this, $"确定清空当前的 {_genHistory.Count} 条生成记录？", "清空记录",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _genHistory.Clear();
        GenCompareButton.IsEnabled = GenPdfButton.IsEnabled = GenClearHistoryButton.IsEnabled = false;
        GenStatus.Text = "对比记录已清空";
        LogGen("已清空对比记录");
    }

    // ------------------------------------------------------------------ 性能测评
    private void BuildBenchGrid()
    {
        BenchGrid.Columns.Clear();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            ("模型", "模型", 190, ""),
            ("首 Token (ms)", "首Token", 105, MetricGlossary.Ttft),
            ("生成速率 (tok/s)", "生成速率", 125, "输出 token ÷ 端到端耗时，含首包等待，适合评价整体体验。"),
            ("TPOT (ms)", "每Token", 90, MetricGlossary.Tpot),
            ("Tokens", "Tokens", 80, "本次响应的输出 token 数（优先取接口 usage，缺失时按字数估算）。"),
            ("官方口径", "官方口径", 220, "厂商公开发布的推理开关、输入模态与吞吐，仅作背景信息，不参与判定。"),
            ("状态", "状态", 160, "成功 / 截断（max_tokens 或 finish_reason=length）/ 失败原因。"),
        })
        {
            BenchGrid.Columns.Add(new DataGridTextColumn
            {
                Header = HeaderWithTip(header, tip),
                Binding = new System.Windows.Data.Binding(prop),
                Width = width,
                ElementStyle = GridCellTextStyle,
            });
        }
    }

    private void BuildBenchLoadGrid()
    {
        BenchLoadGrid.Columns.Clear();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            ("模型", "模型", 170, ""),
            ("模式", "模式", 110, "固定并发 / 固定速率 / 自动阶梯。"),
            ("并发", "并发", 60, "该档位的并发数；固定速率模式下为最大在途上限。"),
            ("请求/成功", "请求成功", 90, "总请求数 / 成功数；HTTP 200 但无任何输出按失败计。"),
            ("成功率", "成功率", 70, "成功数 ÷ 总请求数。"),
            ("QPS", "QPS", 70, "总请求数 ÷ 墙钟（全部完成口径，含最后一个慢请求的尾流）。"),
            ("RPM", "RPM", 75, "成功请求数 ÷ 墙钟 × 60；不足 60 秒为折算值。"),
            ("TPM", "TPM", 85, "（输入 + 输出 token）÷ 墙钟 × 60，对应厂商限流/计费口径；接口未返回 usage 时显示 —。"),
            ("输出 TPM", "输出TPM", 85, "仅 completion token ÷ 墙钟 × 60，反映纯生成吞吐。"),
            ("输出 tok/s", "输出速率", 95, "所有成功响应的输出 token 总量 ÷ 墙钟，反映并发下的聚合吞吐。"),
            ("TTFT P50", "TTFT_P50", 88, MetricGlossary.Ttft),
            ("TTFT P90", "TTFT_P90", 88, MetricGlossary.Ttft + " P90 是生产常用的尾延迟口径。"),
            ("TTFT P95", "TTFT_P95", 88, MetricGlossary.Ttft + " P95 用于观察并发下的尾延迟。"),
            ("TTFT P99", "TTFT_P99", 88, MetricGlossary.Ttft + " P99。"),
            ("TPOT P50", "TPOT_P50", 88, MetricGlossary.Tpot),
            ("单请求 tok/s", "单请求速率", 100, "单个请求的解码速率中位数，对比基础测评可看并发衰减。"),
            ("TPS P95", "TPS_P95", 80, "单流解码速率 P95；样本 <20 时显示 —。用于合同口径的平均 vs P95 对比。"),
            ("TPS P99", "TPS_P99", 80, "单流解码速率 P99；样本 <100 时显示 —。"),
            ("平均在途", "平均在途", 80, "平均同时在线请求数 = Σ单请求耗时 ÷ 墙钟，反映长连接占用。"),
            ("时长 P90", "时长_P90", 90, "单请求端到端耗时 P90；样本 <20 时显示 —。"),
            ("限流", "限流", 55, "HTTP 429 或显式限流错误的次数。"),
            ("错误", "错误", 160, "该档位的失败类型与次数；成功时为空。"),
        })
        {
            BenchLoadGrid.Columns.Add(new DataGridTextColumn
            {
                Header = HeaderWithTip(header, tip),
                Binding = new System.Windows.Data.Binding(prop),
                Width = width,
                ElementStyle = GridCellTextStyle,
            });
        }
    }

    private static object HeaderWithTip(string text, string tip)
    {
        var plain = MultimodalTool.Core.MetricGlossary.PlainFor(text, tip);
        if (string.IsNullOrWhiteSpace(plain)) return text;

        var panel = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        };
        panel.Children.Add(new System.Windows.Controls.TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });

        var badge = new System.Windows.Controls.Border
        {
            Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
            Margin = new Thickness(4, 0, 0, 0),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Help,
            ToolTip = plain,
        };
        badge.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "ControlFillBrush");
        badge.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, "StrokeBrush");
        System.Windows.Controls.ToolTipService.SetInitialShowDelay(badge, 0);
        System.Windows.Controls.ToolTipService.SetShowDuration(badge, 30000);
        var glyph = new System.Windows.Controls.TextBlock
        {
            Text = "i", FontSize = 9, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        glyph.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "TextTertiaryBrush");
        badge.Child = glyph;
        panel.Children.Add(badge);
        return panel;
    }

    // 表格单元格：窄列省略号 + 悬停看全文，避免长模型名 / 官方口径撑破列宽
    private static Style? _gridCellTextStyle;
    private static Style GridCellTextStyle
    {
        get
        {
            if (_gridCellTextStyle != null) return _gridCellTextStyle;
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(ToolTipService.ToolTipProperty,
                new System.Windows.Data.Binding("Text")
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(
                        System.Windows.Data.RelativeSourceMode.Self)
                }));
            _gridCellTextStyle = style;
            return style;
        }
    }

    private void ShowBenchMetricHelp_Click(object sender, RoutedEventArgs e)
        => new HelpDialog("指标说明 · 快速摸底", MetricGlossary.BenchmarkHelp, this).ShowDialog();

    private void ShowStressMetricHelp_Click(object sender, RoutedEventArgs e)
        => new HelpDialog("指标说明 · 场景与容量", MetricGlossary.StressHelp, this).ShowDialog();

    /// <summary>在「基础测评」与「并发压测」两个视图间切换：参数、按钮、结果表各自独立。</summary>
    private void BenchView_Changed(object sender, RoutedEventArgs e)
    {
        if (BenchStartButton is null || BenchLoadStartButton is null || BenchBasicOnlyPanel is null
            || BenchLoadParamsPanel is null || BenchGrid is null || BenchLoadGrid is null
            || BenchResultTitle is null || BenchPageTitle is null || BenchPageSubtitle is null
            || BenchCrumbCurrent is null || BenchEmptyTitle is null || BenchEmptyBody is null
            || BenchModelsBox is null || BenchLoadModelBox is null)
            return;
        var load = BenchViewLoadButton.IsChecked == true;
        _benchViewIsLoad = load;
        BenchModelsBox.Visibility = load ? Visibility.Collapsed : Visibility.Visible;
        BenchLoadModelBox.Visibility = load ? Visibility.Visible : Visibility.Collapsed;
        BenchBasicOnlyPanel.Visibility = load ? Visibility.Collapsed : Visibility.Visible;
        BenchLoadParamsPanel.Visibility = load ? Visibility.Visible : Visibility.Collapsed;
        BenchStartButton.Visibility = load ? Visibility.Collapsed : Visibility.Visible;
        BenchLoadStartButton.Visibility = load ? Visibility.Visible : Visibility.Collapsed;
        BenchGrid.Visibility = load ? Visibility.Collapsed : Visibility.Visible;
        BenchLoadGrid.Visibility = load ? Visibility.Visible : Visibility.Collapsed;
        BenchPageTitle.Text = load ? "负载压测" : "快速摸底";
        BenchEmptyTitle.Text = load ? "还没有压测结果" : "还没有摸底结果";
        BenchEmptyBody.Text = load
            ? "选择模型后，点击「开始并发测试」。"
            : "选择模型后，点击「开始摸底」。";
        BenchPageSubtitle.Text = load
            ? "固定并发 / 速率 / 阶梯 / 突发 / 混合负载下的容量与时延"
            : "快速摸底多个模型的连通性、首 Token 与生成速率";
        BenchCrumbCurrent.Text = load ? "综合压测 / 负载压测" : "快速摸底";
        BenchResultTitle.Text = load ? "并发压测结果" : "摸底结果";
        BenchEmptyState.Visibility = (load ? _loadResults is null : _benchResults is null)
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateBenchExportState();
    }

    /// <summary>导出按钮跟随当前视图：只导出当前视图已有的结果。</summary>
    private void UpdateBenchExportState()
    {
        var has = _benchViewIsLoad ? _loadResults is not null : _benchResults is not null;
        BenchHtmlButton.IsEnabled = BenchPdfButton.IsEnabled = BenchMdButton.IsEnabled = BenchRawButton.IsEnabled = has;
    }

    private void SetBenchViewEnabled(bool enabled)
    {
        BenchViewBasicButton.IsEnabled = BenchViewLoadButton.IsEnabled = enabled;
    }

    private async void StartBench_Click(object sender, RoutedEventArgs e)
    {
        var models = _models.Where(m => m.IsSelected).Select(m => m.Name).ToList();
        if (models.Count == 0)
        {
            MessageBox.Show(this, "请先拉取并选择待测模型", "参数错误");
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }

        var profile = BenchProfileBox.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        // 提示词内置，随负载档位固定，保证不同模型看到完全一致的题目
        var task = profile.Task;

        _benchProfileName = profile.Name;
        _benchProfileDetail = $"{profile.InputTokens / 1000.0:0.#}K 输入 · ≤{profile.MaxTokens} 输出";
        _benchAgent = profile.Key.StartsWith("agent", StringComparison.Ordinal);
        _benchOfficialReasoning = BenchReasoningBox.SelectedIndex == 3;
        _benchReasoningOn = BenchReasoningBox.SelectedIndex switch { 0 => false, 1 => true, _ => (bool?)null };
        _benchEffort = _benchReasoningOn == true
            ? ReasoningControl.EffortFromIndex(BenchEffortBox.SelectedIndex)
            : null;
        _benchReasoningLabel = BuildBenchReasoningLabel(models);
        _benchConcurrency = Math.Max(1, IntOf(BenchConcurrencyBox, 3));
        _benchRepeat = Math.Max(1, IntOf(BenchRepeatBox, 3));
        _benchMaxTokens = Math.Max(16, IntOf(BenchMaxTokensBox, 1500));
        // 报告里展示任务原文；实际发送时按负载填充到目标输入规模
        _benchPrompt = task;
        _benchSystem = profile.System ?? "";
        var runPrompt = BenchmarkService.BuildRunPrompt(profile, task);
        _benchTime = DateTime.Now;
        _benchStartedAt = DateTime.Now;
        _benchCts = new CancellationTokenSource();
        BenchStartButton.IsEnabled = false;
        BenchLoadStartButton.IsEnabled = false;
        BenchStopButton.IsEnabled = true;
        SetBenchViewEnabled(false);
        BenchHtmlButton.IsEnabled = BenchPdfButton.IsEnabled = BenchMdButton.IsEnabled = BenchRawButton.IsEnabled = false;
        BenchStatus.Text = "正在探测网络…";
        _loadResults = null;
        BenchGrid.ItemsSource = null;
        BenchLoadGrid.ItemsSource = null;
        BenchEmptyState.Visibility = Visibility.Visible;
        BenchGrid.Visibility = Visibility.Visible;
        BenchLoadGrid.Visibility = Visibility.Collapsed;
        BenchResultTitle.Text = "测评结果";
        BenchProgressBar.IsIndeterminate = true;
        BenchProgressBar.Value = 0;
        BenchProgressText.Text = "正在探测网络质量…";
        BenchEtaText.Text = "估算中";

        // 控件属性只能在 UI 线程读取，先进后台会抛「调用线程无法访问此对象」
        var gateway = Gateway;
        var apiKey = ApiKeyBox.Password;
        var proto = ResolvedProtocol;

        try
        {
            _benchLatency = await Task.Run(() => ApiClient.ProbeLatencyAsync(gateway, apiKey,
                proto, 10, _benchCts.Token), _benchCts.Token);
            BenchNetworkText.Text = _benchLatency.Success
                ? $"网络质量：平均 RTT {_benchLatency.Avg:F0} ms · 抖动 {_benchLatency.Jitter:F0} ms · " +
                  $"最小/最大 {_benchLatency.Min:F0}/{_benchLatency.Max:F0} ms"
                : "网络质量：探测失败";

            // 用户发起测试后才做能力实测（不在拉取模型时偷偷发请求）
            _benchCapabilities = await ResolveCapabilitiesAsync(models, gateway, apiKey, proto,
                text => BenchStatus.Text = text, _benchCts.Token);
            _benchReasoningLabel = BuildBenchReasoningLabel(models, _benchCapabilities);
            var capabilityNote = DescribeCapabilities(
                models.Select(m => (m, _benchCapabilities[m])));
            if (capabilityNote.Length > 0) _benchReasoningLabel += "；" + capabilityNote;
            _benchReasoningNote = _benchReasoningOn == false
                ? string.Join("；", models.Select(m => _benchCapabilities[m])
                    .Where(c => c.ForcedThinking).Select(c => c.FamilyLabel).Distinct()
                    .Select(l => $"{l} 无法关闭推理，已用最低推理强度"))
                : "";

            BenchStatus.Text = $"正在测评 {models.Count} 个模型…";
            _benchStartedAt = DateTime.Now;
            SetBenchProgress(0, models.Count, "等待首个模型返回…");
            var progress = new Progress<(string Model, StreamResult? Result, int Done, int Total)>(p =>
            {
                BenchStatus.Text = $"已完成 {p.Done}/{p.Total}：{p.Model}";
                SetBenchProgress(p.Done, p.Total, p.Model);
            });
            var results = await BenchmarkService.RunBatchAsync(gateway, apiKey, models,
                proto, _benchConcurrency, _benchRepeat, _benchAgent, runPrompt,
                _benchSystem, _benchMaxTokens, progress, _benchCts.Token, _benchReasoningOn,
                _benchOfficialReasoning, _benchEffort, _benchCapabilities,
                timeoutSeconds: profile.TimeoutSeconds);

            _benchResults = results;
            BenchEmptyState.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BenchGrid.ItemsSource = results.Select(r => new BenchRow
            {
                模型 = r.Model,
                首Token = r.Ttft is null ? "—" : $"{r.Ttft:F0}",
                生成速率 = r.Tps is null ? "—" : $"{r.Tps:F1}",
                每Token = r.Tpot is null ? "—" : $"{r.Tpot:F1}",
                Tokens = r.Tokens?.ToString() ?? "—",
                官方口径 = ShortOfficial(r.Model),
                状态 = r.Ok
                    ? ((r.ContentChars == 0 && r.ReasoningChars > 0
                            ? "成功（仅思考）"
                            : r.Truncated ? "成功（截断）" : "成功")
                        + (r.MaxTokens is int mt && mt > _benchMaxTokens ? $" · 预算→{mt}" : "")
                        + (r.ReasoningChars > 0
                            ? (_benchReasoningOn == false ? " · 仍含思考（关不掉）" : " · 含思考")
                            : ""))
                    : ApiClient.Truncate(r.Error ?? "失败", 80),
            }).ToList();
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressBar.Value = BenchProgressBar.Maximum;
            BenchProgressText.Text = $"完成 {results.Count}/{results.Count}";
            BenchEtaText.Text = $"总用时 {FormatDuration(DateTime.Now - _benchStartedAt)}";
            BenchStatus.Text = $"测评完成：成功 {results.Count(r => r.Ok)} / {results.Count}"
                + (_benchReasoningNote.Length > 0 ? $"（{_benchReasoningNote}）" : "");
            UpdateBenchExportState();
            var okCount = results.Count(r => r.Ok);
            var avgTtft = results.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value)
                .DefaultIfEmpty(double.NaN).Average();
            var avgTps = results.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value)
                .DefaultIfEmpty(double.NaN).Average();
            SaveHistoryEntry("快速摸底", $"{models.Count} 个模型", string.Join(", ", models),
                gateway, ProtocolLabel,
                okCount == results.Count ? "成功" : okCount > 0 ? "部分失败" : "失败",
                $"成功 {okCount}/{results.Count} · 平均首 Token {(double.IsNaN(avgTtft) ? "—" : $"{avgTtft:F0} ms")} · 平均 {avgTps:F1} tok/s",
                BuildBenchReportHtml(),
                new { kind = "quick", time = _benchTime, base_url = gateway, protocol = ProtocolLabel,
                    concurrency = _benchConcurrency, repeat = _benchRepeat, max_tokens = _benchMaxTokens, results });
        }
        catch (OperationCanceledException)
        {
            BenchStatus.Text = "已停止";
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = "已停止";
            BenchEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _benchStartedAt)}";
        }
        catch (Exception ex)
        {
            BenchStatus.Text = "测评失败";
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = "测评失败";
            BenchEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _benchStartedAt)}";
            MessageBox.Show(this, ex.Message, "测评失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            BenchStartButton.IsEnabled = true;
            BenchLoadStartButton.IsEnabled = true;
            BenchStopButton.IsEnabled = false;
            SetBenchViewEnabled(true);
            UpdateBenchExportState();
            _benchCts?.Dispose();
            _benchCts = null;
        }
    }

    private void BenchLoadMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (BenchLoadRoundsPanel is null || BenchLoadRatePanel is null || BenchLoadTotalPanel is null
            || BenchLoadBurstPanel is null || BenchLoadConcurrencyLabel is null || BenchLoadHint is null)
            return;
        var mode = BenchLoadModeBox.SelectedIndex;
        var rateMode = mode is 1 or 3 or 4;
        var burstMode = mode == 3;
        BenchLoadRoundsPanel.Visibility = mode is 0 or 2 ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadRatePanel.Visibility = rateMode ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadTotalPanel.Visibility = mode is 1 or 4 ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadBurstPanel.Visibility = burstMode ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadConcurrencyLabel.Text = rateMode ? "最大在途" : "并发";
        BenchLoadHint.Text = mode switch
        {
            1 => "泊松到达；实际在途超过上限时排队，墙钟包含未完成的尾流",
            2 => "1→2→4…直到所选并发；成功率 <95%、触发限流或 P95 超基线 5 倍时自动停止",
            3 => "从 0 线性爬升到目标速率并保持；观察突发限速、429 与排队情况",
            4 => "30% 轻量对话 + 40% 标准负载 + 30% Agent 4K，按权重随机混合",
            _ => "固定请求数：并发 × 轮次；针对当前选中的单个模型执行",
        };
    }

    /// <summary>并发/速率压测：固定并发、固定速率或自动阶梯，针对单个模型执行。</summary>
    private async void StartLoadTest_Click(object sender, RoutedEventArgs e)
    {
        var model = BenchLoadModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, "请先拉取并选择待测模型", "参数错误");
            return;
        }
        var models = new List<string> { model };
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }

        var profile = BenchProfileBox.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        var mode = BenchLoadModeBox.SelectedIndex switch
        {
            1 => LoadMode.Rate,
            2 => LoadMode.Ladder,
            3 => LoadMode.Burst,
            4 => LoadMode.Mixed,
            _ => LoadMode.Fixed,
        };
        var concurrency = Math.Clamp(IntOf(BenchLoadConcurrencyBox.Text, 16), 1, 1024);
        var rounds = Math.Clamp(IntOf(BenchLoadRoundsBox, 1), 1, 10);
        var rate = Math.Clamp(double.TryParse(BenchLoadRateBox.Text.Trim(), out var parsedRate)
            ? parsedRate : 5, 0.1, 1000);
        var totalRequests = Math.Clamp(IntOf(BenchLoadTotalBox, 64), 1, 5000);
        var burstRamp = Math.Clamp(double.TryParse(BenchBurstRampBox.Text.Trim(), out var rampValue)
            ? rampValue : 10, 0.1, 3600);
        var burstHold = Math.Clamp(double.TryParse(BenchBurstHoldBox.Text.Trim(), out var holdValue)
            ? holdValue : 60, 0.1, 3600);
        var randomizePrompt = BenchLoadNonceBox.IsChecked == true;
        var levels = mode == LoadMode.Ladder
            ? ConcurrencyService.BuildLadder(concurrency)
            : new[] { concurrency };
        var burstTotal = (int)Math.Clamp(Math.Round(rate * (burstRamp * 0.5 + burstHold)), 1, 5000);
        var perModel = mode switch
        {
            LoadMode.Rate or LoadMode.Mixed => totalRequests,
            LoadMode.Burst => burstTotal,
            _ => levels.Sum(level => level * rounds),
        };
        var planned = perModel;
        LoadClass MixClass(string key, double weight)
        {
            var p = BenchmarkService.Profiles.FirstOrDefault(x => x.Key == key)
                    ?? BenchmarkService.DefaultProfile;
            return new LoadClass(p.Name, weight, BenchmarkService.BuildRunPrompt(p, p.Task),
                p.System ?? "", p.MaxTokens);
        }
        var mixClasses = new List<LoadClass>
        {
            MixClass("chat_512", 0.3), MixClass("standard_1k", 0.4), MixClass("agent_4k", 0.3),
        };
        var options = new LoadOptions
        {
            Mode = mode,
            Concurrency = concurrency,
            Rounds = rounds,
            Rate = rate,
            TotalRequests = totalRequests,
            RandomizePrompt = randomizePrompt,
            BurstRampSeconds = burstRamp,
            BurstHoldSeconds = burstHold,
            BurstTargetRate = rate,
            MixClasses = mode == LoadMode.Mixed ? mixClasses : null,
            AutoStop = BenchLoadAutoStopCheck.IsChecked != false,
            TimeoutSeconds = profile.TimeoutSeconds,
        };
        if (planned > 800)
        {
            var shape = mode switch
            {
                LoadMode.Rate => $"按 {rate:0.#} req/s 发 {totalRequests} 个请求",
                LoadMode.Ladder => $"阶梯并发 {string.Join("→", levels)}（每级 {rounds} 轮）",
                LoadMode.Burst => $"从 0 爬升到 {rate:0.#} req/s（{burstRamp:0.#}s），保持 {burstHold:0.#}s",
                LoadMode.Mixed => $"按 30/40/30 混合负载发 {totalRequests} 个请求（最大在途 {concurrency}）",
                _ => $"每个模型 {concurrency} 路 × {rounds} 轮",
            };
            var ok = MessageBox.Show(this,
                $"将对 {model} 执行压测：{shape}，共约 {planned} 个请求。\n" +
                "高并发可能触发上游 429 限流或产生较多费用，是否继续？",
                "确认并发测试", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
            if (!ok) return;
        }

        _benchOfficialReasoning = BenchReasoningBox.SelectedIndex == 3;
        _benchReasoningOn = BenchReasoningBox.SelectedIndex switch { 0 => false, 1 => true, _ => (bool?)null };
        _benchEffort = _benchReasoningOn == true
            ? ReasoningControl.EffortFromIndex(BenchEffortBox.SelectedIndex)
            : null;
        _benchReasoningLabel = BuildBenchReasoningLabel(models);
        _benchMaxTokens = Math.Max(16, IntOf(BenchMaxTokensBox, 1500));
        _benchPrompt = profile.Task;
        _benchSystem = profile.System ?? "";
        _benchAgent = profile.Key.StartsWith("agent", StringComparison.Ordinal);
        _benchProfileName = profile.Name;
        _benchProfileDetail = $"{profile.InputTokens / 1000.0:0.#}K 输入 · ≤{profile.MaxTokens} 输出";
        var runPrompt = BenchmarkService.BuildRunPrompt(profile, profile.Task);

        _loadConcurrency = concurrency;
        _loadRounds = rounds;
        _loadOptions = options;
        _loadStopReason = "";
        _loadTime = DateTime.Now;
        _benchTime = _loadTime;
        _loadResults = null;
        _benchResults = null;
        _benchCts = new CancellationTokenSource();
        BenchStartButton.IsEnabled = false;
        BenchLoadStartButton.IsEnabled = false;
        BenchStopButton.IsEnabled = true;
        SetBenchViewEnabled(false);
        BenchGrid.ItemsSource = null;
        BenchLoadGrid.ItemsSource = null;
        BenchEmptyState.Visibility = Visibility.Visible;
        BenchGrid.Visibility = Visibility.Collapsed;
        BenchLoadGrid.Visibility = Visibility.Visible;
        BenchResultTitle.Text = "并发压测结果";
        BenchProgressBar.IsIndeterminate = true;
        BenchProgressBar.Value = 0;
        BenchProgressText.Text = "正在探测网络质量…";
        BenchEtaText.Text = "估算中";
        BenchStatus.Text = "正在探测网络…";
        BenchHtmlButton.IsEnabled = BenchPdfButton.IsEnabled = BenchMdButton.IsEnabled = BenchRawButton.IsEnabled = false;

        var gateway = Gateway;
        var apiKey = ApiKeyBox.Password;
        var proto = ResolvedProtocol;

        try
        {
            _benchLatency = await Task.Run(() => ApiClient.ProbeLatencyAsync(gateway, apiKey,
                proto, 10, _benchCts.Token), _benchCts.Token);
            BenchNetworkText.Text = _benchLatency.Success
                ? $"网络质量：平均 RTT {_benchLatency.Avg:F0} ms · 抖动 {_benchLatency.Jitter:F0} ms · " +
                  $"最小/最大 {_benchLatency.Min:F0}/{_benchLatency.Max:F0} ms"
                : "网络质量：探测失败";

            // 用户发起测试后才做能力实测
            BenchStatus.Text = "正在识别模型推理口径…";
            _benchCapabilities = await ResolveCapabilitiesAsync(models, gateway, apiKey, proto,
                text => BenchStatus.Text = text, _benchCts.Token);
            _benchReasoningLabel = BuildBenchReasoningLabel(models, _benchCapabilities);
            var capabilityNote = DescribeCapabilities(
                models.Select(m => (m, _benchCapabilities[m])));
            if (capabilityNote.Length > 0) _benchReasoningLabel += "；" + capabilityNote;

            _benchStartedAt = DateTime.Now;
            SetBenchProgress(0, planned, "等待首批响应…");
            var shapeText = mode switch
            {
                LoadMode.Rate => $"按 {rate:0.#} req/s 发 {totalRequests} 个请求（最大在途 {concurrency}）",
                LoadMode.Ladder => $"阶梯并发 {string.Join("→", levels)}",
                LoadMode.Burst => $"0→{rate:0.#} req/s（爬升 {burstRamp:0.#}s，保持 {burstHold:0.#}s）",
                LoadMode.Mixed => $"混合负载 {totalRequests} 个请求（30/40/30）",
                _ => $"{concurrency} 路并发 × {rounds} 轮",
            };
            BenchStatus.Text = $"正在并发测试 {model}：{shapeText}…";
            var progress = new Progress<(string Model, int Done, int Total, int ModelIndex, int ModelCount)>(p =>
            {
                var doneAll = (p.ModelIndex - 1) * perModel + p.Done;
                BenchStatus.Text = $"模型 {p.ModelIndex}/{p.ModelCount}：{p.Model}（{p.Done}/{p.Total}）";
                SetBenchProgress(doneAll, planned, p.Model);
            });

            var outcome = await ConcurrencyService.RunAsync(gateway, apiKey, models, proto,
                options, _benchAgent, runPrompt, _benchSystem, _benchMaxTokens,
                progress, _benchCts.Token, _benchReasoningOn, _benchOfficialReasoning,
                _benchEffort, _benchCapabilities);

            _loadResults = outcome.Levels;
            _loadStopReason = outcome.StopReason;
            _loadOptions = options;
            BenchEmptyState.Visibility = outcome.Levels.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadGrid.ItemsSource = outcome.Levels.Select(r => new LoadRow
            {
                模型 = r.Model,
                模式 = r.Rate is double rr ? $"{r.Mode} {rr:0.#}/s" : r.Mode,
                并发 = r.Rate is null ? r.Concurrency.ToString() : $"≤{concurrency}",
                请求成功 = $"{r.Planned}/{r.Success}",
                成功率 = $"{r.SuccessRate:F1}%",
                QPS = $"{r.Qps:F2}",
                RPM = $"{r.SuccessRpm:F0}",
                TPM = r.Tpm is double tpm ? tpm.ToString("F0") : "—",
                输出TPM = r.OutputTpm is double otpm ? otpm.ToString("F0") : "—",
                输出速率 = $"{r.OutputTps:F1}",
                TTFT_P50 = Show(r.TtftP50),
                TTFT_P90 = Show(r.TtftP90),
                TTFT_P95 = Show(ConcurrencyService.DisplayP95(r)),
                TTFT_P99 = Show(ConcurrencyService.DisplayP99(r)),
                TPOT_P50 = Show(r.TpotP50),
                单请求速率 = Show(r.TpsP50),
                TPS_P95 = Show(r.TpsP95),
                TPS_P99 = Show(r.TpsP99),
                平均在途 = $"{r.AvgInflight:F2}",
                时长_P90 = Show(r.DurationP90),
                限流 = r.Throttled.ToString(),
                错误 = r.ErrorSummary,
            }).ToList();
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressBar.Value = BenchProgressBar.Maximum;
            BenchProgressText.Text = $"完成 {outcome.Levels.Count} 个档位";
            BenchEtaText.Text = $"总用时 {FormatDuration(DateTime.Now - _benchStartedAt)}";
            BenchStatus.Text = (outcome.StopReason.Length > 0
                    ? $"并发测试完成（{outcome.StopReason}）"
                    : "并发测试完成")
                + "：" + string.Join("；", outcome.Levels.Select(r =>
                    $"{r.Model} {(r.Rate is null ? $"并发 {r.Concurrency}" : $"{r.Rate:0.#} req/s")} · " +
                    $"成功率 {r.SuccessRate:F0}% · QPS {r.Qps:F2}"));
            UpdateBenchExportState();
            SaveHistoryEntry("负载压测", model, model,
                gateway, ProtocolLabel,
                outcome.Levels.Any(r => r.Throttled > 0 || r.Failed > 0) ? "部分失败" : "成功",
                $"档位 {outcome.Levels.Count} · 成功 {outcome.Levels.Sum(r => r.Success)}/{outcome.Levels.Sum(r => r.Planned)}" +
                (string.IsNullOrWhiteSpace(outcome.StopReason) ? "" : $" · 停止：{outcome.StopReason}"),
                BuildBenchReportHtml(),
                new { kind = "load", time = _loadTime, base_url = gateway, protocol = ProtocolLabel,
                    options, results = outcome.Levels, stop_reason = outcome.StopReason });
        }
        catch (OperationCanceledException)
        {
            BenchStatus.Text = "已停止";
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = "已停止";
            BenchEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _benchStartedAt)}";
        }
        catch (Exception ex)
        {
            BenchStatus.Text = "并发测试失败";
            BenchProgressBar.IsIndeterminate = false;
            BenchEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _benchStartedAt)}";
            MessageBox.Show(this, ex.Message, "并发测试失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            BenchStartButton.IsEnabled = true;
            BenchLoadStartButton.IsEnabled = true;
            BenchStopButton.IsEnabled = false;
            SetBenchViewEnabled(true);
            UpdateBenchExportState();
            _benchCts?.Dispose();
            _benchCts = null;
        }
    }

    private void StopBench_Click(object sender, RoutedEventArgs e)
    {
        _benchCts?.Cancel();
        BenchStatus.Text = "正在停止…";
    }

    private string BenchReportName(string ext)
        => _benchViewIsLoad
            ? $"模型并发测试报告_{_loadTime:yyyyMMdd_HHmmss}{ext}"
            : $"快速摸底报告_{_benchTime:yyyyMMdd_HHmmss}{ext}";

    private void SaveHistoryEntry(string module, string title, string model, string baseUrl,
        string protocol, string status, string summary, string? html, object? raw)
    {
        try
        {
            var rawJson = raw is null ? null : JsonSerializer.Serialize(raw,
                new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            var entry = HistoryService.Save(module, title, model, baseUrl, protocol, status, summary, html, rawJson);
            if (entry is not null) StatusBar.Text = $"历史已保存：{module} · {entry.CreatedAt:HH:mm:ss}";
        }
        catch { /* 历史保存不能影响测试 */ }
    }

    private string? BuildBenchReportHtml()
    {
        var isLoad = _benchViewIsLoad;
        if (isLoad ? _loadResults is null : _benchResults is null) return null;
        return isLoad
            ? Reports.ConcurrencyHtml(Gateway, ProtocolLabel, _loadOptions ?? new LoadOptions(),
                _benchMaxTokens, _benchProfileName, _benchReasoningLabel, _loadTime, _loadResults!,
                _loadStopReason)
            : Reports.BenchmarkHtml(Gateway, ProtocolLabel, _benchConcurrency, _benchRepeat,
                _benchMaxTokens, _benchAgent, _benchLatency, _benchResults!, _benchPrompt, _benchSystem,
                _benchTime, _benchProfileName, _benchProfileDetail, _benchReasoningLabel);
    }

    private void ExportBenchHtml_Click(object sender, RoutedEventArgs e)
    {
        var html = BuildBenchReportHtml();
        if (html is null) return;
        var path = Save(this, "导出 HTML 报告", "HTML 文件|*.html|所有文件|*.*", BenchReportName(".html"));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, html, Encoding.UTF8);
        BenchStatus.Text = $"HTML 报告已保存：{path}";
    }

    private async void ExportBenchPdf_Click(object sender, RoutedEventArgs e)
    {
        var html = BuildBenchReportHtml();
        if (html is null) return;
        BenchPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, html, BenchReportName(".pdf"), msg => BenchStatus.Text = msg);
        }
        finally
        {
            BenchPdfButton.IsEnabled = true;
        }
    }

    private void ExportBenchMd_Click(object sender, RoutedEventArgs e)
    {
        var isLoad = _benchViewIsLoad;
        if (isLoad ? _loadResults is null : _benchResults is null) return;
        var path = Save(this, "导出 Markdown 报告", "Markdown 文件|*.md|所有文件|*.*",
            isLoad
                ? $"模型并发测试报告_{_loadTime:yyyyMMdd_HHmmss}.md"
                : $"快速摸底报告_{_benchTime:yyyyMMdd_HHmmss}.md");
        if (string.IsNullOrWhiteSpace(path)) return;
        var markdown = isLoad
            ? Reports.ConcurrencyMarkdown(Gateway, ProtocolLabel, _loadOptions ?? new LoadOptions(),
                _benchMaxTokens, _benchProfileName, _benchReasoningLabel, _loadTime, _loadResults!,
                _loadStopReason)
            : Reports.BenchmarkMarkdown(Gateway, ProtocolLabel, _benchConcurrency,
                _benchRepeat, _benchMaxTokens, _benchAgent, _benchResults!, _benchTime,
                _benchProfileName, _benchProfileDetail, _benchReasoningLabel);
        File.WriteAllText(path, markdown, Encoding.UTF8);
        BenchStatus.Text = $"Markdown 已保存：{path}";
    }

    private void ExportBenchRaw_Click(object sender, RoutedEventArgs e)
    {
        var isLoad = _benchViewIsLoad;
        if (isLoad ? _loadResults is null : _benchResults is null) return;
        var path = Save(this, "导出原始 JSON", "JSON 文件|*.json|所有文件|*.*",
            isLoad
                ? $"模型并发测试原始数据_{_loadTime:yyyyMMdd_HHmmss}.json"
                : $"快速摸底原始数据_{_benchTime:yyyyMMdd_HHmmss}.json");
        if (string.IsNullOrWhiteSpace(path)) return;
        object payload = isLoad
            ? new
            {
                time = _loadTime,
                base_url = Gateway,
                protocol = ProtocolLabel,
                load_mode = _loadOptions?.Mode.ToString().ToLowerInvariant(),
                load_concurrency = _loadConcurrency,
                load_rounds = _loadRounds,
                load_rate = _loadOptions?.Rate,
                load_total = _loadOptions?.TotalRequests,
                load_nonce = _loadOptions?.RandomizePrompt,
                stop_reason = _loadStopReason,
                max_tokens = _benchMaxTokens,
                profile = _benchProfileName,
                profile_detail = _benchProfileDetail,
                reasoning = _benchReasoningLabel,
                latency = _benchLatency,
                results = _loadResults!,
            }
            : new
            {
                time = _benchTime,
                base_url = Gateway,
                protocol = ProtocolLabel,
                concurrency = _benchConcurrency,
                repeat = _benchRepeat,
                max_tokens = _benchMaxTokens,
                agent = _benchAgent,
                profile = _benchProfileName,
                profile_detail = _benchProfileDetail,
                latency = _benchLatency,
                results = _benchResults!.Select(r => new
                {
                    r.Model, r.Proto, r.Ttft, r.Tps, r.Tokens, r.Elapsed, r.Error, r.StatusCode,
                    r.Truncated, r.Exact, r.PromptTokens, r.CompletionTokens, r.TtftMin, r.TtftMax,
                    r.TpsMin, r.TpsMax, r.N, r.FailRuns, r.Output,
                }),
            };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        BenchStatus.Text = $"原始数据已保存：{path}";
    }

    // ------------------------------------------------------------------ 模型深度性能测试
    private void BuildStressGrid()
    {
        StressGrid.Columns.Clear();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            ("轮次", "轮次", 55, "第几轮。多轮样本合并后计算总分位，轮次列用于观察轮间波动。"),
            ("场景", "场景", 190, ""), ("分组", "分组", 100, ""), ("并发", "并发", 60, ""),
            ("成功/总", "成功总", 80, "成功请求 ÷ 总请求；HTTP 200 但无任何输出也按失败计。"),
            ("错误率", "错误率", 80, MetricGlossary.ErrorRate),
            ("平均 ms", "平均", 90, MetricGlossary.EndToEnd),
            ("P95 ms", "P95", 90, MetricGlossary.P50P95P99),
            ("TTFT P50", "TTFT_P50", 95, MetricGlossary.Ttft),
            ("TTFT P99", "TTFT_P99", 95, MetricGlossary.Ttft + " P99 用于观察尾延迟。"),
            ("tok/s", "解码速率", 100, MetricGlossary.OutputTps),
        })
        {
            StressGrid.Columns.Add(new DataGridTextColumn
            {
                Header = HeaderWithTip(header, tip),
                Binding = new System.Windows.Data.Binding(prop),
                Width = width,
                ElementStyle = GridCellTextStyle,
            });
        }
    }

    private async void StartStress_Click(object sender, RoutedEventArgs e)
    {
        var scenarios = _scenarios.Where(s => s.IsSelected).Select(s => s.Scenario).ToList();
        if (StressMultimodalCheck.IsChecked == true)
        {
            SampleAssets.EnsureAtExeDir();
            scenarios.AddRange(StressService.BuildMultimodalScenarios(SampleAssets.ExeSamplesDir));
            if (scenarios.All(s => s.Kind == ScenarioKind.Chat))
            {
                MessageBox.Show(this, $"未在 {SampleAssets.ExeSamplesDir} 找到图片/视频素材。", "缺少多模态素材");
                return;
            }
        }
        if (scenarios.Count == 0)
        {
            MessageBox.Show(this, "请至少选择一个测试项", "参数错误");
            return;
        }
        var model = StressModelBox.Text.Trim();
        UpdateOfficialLabel();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, "请填写模型", "参数错误");
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }

        _stressResults = new List<StressScenarioResult>();
        _stressPerf = new List<PerfRow>();
        _stressSummary = null;
        _stressOverall = "";
        _stressModel = model;
        _stressProtocol = ProtocolLabel;
        _stressRepeat = Math.Max(1, IntOf(StressRepeatBox, 2));
        _stressMaxTokens = Math.Max(0, IntOf(StressMaxTokensBox, 0));
        _stressTime = DateTime.Now;
        _stressTier = ResolveStressTier(model);
        _stressEvalTier = _stressTier;
        var rows = new List<StressRow>();
        StressGrid.ItemsSource = rows;
        StressEmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        StressSummaryCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        StressSummaryText.Text = "正在执行…";
        StressStatus.Text = "正在执行…";
        _stressStartedAt = DateTime.Now;
        _stressCts = new CancellationTokenSource();
        StressStartButton.IsEnabled = false;
        StressStopButton.IsEnabled = true;
        StressProgressBar.IsIndeterminate = true;
        StressProgressText.Text = "正在识别模型类型…";
        StressEtaText.Text = "估算中";

        try
        {
            // 推理是“运行状态”而不是档位：Auto 时按实测能力判断；用户可强制按开启/关闭对比。
            StressStatus.Text = "正在实测模型能力…";
            var capability = (await ResolveCapabilitiesAsync(new[] { model }, Gateway,
                ApiKeyBox.Password, ResolvedProtocol, text => StressStatus.Text = text,
                _stressCts.Token))[model];
            _stressCapability = capability;
            var modeIndex = StressReasoningBox.SelectedIndex;
            bool? requested = modeIndex switch { 0 => false, 1 => true, _ => null };
            var plan = ReasoningControl.Resolve(model, capability);
            var official = OfficialProfiles.Match(model);
            bool reasoning;
            bool budgetReasoning;
            if (modeIndex == 3)
            {
                // 对标官方：官方开推理就开、官方没开就关；官方没公布则按关闭处理并在报告里写明
                reasoning = official?.ReasoningOn ?? false;
                requested = reasoning;
                budgetReasoning = reasoning || ReasoningControl.NeedsReasoningBudget(plan, reasoning);
                _stressReasoningBasis = official is null
                    ? "对标官方：未收录该模型的官方基准，按推理关闭处理"
                    : official.ReasoningOn is bool officialOn
                        ? $"对标官方：{official.DisplayName} 官方基准为推理{(officialOn ? "开启" : "关闭")}"
                        : $"对标官方：{official.DisplayName} 未公布推理口径，按关闭处理";
                if (!reasoning)
                    _stressReasoningBasis += $"。{plan.Note}";
            }
            else if (requested is bool forced)
            {
                reasoning = forced;
                // 关不掉推理的模型仍要保留 ≥1024 预算，否则思考会吃光 max_tokens
                budgetReasoning = forced || ReasoningControl.NeedsReasoningBudget(plan, forced);
                _stressReasoningBasis = $"手动指定：推理{(reasoning ? "开启" : "关闭")}";
                if (forced == false)
                    _stressReasoningBasis += $"。{plan.Note}";
            }
            else
            {
                // 能力实测已在上面完成：默认行为来自探测 A（未探测到时沿用能力库的 default_on）。
                reasoning = capability.DefaultOn ?? capability.ForcedThinking;
                budgetReasoning = reasoning || capability.ForcedThinking;
                _stressReasoningBasis = capability.Source.StartsWith("probe", StringComparison.Ordinal)
                    ? $"实测能力：{capability.Evidence}"
                    : $"能力库（未能实测）：{capability.Notes}";
            }

            // 思考关不掉的模型（Kimi K3、GLM-5.3、OpenAI 推理系列）无论如何都会返回思考，
            // 本次运行必须是“推理运行态”：预算、基线、报告、SLO 都按推理口径走，不能写成“关闭”。
            if (capability.ForcedThinking)
            {
                reasoning = true;
                budgetReasoning = true;
            }
            _stressReasoningModel = reasoning;
            _stressReasoningOn = reasoning;
            // 继续用非推理 SLO 判级会制造假红灯，因此评分标准自动切到推理模式，并在报告里写明。
            var evalReasoning = reasoning || capability.ForcedThinking;
            _stressEvalTier = StressService.EvaluationTier(_stressTier, evalReasoning);
            if (capability.ForcedThinking)
                // 关不掉思考的模型：不要把“推理关闭”写进报告，实际请求仍然带思考。
                _stressReasoningBasis = $"强制思考（无法关闭），实际请求仍会返回思考；评分按推理模式标准（首 Token 含思考等待）。{capability.Notes}" +
                    (capability.Source.StartsWith("probe", StringComparison.Ordinal) ? $"（实测：{capability.Evidence}）" : "");
            _stressBaselineKey = StressService.BaselineKey(Gateway, model, reasoning);
            _stressBaseline = _perfBaselines.GetValueOrDefault(_stressBaselineKey);
            UpdateStressBaselineLabel();
            var minOutput = ModelPolicy.MinOutputFor(capability);
            _stressAutoBudget = ModelPolicy.EffectiveMaxTokens(_stressMaxTokens, 0, budgetReasoning, minOutput);
            _stressBudgetRaised = budgetReasoning
                                  && (_stressMaxTokens == 0 || _stressMaxTokens < minOutput);
            var runningMode = capability.ForcedThinking ? "强制思考" : reasoning ? "推理开启" : "推理关闭";
            StressStatus.Text = $"{_stressReasoningBasis}；{runningMode}，输出上限 {_stressAutoBudget} tokens，正在执行…";

            var jobsPerRound = Math.Max(1, scenarios.Sum(s => StressService.JobCount(s, _stressRepeat)));
            _stressRounds = Math.Max(1, IntOf(StressRoundsBox, 3));
            var totalJobs = jobsPerRound * _stressRounds;
            StressProgressBar.IsIndeterminate = false;
            StressProgressBar.Minimum = 0;
            StressProgressBar.Maximum = totalJobs;
            StressProgressBar.Value = 0;
            _stressStartedAt = DateTime.Now;
            SetStressProgress(0, totalJobs, "准备请求…", scenarios.Count > 0 ? scenarios[0].Name : "");

            // 多轮独立执行：每轮重新建连并按同一参数复测，最后合并样本计算 P50/P75/P90/P99
            for (var round = 1; round <= _stressRounds; round++)
            {
                _stressCts.Token.ThrowIfCancellationRequested();
                var currentRound = round;
                var baseDone = (round - 1) * jobsPerRound;
                StressStatus.Text = $"第 {round}/{_stressRounds} 轮执行中…";
                var progress = new Progress<StressScenarioResult>(result =>
                {
                    result.Round = currentRound;
                    _stressResults.Add(result);
                    rows.Add(ToStressRow(result));
                    StressGrid.Items.Refresh();
                });
                var live = new Progress<StressProgress>(p =>
                {
                    if (p.Done < 0)
                    {
                        // 定时长场景：进度按时间推进，不用请求数当分母
                        StressProgressBar.IsIndeterminate = true;
                        StressProgressText.Text = $"第 {currentRound}/{_stressRounds} 轮 · 定时压测中：{p.Scenario}";
                        StressEtaText.Text = "按设定时长结束";
                        return;
                    }
                    StressProgressBar.IsIndeterminate = false;
                    SetStressProgress(baseDone + p.Done, totalJobs,
                        $"第 {currentRound}/{_stressRounds} 轮 · {p.ScenarioIndex}/{p.ScenarioCount}", p.Scenario);
                });
                await StressService.RunSuiteAsync(Gateway, ApiKeyBox.Password, model, ResolvedProtocol,
                    scenarios, _stressRepeat, _stressAutoBudget > 0 ? _stressAutoBudget : null,
                    progress, live, _stressCts.Token, requested, capability);

                if (round < _stressRounds)
                {
                    SetStressProgress(round * jobsPerRound, totalJobs,
                        $"第 {round}/{_stressRounds} 轮完成，轮间冷却…", "");
                    await Task.Delay(1200, _stressCts.Token);
                }
            }

            _stressSummary = StressService.Summarize(_stressResults);
            var (perf, overall) = StressService.Evaluate(_stressSummary, _stressEvalTier, official);
            _stressPerf = perf;
            _stressOverall = overall;

            // 首次运行且未失败时，自动把结果记为自基线；之后用于回归对比
            if (_stressBaseline is null && overall != "未通过")
            {
                _stressBaseline = StressService.Capture(_stressSummary);
                _perfBaselines[_stressBaselineKey] = _stressBaseline;
                try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不阻断 */ }
            }
            UpdateStressBaselineLabel();

            var sb = new StringBuilder();
            if (_stressReasoningBasis.Length > 0)
                sb.AppendLine($"推理判定：{_stressReasoningBasis}");
            if (_stressReasoningOn)
                sb.AppendLine(ModelPolicy.RuleNote(true, _stressAutoBudget));
            else if (_stressBudgetRaised)
                sb.AppendLine($"推理对比口径为关闭，但探测到思考迹象：输出上限按 {_stressAutoBudget} tokens 执行，避免思考吃光预算造成空正文。");
            sb.AppendLine($"文本请求：成功 {_stressSummary.ChatSuccess}/{_stressSummary.ChatTotal}（有效输出失败率 {_stressSummary.ChatErrorRate:F2}%，" +
                          $"接口错误率 {_stressSummary.ChatApiErrorRate:F2}%）；全部请求接口成功率 {_stressSummary.HttpSuccess}/{_stressSummary.Total}（{_stressSummary.ApiErrorRate:F2}% 失败）");
            if (_stressSummary.MmTotal > 0)
            {
                sb.AppendLine($"多模态识别：成功 {_stressSummary.MmSuccess}/{_stressSummary.MmTotal}（失败率 {_stressSummary.MmErrorRate:F2}%，" +
                              $"接口错误率 {_stressSummary.MmApiErrorRate:F2}%）；图片/视频作为输入，首字含视觉编码与上传");
                sb.AppendLine($"多模态 TTFT P50/P90/P99 = {Show(_stressSummary.MmTtftP50)} / {Show(_stressSummary.MmTtftP90)} / {Show(_stressSummary.MmTtftP99)} ms；" +
                              $"TPOT P50/P99 = {Show(_stressSummary.MmTpotP50)} / {Show(_stressSummary.MmTpotP99)} ms；" +
                              $"解码 P50 = {Show(_stressSummary.MmOutputTps)} tok/s（不与文本混算）");
            }
            var modeText = (_stressCapability?.ForcedThinking ?? !ReasoningControl.Resolve(_stressModel).CanDisable)
                ? "强制思考（无法关闭）"
                : _stressReasoningOn ? "开启" : "关闭";
            sb.AppendLine($"模型定位：{StressService.TierLabel(_stressTier)}　｜　推理模式：{modeText}　｜　" +
                          $"全部请求 {_stressSummary.Total} 次，成功 {_stressSummary.Success}，失败 {_stressSummary.Failed}，错误率 {_stressSummary.ErrorRate:F2}%");
            if (_stressSummary.ChatTotal > 0)
            {
                sb.AppendLine($"文本性能（仅 ScenarioKind.Chat，不含多模态/缓存/容量）：首 Token P50/P75/P90/P99 = {Show(_stressSummary.TtftP50)} / {Show(_stressSummary.TtftP75)} / " +
                              $"{Show(_stressSummary.TtftP90)} / {Show(_stressSummary.TtftP99)} ms");
                if (_stressSummary.TtfaP50 is not null)
                    sb.AppendLine($"文本首字（非思考正文）P50/P75/P90/P99 = {Show(_stressSummary.TtfaP50)} / " +
                                  $"{Show(_stressSummary.TtfaP75)} / {Show(_stressSummary.TtfaP90)} / {Show(_stressSummary.TtfaP99)} ms");
                sb.AppendLine($"文本每 Token 间隔 P50/P99 = {Show(_stressSummary.TpotP50)} / {Show(_stressSummary.TpotP99)} ms，" +
                              $"解码速度 P50 = {Show(_stressSummary.OutputTps)} tok/s，" +
                              $"单请求最大包间隔 P99 = {Show(_stressSummary.ItlMaxP99)} ms");
                if (_stressSummary.CacheHitRate is not null)
                    sb.AppendLine($"文本缓存命中率 = {_stressSummary.CacheHitRate:F1}%（cached {_stressSummary.CachedTokens} / prompt {_stressSummary.PrefillTokens} tokens）");
            }
            else
            {
                sb.AppendLine("文本性能：本次未运行按次数的文本场景，未计算文本分位（缓存/容量结果单列于下方）。");
            }
            if (_stressSummary.Rounds.Count > 1)
            {
                sb.AppendLine($"多轮采集：共 {_stressSummary.Rounds.Count} 轮独立执行，以上分位为合并样本；轮间对照：");
                foreach (var r in _stressSummary.Rounds)
                    sb.AppendLine($"  第 {r.Round} 轮：样本 {r.TextSuccess}/{r.TextTotal}，TTFT P50/P99 = {Show(r.TtftP50)} / {Show(r.TtftP99)} ms，" +
                                  $"TPOT P50 = {Show(r.TpotP50)} ms，解码 P50 = {Show(r.OutputTps)} tok/s");
            }
            if (official is not null)
                sb.AppendLine($"官方基准：{official.DisplayName} · 推理{(official.ReasoningOn switch { true => "开启", false => "关闭", _ => "未公布" })} · " +
                              $"{(official.Multimodal switch { true => "含多模态", false => "文本", _ => "口径未说明" })}；{official.Benchmarks}（来源 {official.Source}）");
            foreach (var cr in _stressResults.Where(r => r.Scenario.Kind == ScenarioKind.Cache))
            {
                var delta = cr.CacheHitRate is not null && cr.CacheTheoretical is not null
                    ? cr.CacheHitRate - cr.CacheTheoretical : null;
                var verdict = StressService.CacheVerdict(cr);
                sb.AppendLine($"缓存：{cr.Scenario.Name} 实测 {Show(cr.CacheHitRate)}% · 理论 {Show(cr.CacheTheoretical)}% · " +
                              $"差值 {Show(delta)} 个百分点 → {verdict}");
            }
            foreach (var cap in _stressResults.Where(r => r.Scenario.DurationSeconds > 0))
                sb.AppendLine($"容量：{cap.Scenario.Name} 并发 {StressService.ConcurrencyOf(cap.Scenario)}，{cap.Duration:F0}s 内 {cap.Total} 次请求，" +
                              $"{Show(cap.TokensPerMinute)} tokens/min，成功 {cap.Success}/{cap.Total}");
            if (_stressTier == ModelTier.Acceptance && _stressSummary.Total < 1000)
                sb.AppendLine($"采样提示：本次 {_stressSummary.Total} 次请求，验证 99.9% 成功率建议至少 1000 次（可提高重复次数）。");
            if (_stressSummary.ChatTotal > 0)
                sb.AppendLine($"文本端到端 P50/P95/P99 = {Show(_stressSummary.LatencyP50)} / {Show(_stressSummary.LatencyP95)} / {Show(_stressSummary.LatencyP99)} ms（参考，随输出长度变化）");
            if (_stressSummary.ReasoningTokens > 0)
                sb.AppendLine($"文本思考输出：共 {_stressSummary.ReasoningTokens} 个思考 token，" +
                              $"{_stressSummary.ReasoningOnly} 次只返回思考、没有正文，" +
                              $"{_stressSummary.Truncated} 次因 max_tokens 截断。" +
                              (_stressReasoningOn
                                  ? ""
                                  : (_stressCapability?.CanDisable ?? plan.CanDisable)
                                      ? " 已请求关闭推理但仍观察到思考，建议把「推理」切到开启后按推理模式标准复测。"
                                      : $" {capability.Notes}"));
            else if (_stressReasoningOn)
                sb.AppendLine("推理模式：本次已按开启对比，但未观察到思考 token；请确认该模型/接口是否真的开启了推理。");
            if (_stressBaseline is not null)
                sb.AppendLine($"历史基线（{_stressBaseline.At:yyyy-MM-dd HH:mm}）：首 Token P50 {Show(_stressBaseline.TtftP50)} ms，" +
                              $"每 Token 间隔 {Show(_stressBaseline.TpotP50)} ms，解码速度 {Show(_stressBaseline.OutputTps)} tok/s");
            StressSummaryText.Text = sb.ToString();
            SetStressProgress((int)StressProgressBar.Maximum, (int)StressProgressBar.Maximum,
                "全部完成", $"用时 {FormatDuration(DateTime.Now - _stressStartedAt)}");
            StressStatus.Text = "压测完成";
            StressHtmlButton.IsEnabled = StressPdfButton.IsEnabled = StressMdButton.IsEnabled = StressRawButton.IsEnabled = true;
            StressBaselineButton.IsEnabled = true;
            SaveHistoryEntry("场景与容量", _stressModel, _stressModel, Gateway, ProtocolLabel,
                _stressOverall == "通过" ? "成功" : _stressOverall == "预警" ? "部分失败" : "失败",
                $"场景 {_stressResults.Count} · 请求 {_stressSummary.Total} · 成功 {_stressSummary.Success} · {_stressOverall}",
                BuildStressReportHtml(),
                new { model = _stressModel, base_url = Gateway, protocol = ProtocolLabel, time = _stressTime,
                    tier = _stressTier, rounds = _stressRounds, repeat = _stressRepeat,
                    summary = _stressSummary, results = _stressResults, perf = _stressPerf, overall = _stressOverall });
        }
        catch (OperationCanceledException)
        {
            StressStatus.Text = "已停止";
            StressProgressText.Text = "已停止";
            StressEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _stressStartedAt)}";
        }
        catch (Exception ex)
        {
            StressStatus.Text = "压测失败";
            StressProgressBar.IsIndeterminate = false;
            StressProgressText.Text = "压测失败";
            StressEtaText.Text = $"已用 {FormatDuration(DateTime.Now - _stressStartedAt)}";
            MessageBox.Show(this, ex.Message, "压测失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            StressStartButton.IsEnabled = true;
            StressStopButton.IsEnabled = false;
            _stressCts?.Dispose();
            _stressCts = null;
        }
    }

    private static string Show(double? value) => value is null ? "—" : $"{value.Value:F0}";

    private static string FormatDuration(TimeSpan span)
    {
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}";
        return $"{span.Minutes:00}:{Math.Max(0, span.Seconds):00}";
    }

    private static string EtaText(DateTime startedAt, int done, int total)
    {
        if (done <= 0 || total <= 0) return "已用 00:00 · 预计剩余 估算中";
        var elapsed = DateTime.Now - startedAt;
        var remain = TimeSpan.FromSeconds(elapsed.TotalSeconds / done * Math.Max(0, total - done));
        return $"已用 {FormatDuration(elapsed)} · 预计剩余 {FormatDuration(remain)}";
    }

    private void SetStressProgress(int done, int total, string scenarioIndex, string current)
    {
        total = Math.Max(1, total);
        StressProgressBar.IsIndeterminate = false;
        StressProgressBar.Minimum = 0;
        StressProgressBar.Maximum = total;
        StressProgressBar.Value = Math.Min(done, total);
        if (scenarioIndex == "全部完成")
        {
            StressProgressText.Text = $"完成 {done}/{total}";
            StressEtaText.Text = current;
            return;
        }
        var pct = done * 100.0 / total;
        StressProgressText.Text = done <= 0
            ? $"准备请求… · 当前：{current}"
            : $"进度 {done}/{total}（{pct:F0}%） · 场景 {scenarioIndex} · 当前：{current}";
        StressEtaText.Text = EtaText(_stressStartedAt, done, total);
    }

    private void SetBenchProgress(int done, int total, string current)
    {
        total = Math.Max(1, total);
        BenchProgressBar.IsIndeterminate = false;
        BenchProgressBar.Minimum = 0;
        BenchProgressBar.Maximum = total;
        BenchProgressBar.Value = Math.Min(done, total);
        var pct = done * 100.0 / total;
        BenchProgressText.Text = done <= 0
            ? $"准备测评… · 当前：{current}"
            : $"进度 {done}/{total}（{pct:F0}%） · 当前：{current}";
        BenchEtaText.Text = EtaText(_benchStartedAt, done, total);
    }

    private static StressRow ToStressRow(StressScenarioResult result) => new()
    {
        轮次 = $"R{result.Round}",
        场景 = result.Scenario.Name,
        分组 = result.Scenario.Group,
        并发 = result.Scenario.Concurrency.ToString(),
        成功总 = $"{result.Success}/{result.Total}",
        错误率 = $"{result.ErrorRate:F1}%",
        平均 = Show(result.AvgLatency),
        P95 = Show(result.P95),
        TTFT_P50 = Show(result.TtftP50),
        TTFT_P99 = Show(result.TtftP99),
        解码速率 = result.DecodeTps is null ? "—" : $"{result.DecodeTps.Value:F1}",
    };

    private void StopStress_Click(object sender, RoutedEventArgs e)
    {
        _stressCts?.Cancel();
        StressStatus.Text = "正在停止…（等待当前请求结束）";
    }

    private ModelTier ResolveStressTier(string model) => StressTierBox.SelectedIndex switch
    {
        1 => ModelTier.Turbo,
        2 => ModelTier.Standard,
        3 => ModelTier.Pro,
        4 => ModelTier.Acceptance,
        _ => StressService.ClassifyTier(model),
    };

    private string ReasoningModeLabel() => StressReasoningBox.SelectedIndex switch
    {
        0 => "推理关闭",
        1 => "推理开启",
        3 => "推理对标官方",
        _ => "推理自动",
    };

    private void UpdateStressBaselineLabel()
    {
        var mode = ReasoningModeLabel();
        var shortName = StressService.TierShortLabel(_stressTier);
        var reasoningPreview = StressReasoningBox.SelectedIndex switch
        {
            0 => false,
            1 => true,
            3 => OfficialProfiles.Match(StressModelBox.Text.Trim())?.ReasoningOn ?? false,
            _ => _stressReasoningOn,
        };
        var previewModel = StressModelBox.Text.Trim();
        _capabilityCache.TryGetValue(ModelCapabilityRegistry.CacheKey(Gateway, previewModel, ResolvedProtocol),
            out var previewCache);
        var forcedThinking = ModelCapabilityRegistry.Resolve(previewModel, previewCache).ForcedThinking;
        StressBaselineText.Text = _stressBaseline is null
            ? $"{mode} · 无自基线"
            : $"{mode} · 自基线 {_stressBaseline.At:MM-dd}";
        StressBaselineButton.Content = _stressBaseline is null ? "设为基线" : "更新基线";
        StressBaselineText.ToolTip = _stressBaseline is null
            ? $"{StressService.TierLabel(_stressTier)}\n{ReasoningModeLabel()}\n报告只呈现实测数据，不设 SLO 或通过判定\n尚未采集自基线"
            : $"{StressService.TierLabel(_stressTier)}\n{ReasoningModeLabel()}\n报告只呈现实测数据，不设 SLO 或通过判定\n自基线采集于 {_stressBaseline.At:yyyy-MM-dd HH:mm}";
        UpdateOfficialLabel();
    }

    private void StressModel_Changed(object sender, RoutedEventArgs e) => UpdateOfficialLabel();

    private static string ShortOfficial(string model)
    {
        var p = OfficialProfiles.Match(model);
        if (p is null) return "未收录";
        var reasoning = p.ReasoningOn switch { true => "推理开", false => "推理关", _ => "推理未公布" };
        var mm = p.Multimodal switch { true => "含多模态", false => "文本", _ => "" };
        var tps = p.DecodeTps is double t ? $" · 官方 {t:0} tok/s" : "";
        return $"{reasoning}{(mm.Length > 0 ? " · " + mm : "")}{tps}";
    }

    private static string OfficialNoteFor(string model)
    {
        var p = OfficialProfiles.Match(model);
        if (p is null) return "未收录该模型的官方基准；报告只展示本次实测数据。";
        return $"{OfficialProfiles.Describe(p)}；官方基准：{p.Benchmarks}；"
               + $"发布 {p.Published}，来源 {p.Source}。{p.Note}";
    }

    private void UpdateOfficialLabel()
    {
        if (StressOfficialText is null) return;
        var model = StressModelBox?.Text?.Trim() ?? "";
        var profile = OfficialProfiles.Match(model);
        StressOfficialText.Text = profile is null
            ? "官方基准：未收录"
            : OfficialProfiles.Describe(profile);
        StressOfficialText.ToolTip = profile is null
            ? "该模型暂未收集到官方基准；报告只展示本次实测数据。如需补充，请在 OfficialProfiles.cs 中加入。"
            : $"{profile.Vendor} · {profile.DisplayName}\n"
              + $"官方推理口径：{profile.ReasoningOn switch { true => "开启", false => "关闭", _ => "未公布" }}\n"
              + $"官方基准输入：{profile.Multimodal switch { true => "含多模态", false => "文本", _ => "未说明" }}\n"
              + $"官方基准：{profile.Benchmarks}\n"
              + (profile.DecodeTps is double t ? $"官方解码速度：{t:0} tok/s\n" : "")
              + $"发布：{profile.Published}\n来源：{profile.Source}\n{profile.Note}";
    }

    private void CaptureStressBaseline_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        _stressBaselineKey = StressService.BaselineKey(Gateway, _stressModel, _stressReasoningOn);
        _stressBaseline = StressService.Capture(_stressSummary);
        _perfBaselines[_stressBaselineKey] = _stressBaseline;
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不阻断 */ }
        UpdateStressBaselineLabel();
        StressStatus.Text = "已把本次结果保存为该模型 / 端点的历史基线";
    }

    private string? BuildStressReportHtml()
    {
        if (_stressSummary is null) return null;
        return Reports.StressHtml(_stressModel, Gateway, _stressProtocol, _stressRepeat,
            _stressResults, _stressSummary, _stressPerf, _stressOverall, _stressEvalTier, _stressBaseline,
            _stressTime, _stressReasoningOn, _stressAutoBudget,
            StressService.TierLabel(_stressTier), _stressReasoningBasis,
            _stressRounds, OfficialNoteFor(_stressModel),
            ReasoningControl.EffortLabel(_stressCapability ?? ModelCapabilityRegistry.Resolve(_stressModel), _stressReasoningOn), _stressCapability);
    }

    private void ExportStressHtml_Click(object sender, RoutedEventArgs e)
    {
        var html = BuildStressReportHtml();
        if (html is null) return;
        var path = Save(this, "导出 HTML 报告", "HTML 文件|*.html|所有文件|*.*",
            $"场景与容量报告_{_stressTime:yyyyMMdd_HHmmss}.html");
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, html, Encoding.UTF8);
        StressStatus.Text = $"HTML 报告已保存：{path}";
    }

    private async void ExportStressPdf_Click(object sender, RoutedEventArgs e)
    {
        var html = BuildStressReportHtml();
        if (html is null) return;
        StressPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, html,
                $"场景与容量报告_{_stressTime:yyyyMMdd_HHmmss}.pdf", msg => StressStatus.Text = msg);
        }
        finally
        {
            StressPdfButton.IsEnabled = true;
        }
    }

    private void ExportStressMd_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        var path = Save(this, "导出 Markdown 报告", "Markdown 文件|*.md|所有文件|*.*",
            $"场景与容量报告_{_stressTime:yyyyMMdd_HHmmss}.md");
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, Reports.StressMarkdown(_stressModel, Gateway, _stressProtocol, _stressRepeat,
            _stressResults, _stressSummary, _stressPerf, _stressOverall, _stressEvalTier, _stressBaseline,
            _stressTime, _stressReasoningOn, _stressAutoBudget,
            StressService.TierLabel(_stressTier), _stressReasoningBasis,
            _stressRounds, OfficialNoteFor(_stressModel),
            ReasoningControl.EffortLabel(_stressCapability ?? ModelCapabilityRegistry.Resolve(_stressModel), _stressReasoningOn), _stressCapability),
            Encoding.UTF8);
        StressStatus.Text = $"Markdown 已保存：{path}";
    }

    private void ExportStressRaw_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        var path = Save(this, "导出原始 JSON", "JSON 文件|*.json|所有文件|*.*",
            $"场景与容量原始数据_{_stressTime:yyyyMMdd_HHmmss}.json");
        if (string.IsNullOrWhiteSpace(path)) return;
        var payload = new
        {
            time = _stressTime,
            base_url = Gateway,
            model = _stressModel,
            protocol = _stressProtocol,
            repeat = _stressRepeat,
            tier = _stressTier.ToString(),
            tier_label = StressService.TierLabel(_stressTier),
            reasoning_mode = _stressReasoningOn ? "on" : "off",
            reasoning_effort = ReasoningControl.EffortLabel(_stressCapability ?? ModelCapabilityRegistry.Resolve(_stressModel), _stressReasoningOn),
            reasoning_basis = _stressReasoningBasis,
            evaluation_tier = _stressEvalTier.ToString(),
            reasoning_model = _stressReasoningModel,
            max_tokens_effective = _stressAutoBudget,
            slo = StressService.Slo[_stressEvalTier],
            reference_baseline = StressService.HasBuiltInBaseline(_stressModel) ? StressService.BaselineLabel : null,
            self_baseline = _stressBaseline,
            scenarios = _stressResults.Select(r => new
            {
                key = r.Scenario.Key, name = r.Scenario.Name, group = r.Scenario.Group,
                concurrency = r.Scenario.Concurrency, input_tokens = StressService.ApproxInputTokens(r.Scenario),
                total = r.Total, success = r.Success, failed = r.Failed, error_rate = r.ErrorRate,
                latency_avg = r.AvgLatency, latency_p95 = r.P95, ttft_p50 = r.TtftP50, ttft_p99 = r.TtftP99,
                http_counts = r.HttpCounts, error_kinds = r.ErrorKinds,
            }),
            summary = _stressSummary,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        StressStatus.Text = $"原始数据已保存：{path}";
    }

    // ── 模型掺水检测 ─────────────────────────────────────────────

    private async void StartAuth_Click(object sender, RoutedEventArgs e)
    {
        if (_authCts is not null) return;
        var model = AuthModelBox.Text.Trim();
        if (model.Length == 0)
        {
            MessageBox.Show(this, "请填写或选择要检测的模型", "参数错误");
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }
        var proto = ResolvedProtocol;
        if (proto != "anthropic")
        {
            var go = MessageBox.Show(this,
                "当前协议不是 Anthropic Messages。缓存读写与思考签名两项会被跳过，只检查响应格式。\n\n" +
                "检测 Claude 中转时，请先把顶部「协议」切换为 Anthropic。是否仍要继续？",
                "协议提示", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (go != MessageBoxResult.Yes) return;
        }

        _authCts = new CancellationTokenSource();
        AuthStartButton.IsEnabled = false;
        AuthStopButton.IsEnabled = true;
        AuthExportButton.IsEnabled = AuthPdfButton.IsEnabled = false;
        AuthCheckList.ItemsSource = null;
        AuthEmptyState.Visibility = Visibility.Visible;
        AuthRawBox.Text = "";
        AuthRawBox.Visibility = Visibility.Collapsed;
        AuthStatusText.Text = "准备检测…";
        AuthEtaText.Text = "";
        var started = DateTime.Now;

        try
        {
            var progress = new Progress<string>(text => AuthStatusText.Text = text);
            var report = await AuthenticityTest.RunAsync(Gateway, ApiKeyBox.Password, model, proto,
                progress, _authCts.Token);
            _authReport = report;
            AuthCheckList.ItemsSource = report.Checks;
            AuthEmptyState.Visibility = report.Checks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AuthRawBox.Visibility = Visibility.Visible;
            AuthRawBox.Text = string.Join("\n\n",
                report.Checks.Where(c => c.Raw.Length > 0)
                    .Select(c => $"【{c.Name}】\n{c.Raw}"))
                is { Length: > 0 } raw ? ApiClient.Truncate(raw, 5000) : "（无原始响应）";

            var pass = report.Checks.Count(c => c.Status == AuthCheckStatus.Pass);
            var fail = report.Checks.Count(c => c.Status == AuthCheckStatus.Fail);
            AuthStatusText.Text = fail > 0
                ? $"检测完成：{fail} 项未通过，{pass} 项通过"
                : $"检测完成：{pass} 项通过，其余为警告/跳过";
            AuthEtaText.Text = $"用时 {(DateTime.Now - started).TotalSeconds:F1}s" +
                               (report.ReturnedModel.Length > 0 ? $" · 返回模型 {report.ReturnedModel}" : "");
            AuthExportButton.IsEnabled = AuthPdfButton.IsEnabled = true;
            var warn = report.Checks.Count(c => c.Status == AuthCheckStatus.Warn);
            SaveHistoryEntry("掺水检测", report.Model, report.Model, Gateway, ProtocolLabel,
                fail > 0 ? "失败" : "成功",
                $"通过 {pass} · 警告 {warn} · 失败 {fail}",
                Reports.AuthenticityHtml(report), report);
        }
        catch (OperationCanceledException)
        {
            AuthStatusText.Text = "已停止";
        }
        catch (Exception ex)
        {
            AuthStatusText.Text = "检测失败";
            MessageBox.Show(this, ex.Message, "检测失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            AuthStartButton.IsEnabled = true;
            AuthStopButton.IsEnabled = false;
            _authCts?.Dispose();
            _authCts = null;
        }
    }

    private void StopAuth_Click(object sender, RoutedEventArgs e)
    {
        _authCts?.Cancel();
        AuthStatusText.Text = "正在停止…";
    }

    private void ClearAuth_Click(object sender, RoutedEventArgs e)
    {
        _authReport = null;
        AuthCheckList.ItemsSource = null;
        AuthEmptyState.Visibility = Visibility.Visible;
        AuthRawBox.Text = "";
        AuthRawBox.Visibility = Visibility.Collapsed;
        AuthExportButton.IsEnabled = AuthPdfButton.IsEnabled = false;
        AuthStatusText.Text = "就绪";
        AuthEtaText.Text = "";
    }

    private void ExportAuth_Click(object sender, RoutedEventArgs e)
    {
        if (_authReport is null) return;
        var path = Save(this, "导出掺水检测报告", "HTML 文件|*.html|所有文件|*.*",
            $"模型掺水检测报告_{_authReport.At:yyyyMMdd_HHmmss}.html");
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, Reports.AuthenticityHtml(_authReport), Encoding.UTF8);
        AuthStatusText.Text = $"报告已保存：{path}";
    }

    private async void ExportAuthPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_authReport is null) return;
        AuthPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, Reports.AuthenticityHtml(_authReport),
                $"模型掺水检测报告_{_authReport.At:yyyyMMdd_HHmmss}.pdf", msg => AuthStatusText.Text = msg);
        }
        finally
        {
            AuthPdfButton.IsEnabled = true;
        }
    }
}
