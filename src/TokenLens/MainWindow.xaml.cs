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
using System.Windows.Threading;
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
        if (_benchOfficialReasoning)
            return Loc.T("对标官方（按各模型官方默认口径，不额外干预强度）",
                "Official-aligned (uses each model's official defaults without overriding effort)");
        if (_benchReasoningOn != true)
            return (_benchReasoningOn == false ? Loc.T("关闭", "Off") : Loc.T("按模型默认（不干预）", "Model default (no override)"))
                   + Loc.T("；思考强度不干预", "; reasoning effort not overridden");
        var level = BenchEffortBox.SelectedIndex switch
        {
            1 => Loc.T("低", "Low"),
            2 => Loc.T("中", "Medium"),
            3 => Loc.T("高", "High"),
            4 => Loc.T("最高", "Max"),
            _ => Loc.T("默认", "Default"),
        };
        if (_benchEffort is null)
            return Loc.T("开启；强度 官方默认（DeepSeek high / Kimi K3 max / GLM max / OpenAI medium）",
                "On; effort Official default (DeepSeek high / Kimi K3 max / GLM max / OpenAI medium)");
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
            ? Loc.F("开启；强度 {0}（{1}）", "On; effort {0} ({1})",
                level, string.Join(Loc.T("、", ", "), pairs))
            : Loc.F("开启；强度 {0}（所选模型未识别到强度参数，未下发）",
                "On; effort {0} (no effort parameter recognized for the selected models; not sent)", level);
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

        status?.Invoke(Loc.F("正在实测模型能力（0/{0}）…", "Probing model capabilities (0/{0})…", todo.Count));
        var done = 0;
        var gate = new SemaphoreSlim(3);
        var tasks = todo.Select(async model =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var index = Interlocked.Increment(ref done);
                status?.Invoke(Loc.F("正在实测模型能力（{0}/{1}）：{2}",
                    "Probing model capabilities ({0}/{1}): {2}", index, todo.Count, model));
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
                    ThinkingMode.Always => Loc.T("强制思考", "Forced thinking"),
                    ThinkingMode.Optional when p.Cap.DefaultOn == true => Loc.T("可关闭（默认开）", "Can disable (on by default)"),
                    ThinkingMode.Optional => Loc.T("可关闭（默认关）", "Can disable (off by default)"),
                    ThinkingMode.None => Loc.T("无思考", "No thinking"),
                    _ => Loc.T("未判定", "Undetermined"),
                };
                return $"{p.Model}={mode}";
            })
            .Distinct()
            .ToList();
        return parts.Count > 0 ? Loc.T("实测：", "Probed: ") + string.Join(Loc.T("、", ", "), parts) : "";
    }

    /// <summary>只有显式「开启」推理时强度才有意义；关闭 / 按模型默认 / 对标官方都不下发强度。</summary>
    private void UpdateBenchEffortState()
    {
        BenchEffortBox.IsEnabled = BenchReasoningBox.SelectedIndex == 1;
        BenchEffortBox.ToolTip = BenchEffortBox.IsEnabled
            ? Loc.T("思考强度（按厂商映射：DeepSeek low/high/max，Kimi K3 low/high/max，GLM low/high/max，OpenAI low/medium/high/xhigh）；选「默认」则用官方默认档。",
                "Reasoning effort (mapped by vendor: DeepSeek low/high/max, Kimi K3 low/high/max, GLM low/high/max, OpenAI low/medium/high/xhigh); choose 'Default' to use the official default level.")
            : Loc.T("仅在「推理」选择「开启」时可调；关闭或按模型默认时不干预强度。",
                "Available only when Reasoning is set to On; effort is not overridden when Off or Model default.");
    }

    private static string[] CreateStressTierItems() => new[]
    {
        Loc.T("自动识别", "Auto-detect"),
        Loc.T("极速档 · flash/lite/mini", "Turbo · flash/lite/mini"),
        Loc.T("标准档", "Standard"),
        Loc.T("旗舰档 · pro/plus/max", "Flagship · pro/plus/max"),
        Loc.T("验收标准 99.9%", "Acceptance 99.9%"),
    };

    private static string[] CreateStressReasoningItems() => new[]
    {
        Loc.T("关闭（默认）", "Off (default)"),
        Loc.T("开启", "On"),
        Loc.T("自动判断", "Auto"),
        Loc.T("对标官方", "Official-aligned"),
    };

    private static string[] CreateBenchReasoningItems() => new[]
    {
        Loc.T("关闭（默认）", "Off (default)"),
        Loc.T("开启", "On"),
        Loc.T("按模型默认", "Model default"),
        Loc.T("对标官方", "Official-aligned"),
    };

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
        public string 目标速率 { get; set; } = "";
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
        public string 置信度 { get; set; } = "";
    }

    public sealed class StressRow
    {
        public string 轮次 { get; set; } = "";
        public string 场景 { get; set; } = "";
        public string 分组 { get; set; } = "";
        public string 并发 { get; set; } = "";
        public string 成功总 { get; set; } = "";
        public string 置信度 { get; set; } = "";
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
    private DispatcherTimer? _benchLoadTimer;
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
    private List<ConnectionHistoryEntry> _connectionHistory = new();
    private Button? _historyAnchor;
    private bool _chatBusy;

    /// <summary>连接条历史记录下拉中的一行（Base URL + API Key 成对保存）。</summary>
    public sealed class ConnectionHistoryItem
    {
        public string Gateway { get; init; } = "";
        public string ApiKey { get; init; } = "";
        public string Protocol { get; init; } = "openai";
        public string Display { get; init; } = "";
    }

    public MainWindow()
    {
        InitializeComponent();
        UpdateAssessmentCacheInfoText();
        UpdateSidebarWidth();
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
        _connectionHistory = config.ConnectionHistory ?? new();
        _compareLabels = config.CompareLabels ?? new Dictionary<string, string>();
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
            "rate" => 1, "ladder" => 2, "burst" => 3, "mixed" => 4, "duration" => 5, _ => 0,
        };
        BenchLoadRateBox.Text = Math.Clamp(config.BenchLoadRate, 0.1, 1000).ToString("0.#");
        BenchLoadDurationBox.Text = Math.Clamp(config.BenchLoadDuration > 0 ? config.BenchLoadDuration : 600, 1, 86400).ToString("0.#");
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
        StressTierBox.ItemsSource = CreateStressTierItems();
        StressTierBox.SelectedIndex = 0;
        StressReasoningBox.ItemsSource = CreateStressReasoningItems();
        StressReasoningBox.SelectedIndex = (config.StressReasoningMode ?? "off").ToLowerInvariant() switch
        {
            "on" => 1,
            "auto" => 2,
            "official" => 3,
            _ => 0,
        };
        StressRoundsBox.Text = Math.Max(1, config.StressRounds).ToString();
        BenchReasoningBox.ItemsSource = CreateBenchReasoningItems();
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
        RefreshAssessmentCheckpointCard();
        SampleAssets.EnsureAtExeDir();
        _initializing = false;
        if (MainTabs.SelectedIndex < 0)
        {
            NavTest.SelectedIndex = 0;
        }
        StatusBar.Text = Loc.T("就绪", "Ready");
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
        Loc.Changed += (_, _) => OnLanguageChanged();

        var tabArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--tab="));
        if (tabArg is not null)
        {
            var raw = tabArg[6..];
            var compareView = raw.EndsWith(":compare", StringComparison.OrdinalIgnoreCase);
            var loadView = raw.EndsWith(":load", StringComparison.OrdinalIgnoreCase);
            var indexText = loadView || compareView ? raw[..raw.IndexOf(':')] : raw;
            if (int.TryParse(indexText, out var index) && index >= 0 && index < MainTabs.Items.Count)
            {
                MainTabs.SelectedIndex = index;
                if (index == 2)
                {
                    if (loadView) BenchViewLoadButton.IsChecked = true;
                    else BenchViewBasicButton.IsChecked = true;
                }
                SelectNavForTab(index);
                if (index == 7 && compareView) SetAssessmentSubView(true);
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
            var switchLangArg = Environment.GetCommandLineArgs()
                .FirstOrDefault(a => a.StartsWith("--switch-lang=", StringComparison.Ordinal));
            Loaded += async (_, _) =>
            {
                await Task.Delay(900);
                try
                {
                    if (switchLangArg is not null)
                    {
                        Loc.Apply(switchLangArg["--switch-lang=".Length..], persist: false);
                        await Task.Delay(500);
                    }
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
                            ? new HelpDialog(Loc.T("指标说明 · 快速摸底", "Metrics Guide · Quick Check"), MetricGlossary.BenchmarkHelp, this)
                            : new HelpDialog(Loc.T("指标说明 · 场景回归", "Metrics Guide · Scenario Regression"), MetricGlossary.StressHelp, this);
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

    // ------------------------------------------------------------------ 语言
    private void OpenLanguageMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = PlacementMode.Bottom,
        };
        var systemName = Loc.SystemPrefersChinese() ? "简体中文" : "English";
        AddLanguageItem(menu, Loc.ModeSystem,
            Loc.F("跟随系统（{0}）", "Follow system ({0})", systemName));
        AddLanguageItem(menu, Loc.ModeChinese, "简体中文");
        AddLanguageItem(menu, Loc.ModeEnglish, "English");
        menu.IsOpen = true;
    }

    private void AddLanguageItem(ContextMenu menu, string mode, string label)
    {
        var item = new MenuItem
        {
            Header = (Loc.Mode == mode ? "✓ " : "   ") + label,
            Tag = mode,
        };
        item.Click += (_, _) => ChangeLanguage(mode);
        menu.Items.Add(item);
    }

    private void ChangeLanguage(string mode)
    {
        Loc.Apply(mode);
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不阻断切换 */ }
    }

    /// <summary>语言切换后刷新代码里动态赋值的文案（XAML 静态文案由 {loc:T} 绑定自动刷新）。</summary>
    private void OnLanguageChanged()
    {
        UpdateSidebarWidth();
        UpdateConnectionSummary();
        UpdateConnectionHistoryTexts();
        RelocalizeComboBox(StressTierBox, CreateStressTierItems());
        RelocalizeComboBox(StressReasoningBox, CreateStressReasoningItems());
        RelocalizeComboBox(BenchReasoningBox, CreateBenchReasoningItems());
        RelocalizeComboBox(BenchEffortBox, ReasoningControl.EffortOptions);
        RelocalizeProfileCombos();
        RelocalizeScenarios();
        UpdateModelSelectionLabel();
        UpdateScenarioSelectionLabel();
        UpdateStressBaselineLabel();
        UpdateOfficialLabel();
        UpdateBenchEffortState();
        UpdateBenchLoadModeText();
        UpdateBenchAdvancedToggleText();
        UpdateBenchNetworkText();
        BenchView_Changed(this, new RoutedEventArgs());
        RefreshAssessmentLanguage();
        RefreshQuotaLanguage();
        RefreshCalculatorLanguage();
        RefreshHistoryLanguage();
        RefreshCompareLanguage();
        RefreshStressGridLanguage();
        var busy = _chatBusy
                   || !BenchStartButton.IsEnabled || !BenchLoadStartButton.IsEnabled
                   || !StressStartButton.IsEnabled || !GenStartButton.IsEnabled
                   || !AuthStartButton.IsEnabled;
        if (!busy) StatusBar.Text = Loc.T("就绪", "Ready");
    }

    /// <summary>英文导航标签更长，侧边栏适当加宽避免截断。</summary>
    private void UpdateSidebarWidth()
    {
        if (SidebarColumn is not null)
            SidebarColumn.Width = new GridLength(Loc.IsEnglish ? 236 : 216);
    }

    private static void RelocalizeComboBox(ComboBox box, string[] items)
    {
        if (box is null) return;
        var index = box.SelectedIndex;
        box.ItemsSource = items;
        if (index >= 0 && index < items.Length) box.SelectedIndex = index;
    }

    /// <summary>本地化基准档位下拉，保留选择但不改动用户填写的输出上限。</summary>
    private void RelocalizeProfileCombos()
    {
        if (BenchProfileBox is not null)
        {
            var index = BenchProfileBox.SelectedIndex;
            var wasInit = _initializing;
            _initializing = true;
            BenchProfileBox.ItemsSource = BenchmarkService.Profiles;
            if (index >= 0 && index < BenchProfileBox.Items.Count) BenchProfileBox.SelectedIndex = index;
            _initializing = wasInit;
            if (BenchProfileBox.SelectedItem is BenchmarkService.BenchProfile profile)
                ApplyBenchProfile(profile, setMaxTokens: false);
        }
        if (AssessmentProfileBox is not null)
        {
            var index = AssessmentProfileBox.SelectedIndex;
            AssessmentProfileBox.ItemsSource = BenchmarkService.Profiles;
            if (index >= 0 && index < AssessmentProfileBox.Items.Count) AssessmentProfileBox.SelectedIndex = index;
        }
    }

    /// <summary>重建场景名称/描述（按 Key 匹配保留勾选与单项参数覆盖）。</summary>
    private void RelocalizeScenarios()
    {
        if (_scenarios.Count == 0) return;
        var previous = _scenarios.ToDictionary(s => s.Scenario.Key, s => s);
        _scenarios.Clear();
        foreach (var scenario in StressService.DefaultScenarios())
        {
            if (previous.TryGetValue(scenario.Key, out var old))
            {
                scenario.Selected = old.Scenario.Selected;
                scenario.RepeatOverride = old.Scenario.RepeatOverride;
                scenario.ConcurrencyOverride = old.Scenario.ConcurrencyOverride;
                scenario.MaxTokensOverride = old.Scenario.MaxTokensOverride;
                scenario.DurationSeconds = old.Scenario.DurationSeconds;
                _scenarios.Add(new ScenarioItem { Scenario = scenario, IsSelected = old.IsSelected });
            }
            else
            {
                _scenarios.Add(new ScenarioItem { Scenario = scenario, IsSelected = scenario.EnabledByDefault });
            }
        }
    }

    /// <summary>语言切换后刷新深度压测结果表的表头与分组列（保留已有数据行）。</summary>
    private void RefreshStressGridLanguage()
    {
        if (StressGrid is null) return;
        BuildStressGrid();
        if (_stressResults is { Count: > 0 })
            StressGrid.ItemsSource = _stressResults.Select(ToStressRow).ToList();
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
        UpdateBenchAdvancedToggleText();
    }

    private void UpdateBenchAdvancedToggleText()
    {
        if (BenchAdvancedToggle is null || BenchAdvancedRow is null) return;
        BenchAdvancedToggle.Content = BenchAdvancedRow.Visibility == Visibility.Visible
            ? Loc.T("收起高级参数 ▴", "Hide advanced options ▴")
            : Loc.T("高级参数 ▾", "Advanced options ▾");
    }

    private void UpdateBenchNetworkText()
    {
        if (BenchNetworkText is null || _benchLatency is null) return;
        BenchNetworkText.Text = _benchLatency.Success
            ? Loc.F("网络质量：平均 RTT {0:F0} ms · 抖动 {1:F0} ms · 最小/最大 {2:F0}/{3:F0} ms",
                "Network quality: avg RTT {0:F0} ms · jitter {1:F0} ms · min/max {2:F0}/{3:F0} ms",
                _benchLatency.Avg, _benchLatency.Jitter, _benchLatency.Min, _benchLatency.Max)
            : Loc.T("网络质量：探测失败", "Network quality: probe failed");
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
            StatusBar.Text = Loc.T("连接配置已保存", "Connection settings saved");
            if (SaveConnectionButton is not null)
            {
                SaveConnectionButton.Content = Loc.T("已保存", "Saved");
                await Task.Delay(1500);
                if (SaveConnectionButton is not null && IsLoaded)
                    SaveConnectionButton.Content = Loc.T("保存", "Save");
            }
        }
        catch (Exception ex)
        {
            StatusBar.Text = Loc.T("连接配置保存失败", "Failed to save connection settings");
            MessageBox.Show(this, Loc.F("保存连接配置失败：{0}", "Failed to save connection settings: {0}", ex.Message),
                Loc.T("保存失败", "Save Failed"),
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
            2 => Loc.T("自动识别", "Auto"),
            _ => Loc.T("OpenAI 兼容", "OpenAI Compatible"),
        };
        var hasKey = ApiKeyBox.Password.Length > 0;
        var host = gateway;
        if (Uri.TryCreate(ApiClient.NormalizeBase(gateway), UriKind.Absolute, out var uri))
            host = uri.Host;
        if (string.IsNullOrWhiteSpace(gateway))
        {
            ConnectionSummary.Text = Loc.T("未配置连接", "No connection configured");
            ConnectionHint.Text = Loc.T("点击右侧配置端点与 API Key", "Click to configure endpoint and API Key on the right");
        }
        else
        {
            ConnectionSummary.Text = string.IsNullOrWhiteSpace(host) ? gateway : host;
            ConnectionHint.Text = $"{protocol} · " + (hasKey
                ? Loc.T("API Key 已配置", "API Key configured")
                : Loc.T("缺少 API Key", "API Key missing"));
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
    private string ProtocolLabel => Protocol == "anthropic" ? "Anthropic"
        : Protocol == "auto" ? Loc.T("自动识别", "Auto") : Loc.T("OpenAI 兼容", "OpenAI Compatible");

    // ------------------------------------------------------------------ 连接信息历史
    private void GatewayHistory_Click(object sender, RoutedEventArgs e)
        => ShowConnectionHistory((Button)sender);

    private void ApiKeyHistory_Click(object sender, RoutedEventArgs e)
        => ShowConnectionHistory((Button)sender);

    /// <summary>两个历史按钮共用同一份成对连接列表：选择一条即同时回填 Base URL、API Key 与协议。</summary>
    private void ShowConnectionHistory(Button anchor)
    {
        var current = new ConnectionHistoryEntry
        {
            Gateway = GatewayBox.Text.Trim(),
            ApiKey = ApiKeyBox.Password,
            Protocol = Protocol,
        };
        _connectionHistory = ConnectionHistoryHelper.Merge(_connectionHistory, current);

        UpdateConnectionHistoryTexts();
        var items = _connectionHistory.Select(entry => new ConnectionHistoryItem
        {
            Gateway = entry.Gateway,
            ApiKey = entry.ApiKey,
            Protocol = ConnectionHistoryHelper.NormalizeProtocol(entry.Protocol),
            Display = ConnectionHistoryHelper.Display(entry),
        }).ToList();
        ConnectionHistoryList.ItemsSource = items;
        ConnectionHistoryList.SelectedItem = null;
        var empty = items.Count == 0;
        ConnectionHistoryList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        ConnectionHistoryEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        _historyAnchor = anchor;
        ConnectionHistoryPopup.PlacementTarget = anchor;
        ConnectionHistoryPopup.IsOpen = true;
    }

    private void UpdateConnectionHistoryTexts()
    {
        if (ConnectionHistoryTitle is null) return;
        ConnectionHistoryTitle.Text = Loc.T(
            "连接历史（选择一条同时填入 Base URL 与 API Key；仅保存在本机，Key 只显示首尾字符）",
            "Connection history (select one to fill Base URL and API Key together; stored locally only, key masked)");
        if (ConnectionHistoryEmpty is not null)
            ConnectionHistoryEmpty.Text = Loc.T("暂无历史记录", "No history yet");
    }

    private void ConnectionHistory_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (ConnectionHistoryList.SelectedItem is not ConnectionHistoryItem item) return;
        GatewayBox.Text = item.Gateway;
        ApiKeyBox.Password = item.ApiKey;
        _apiKey = item.ApiKey;
        ProtocolBox.SelectedIndex = item.Protocol switch
        {
            "anthropic" => 1,
            "auto" => 2,
            _ => 0,
        };
        ConnectionHistoryPopup.IsOpen = false;
        ConnectionHistoryList.SelectedItem = null;
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响使用 */ }
    }

    private void DeleteHistory_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: ConnectionHistoryItem item }) return;
        var isCurrent = string.Equals(GatewayBox.Text.Trim(), item.Gateway, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(ApiKeyBox.Password, item.ApiKey, StringComparison.Ordinal);
        _connectionHistory.RemoveAll(entry =>
            string.Equals(entry.Gateway, item.Gateway, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(entry.ApiKey, item.ApiKey, StringComparison.Ordinal));
        if (isCurrent)
        {
            // 当前连接就在这条历史里：一并清空，避免关闭时再次被写回历史。
            GatewayBox.Text = "";
            ApiKeyBox.Password = "";
            _apiKey = "";
        }
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响使用 */ }
        ShowConnectionHistory(_historyAnchor ?? GatewayHistoryButton);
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

    private ApiConfig CollectConfig()
    {
        var connections = ConnectionHistoryHelper.Merge(_connectionHistory, new ConnectionHistoryEntry
        {
            Gateway = Gateway,
            ApiKey = ApiKeyBox.Password,
            Protocol = Protocol,
        });
        return new ApiConfig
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
            1 => "rate", 2 => "ladder", 3 => "burst", 4 => "mixed", 5 => "duration", _ => "fixed",
        },
        BenchBurstRamp = double.TryParse(BenchBurstRampBox.Text.Trim(), out var burstRamp) ? burstRamp : 10,
        BenchBurstHold = double.TryParse(BenchBurstHoldBox.Text.Trim(), out var burstHold) ? burstHold : 60,
        BenchLoadRate = double.TryParse(BenchLoadRateBox.Text.Trim(), out var loadRate) ? loadRate : 5,
        BenchLoadDuration = double.TryParse(BenchLoadDurationBox.Text.Trim(), out var loadDuration) && loadDuration > 0 ? loadDuration : 600,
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
        Language = Loc.PersistedMode,
        PerfBaselines = _perfBaselines,
        ConnectionHistory = connections,
        // 旧字段继续同步维护，保证降级旧版本时仍能读到分开的历史列表
        GatewayHistory = connections.Select(e => e.Gateway)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(ConnectionHistoryHelper.MaxItems).ToList(),
        ApiKeyHistory = connections.Select(e => e.ApiKey)
            .Distinct(StringComparer.Ordinal).Take(ConnectionHistoryHelper.MaxItems).ToList(),
        ModelCapabilityCache = _capabilityCache,
        CompareLabels = _compareLabels,
        RouteMode = ApiClient.RouteMode,
        IntranetDirect = true,
        };
    }

    private void CopyChatOutput_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ChatOutputBox.Text)) return;
        try { Clipboard.SetText(ChatOutputBox.Text); StatusBar.Text = Loc.T("已复制模型输出", "Model output copied"); }
        catch { StatusBar.Text = Loc.T("复制失败", "Copy failed"); }
    }

    private void CopyGenLog_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(GenLogBox.Text)) return;
        try { Clipboard.SetText(GenLogBox.Text); StatusBar.Text = Loc.T("已复制运行日志", "Run log copied"); }
        catch { StatusBar.Text = Loc.T("复制失败", "Copy failed"); }
    }

    // ------------------------------------------------------------------ 多模态对话
    private void BrowseChatFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("选择文件（可取消后发送纯文本）", "Select file (cancel to send plain text)"),
            Filter = Loc.T(
                "支持的文件|*.mp4;*.mov;*.avi;*.mkv;*.webm;*.flv;*.wmv;*.m4v;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.wma;*.amr;*.txt;*.md;*.json;*.csv;*.log;*.xml;*.yaml;*.yml|所有文件|*.*",
                "Supported files|*.mp4;*.mov;*.avi;*.mkv;*.webm;*.flv;*.wmv;*.m4v;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.wma;*.amr;*.txt;*.md;*.json;*.csv;*.log;*.xml;*.yaml;*.yml|All files|*.*"),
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
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        if (string.IsNullOrWhiteSpace(ApiKeyBox.Password))
        {
            MessageBox.Show(this, Loc.T("请填写 API Key", "Please enter an API Key"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var model = ChatModelBox.Text.Trim() is { Length: > 0 } m ? m : GenModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, Loc.T("请填写模型", "Please enter a model"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }

        ChatOutputBox.Clear();
        ChatStatus.Text = Loc.T("正在请求…", "Requesting…");
        _chatBusy = true;
        try
        {
            var (messages, system) = BuildChatMessages(ChatPromptBox.Text, ChatFileBox.Text);
            var result = await ApiClient.StreamChatAsync(Gateway, ApiKeyBox.Password, model,
                ResolvedProtocol, messages, system, 2000, 180);
            if (result.Ok)
            {
                ChatOutputBox.Text = result.Output;
                ChatStatus.Text = Loc.F(
                    "完成 · TTFT {0:F0} ms · {1} tokens · {2:F1} tok/s · {3:F2} s",
                    "Done · TTFT {0:F0} ms · {1} tokens · {2:F1} tok/s · {3:F2} s",
                    result.Ttft, result.Tokens, result.Tps, result.Elapsed / 1000);
            }
            else
            {
                ChatStatus.Text = Loc.T("请求失败", "Request failed");
                ChatOutputBox.Text = result.Error ?? Loc.T("未知错误", "Unknown error");
            }
        }
        catch (Exception ex)
        {
            ChatStatus.Text = Loc.T("请求失败", "Request failed");
            ChatOutputBox.Text = ex.Message;
        }
        finally
        {
            _chatBusy = false;
        }
    }

    private (JsonArray Messages, string System) BuildChatMessages(string prompt, string path)
        => MultimodalPayload.BuildMessages(prompt, path, ResolvedProtocol);

    // ------------------------------------------------------------------ 模型列表
    private async void RefreshModels_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        ApiClient.InvalidateRoutes();
        StatusBar.Text = Loc.T("正在拉取模型列表…", "Fetching model list…");
        try
        {
            var models = await ApiClient.FetchModelsAsync(Gateway, ApiKeyBox.Password, ResolvedProtocol);
            // 手动刷新以服务端列表为准：当前选中项若已不在新列表里，自动换成本类别的默认模型
            var switched = LoadModels(models, alignSelection: true);
            StatusBar.Text = Loc.F("已加载 {0} 个模型", "Loaded {0} models", models.Count) +
                             Loc.F("（对话 {0} · 文生图 {1} · 文生视频 {2}）",
                                 " (Chat {0} · Text-to-Image {1} · Text-to-Video {2})",
                                 ChatModelBox.Items.Count, ModelCountOf(ModelKind.Image), ModelCountOf(ModelKind.Video)) +
                             (switched ? Loc.T("；原选中模型不在新列表，已自动切换",
                                 "; previously selected model is not in the new list and was switched automatically") : "");
            try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响拉取 */ }
        }
        catch (Exception ex)
        {
            StatusBar.Text = Loc.T("拉取模型失败", "Failed to fetch models");
            MessageBox.Show(this, await NetworkErrorHintAsync(ex), Loc.T("拉取模型失败", "Failed to Fetch Models"),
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
            StatusBar.Text = Loc.F("已加载 {0} 个模型", "Loaded {0} models", models.Count);
        }
        catch
        {
            StatusBar.Text = Loc.T("就绪（模型列表拉取失败，可点「拉取模型」重试）",
                "Ready (failed to fetch models; click 'Fetch Models' to retry)");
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
        BenchModelsBox.Text = Loc.F("待测模型 · {0}", "Models to test · {0}", _models.Count(m => m.IsSelected));
        BenchModelsBox.ToolTip = Loc.T("点击打开待测模型选择弹窗", "Click to open the model picker");
    }

    private void OpenScenarioPicker_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ScenarioPickerWindow(_scenarios) { Owner = this };
        dialog.ShowDialog();
        UpdateScenarioSelectionLabel();
    }

    private void UpdateScenarioSelectionLabel()
    {
        StressScenariosButton.Content = Loc.F("选择测试项 · {0}", "Select scenarios · {0}",
            _scenarios.Count(s => s.IsSelected));
        StressScenariosButton.ToolTip = Loc.T("打开测试项选择弹窗；选中一行可设置单项重复 / 并发 / 输出",
            "Open the scenario picker; select a row to set per-scenario repeat / concurrency / output");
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
        var dialog = new OpenFolderDialog { Title = Loc.T("选择生成结果保存目录", "Select output folder") };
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
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var model = GenModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, Loc.T("请填写或拉取模型", "Please enter or fetch a model"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var prompt = GenPromptBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            MessageBox.Show(this, Loc.T("请填写提示词", "Please enter a prompt"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }

        var video = VideoRadio.IsChecked == true;
        var outDir = string.IsNullOrWhiteSpace(GenOutDirBox.Text) ? ConfigStore.DefaultOutputDir : GenOutDirBox.Text.Trim();
        _genCts = new CancellationTokenSource();
        GenStartButton.IsEnabled = false;
        GenStopButton.IsEnabled = true;
        GenReportButton.IsEnabled = false;
        GenLogBox.Clear();
        LogGen(Loc.F("开始{0}：{1}", "Starting {0}: {1}",
            video ? Loc.T("文生视频", "text-to-video") : Loc.T("文生图", "text-to-image"), model));
        LogGen(Loc.F("输出目录：{0}", "Output directory: {0}", outDir));
        GenStatus.Text = Loc.T("正在调用生成接口…", "Calling generation API…");
        StatusBar.Text = Loc.T("正在生成…", "Generating…");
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
            GenStatus.Text = Loc.T("已取消", "Canceled");
        }
        catch (Exception ex)
        {
            GenStatus.Text = Loc.T("生成失败", "Generation failed");
            LogGen(Loc.F("生成失败：{0}", "Generation failed: {0}", ex.Message));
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
            LogGen(Loc.F("已导出 {0} 个示例素材到 {1}", "Exported {0} sample assets to {1}",
                files.Count, SampleAssets.ExeSamplesDir));
            foreach (var file in files) LogGen($"  {file}");
            GenStatus.Text = Loc.F("示例素材已导出：{0} 个文件", "Sample assets exported: {0} files", files.Count);
            try { Process.Start("explorer.exe", SampleAssets.ExeSamplesDir); } catch { /* 打开目录失败不阻断 */ }
        }
        catch (Exception ex)
        {
            GenStatus.Text = Loc.T("导出示例素材失败", "Failed to export sample assets");
            LogGen(Loc.F("导出示例素材失败：{0}", "Failed to export sample assets: {0}", ex.Message));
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
            StatusBar.Text = Loc.F("打开素材目录失败：{0}", "Failed to open samples folder: {0}", ex.Message);
        }
    }

    private void StopGen_Click(object sender, RoutedEventArgs e)
    {
        _genCts?.Cancel();
        LogGen(Loc.T("正在停止…（等待当前请求返回）", "Stopping… (waiting for the current request to finish)"));
    }

    private void FinishGen(GenResult result)
    {
        _lastGenResult = result;
        GenReportButton.IsEnabled = true;
        var kind = result.Kind == "video"
            ? Loc.T("文生视频", "text-to-video")
            : Loc.T("文生图", "text-to-image");
        if (result.Ok)
        {
            LogGen(Loc.F("{0}完成，耗时 {1:F2}s，HTTP {2}", "{0} completed in {1:F2}s, HTTP {2}",
                kind, result.ElapsedMs / 1000, result.StatusCode));
            foreach (var file in result.Files) LogGen(Loc.F("已保存：{0}", "Saved: {0}", file));
            foreach (var url in result.Urls) LogGen(Loc.F("原始链接：{0}", "Source URL: {0}", url));
            GenStatus.Text = Loc.F("{0}完成，共 {1} 个文件", "{0} completed, {1} file(s)", kind, result.Files.Count);
            if (result.Files.Count > 0) ShowGenPreview(result.Files[0]);
            _genHistory.Add(result);
            GenCompareButton.IsEnabled = GenPdfButton.IsEnabled = GenClearHistoryButton.IsEnabled = true;
            LogGen(Loc.F("已加入对比记录（共 {0} 条），可点「对比报告」导出",
                "Added to comparison history ({0} entries); click 'Compare Report' to export", _genHistory.Count));
        }
        else
        {
            LogGen(Loc.F("{0}失败：{1}", "{0} failed: {1}", kind, result.Error));
            GenStatus.Text = Loc.F("{0}失败", "{0} failed", kind);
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
        var kind = _lastGenResult.Kind == "video"
            ? Loc.T("文生视频", "text-to-video")
            : Loc.T("文生图", "text-to-image");
        var path = Save(this, Loc.T("导出 Markdown 报告", "Export Markdown Report"),
            Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"),
            Loc.F("{0}报告_{1}.md", "{0}-report_{1}.md", kind, DateTime.Now.ToString("yyyyMMdd_HHmmss")));
        if (string.IsNullOrWhiteSpace(path)) return;
        var sb = new StringBuilder();
        sb.AppendLine(Loc.F("# 多模态测试报告（{0}）", "# Multimodal Test Report ({0})", kind)).AppendLine();
        sb.AppendLine(Loc.F("- 生成时间：{0}", "- Generated at: {0}", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
        sb.AppendLine(Loc.F("- 模型：`{0}`", "- Model: `{0}`", _lastGenResult.Model));
        sb.AppendLine(Loc.F("- 结果：{0}", "- Result: {0}",
            _lastGenResult.Ok ? Loc.T("成功", "Success") : Loc.T("失败", "Failed")));
        sb.AppendLine(Loc.F("- 耗时：{0:F2} s", "- Elapsed: {0:F2} s", _lastGenResult.ElapsedMs / 1000));
        if (_lastGenResult.TaskId.Length > 0) sb.AppendLine(Loc.F("- 任务 ID：`{0}`", "- Task ID: `{0}`", _lastGenResult.TaskId));
        if (_lastGenResult.Error.Length > 0) sb.AppendLine(Loc.F("- 错误：{0}", "- Error: {0}", _lastGenResult.Error));
        foreach (var file in _lastGenResult.Files) sb.AppendLine(Loc.F("- 文件：`{0}`", "- File: `{0}`", file));
        File.WriteAllText(path, sb.ToString());
        GenStatus.Text = Loc.F("报告已保存：{0}", "Report saved: {0}", path);
    }

    private void ExportGenCompare_Click(object sender, RoutedEventArgs e)
    {
        if (_genHistory.Count == 0)
        {
            MessageBox.Show(this, Loc.T("还没有生成记录，先跑一次生成再导出对比报告",
                "No generation records yet. Run a generation before exporting the comparison report."), Loc.T("提示", "Notice"));
            return;
        }
        var path = Save(this, Loc.T("导出对比报告", "Export Comparison Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            Loc.F("多模态对比报告_{0}.html", "Multimodal-Comparison-Report_{0}.html", DateTime.Now.ToString("yyyyMMdd_HHmmss")));
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            GenStatus.Text = Loc.T("正在生成对比报告…", "Generating comparison report…");
            var html = Reports.GenCompareHtml(Gateway, _genHistory, DateTime.Now);
            File.WriteAllText(path, html, Encoding.UTF8);
            SaveHistoryEntry(Loc.T("多模态对比", "Multimodal Comparison"),
                Loc.F("{0} 条生成记录", "{0} generation records", _genHistory.Count),
                string.Join(", ", _genHistory.Select(x => x.Model).Distinct().Take(5)),
                Gateway, ProtocolLabel, _genHistory.Any(x => x.Ok) ? Loc.T("成功", "Success") : Loc.T("失败", "Failed"),
                Loc.F("成功 {0} / {1} 条生成记录", "{0} succeeded / {1} generation records", _genHistory.Count(x => x.Ok), _genHistory.Count),
                html, new { time = DateTime.Now, base_url = Gateway, protocol = ProtocolLabel, results = _genHistory });
            GenStatus.Text = Loc.F("对比报告已保存：{0}", "Comparison report saved: {0}", path);
            LogGen(Loc.F("对比报告已导出（{0} 条记录）：{1}", "Comparison report exported ({0} records): {1}", _genHistory.Count, path));
            if (MessageBox.Show(this,
                    Loc.F("报告已保存，包含 {0} 条生成记录。\n是否立即打开？",
                        "Report saved with {0} generation records.\nOpen it now?", _genHistory.Count),
                    Loc.T("导出完成", "Export Complete"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            GenStatus.Text = Loc.T("对比报告导出失败", "Failed to export comparison report");
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ExportGenComparePdf_Click(object sender, RoutedEventArgs e)
    {
        if (_genHistory.Count == 0)
        {
            MessageBox.Show(this, Loc.T("还没有生成记录，先跑一次生成再导出对比报告",
                "No generation records yet. Run a generation before exporting the comparison report."), Loc.T("提示", "Notice"));
            return;
        }
        GenPdfButton.IsEnabled = false;
        try
        {
            var html = Reports.GenCompareHtml(Gateway, _genHistory, DateTime.Now);
            await PdfExporter.ExportAsync(this, html,
                Loc.F("多模态对比报告_{0}.pdf", "Multimodal-Comparison-Report_{0}.pdf", DateTime.Now.ToString("yyyyMMdd_HHmmss")), msg =>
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
        if (MessageBox.Show(this, Loc.F("确定清空当前的 {0} 条生成记录？", "Clear all {0} generation records?", _genHistory.Count),
                Loc.T("清空记录", "Clear History"),
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _genHistory.Clear();
        GenCompareButton.IsEnabled = GenPdfButton.IsEnabled = GenClearHistoryButton.IsEnabled = false;
        GenStatus.Text = Loc.T("对比记录已清空", "Comparison history cleared");
        LogGen(Loc.T("已清空对比记录", "Comparison history cleared"));
    }

    // ------------------------------------------------------------------ 性能测评
    private void BuildBenchGrid()
    {
        BenchGrid.Columns.Clear();
        var numericColumns = new List<DataGridTextColumn>();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            (Loc.T("模型", "Model"), "模型", 190, ""),
            (Loc.T("首 Token (ms)", "TTFT (ms)"), "首Token", 105, MetricGlossary.Ttft),
            (Loc.T("生成速率 (tok/s)", "Generation Rate (tok/s)"), "生成速率", 125,
                Loc.T("输出 token ÷ 端到端耗时，含首包等待，适合评价整体体验。",
                    "Output tokens ÷ end-to-end time, including time to first token; reflects overall experience.")),
            ("TPOT (ms)", "每Token", 90, MetricGlossary.Tpot),
            ("Tokens", "Tokens", 80,
                Loc.T("本次响应的输出 token 数（优先取接口 usage，缺失时按字数估算）。",
                    "Output tokens for this response (prefers API usage; falls back to a character-based estimate when missing).")),
            (Loc.T("官方口径", "Official Profile"), "官方口径", 220,
                Loc.T("厂商公开发布的推理开关、输入模态与吞吐，仅作背景信息，不参与判定。",
                    "Vendor-published reasoning switch, input modalities, and throughput; for reference only, not part of evaluation.")),
            (Loc.T("状态", "Status"), "状态", 160,
                Loc.T("成功 / 截断（max_tokens 或 finish_reason=length）/ 失败原因。",
                    "Success / truncated (max_tokens or finish_reason=length) / failure reason.")),
        })
        {
            BenchGrid.Columns.Add(CreateGridTextColumn(header, prop, width, tip,
                BenchNumericProps.Contains(prop), numericColumns));
        }
        SetupGridSorting(BenchGrid, numericColumns.ToArray());
    }

    private void BuildBenchLoadGrid()
    {
        BenchLoadGrid.Columns.Clear();
        var numericColumns = new List<DataGridTextColumn>();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            (Loc.T("模型", "Model"), "模型", 170, ""),
            (Loc.T("模式", "Mode"), "模式", 110,
                Loc.T("固定并发 / 固定速率 / 自动阶梯 / 突发 / 混合 / 定时持续。",
                    "Fixed concurrency / fixed rate / auto ladder / burst / mixed / timed duration.")),
            (Loc.T("目标速率", "Target Rate"), "目标速率", 80,
                Loc.T("速率类模式的目标到达速率；实际成功速率见 QPS / RPM 列。固定并发与阶梯不设目标速率。",
                    "Target arrival rate for rate-based modes; actual success rate is in QPS / RPM. Fixed concurrency and ladder have no target rate.")),
            (Loc.T("并发", "Concurrency"), "并发", 60,
                Loc.T("该档位的并发数；固定速率模式下为最大在途上限。",
                    "Concurrency for this level; in fixed-rate mode it is the max in-flight limit.")),
            (Loc.T("请求/成功", "Requests/Success"), "请求成功", 90,
                Loc.T("总请求数 / 成功数；HTTP 200 但无任何输出按失败计。",
                    "Total requests / successes; HTTP 200 with no output counts as failure.")),
            (Loc.T("成功率", "Success Rate"), "成功率", 70,
                Loc.T("成功数 ÷ 总请求数。", "Successes ÷ total requests.")),
            ("QPS", "QPS", 70,
                Loc.T("总请求数 ÷ 墙钟（全部完成口径，含最后一个慢请求的尾流）。",
                    "Total requests ÷ wall-clock time (all-completed basis, including the tail of the last slow request).")),
            ("RPM", "RPM", 75,
                Loc.T("成功请求数 ÷ 墙钟 × 60；不足 60 秒为折算值。",
                    "Successful requests ÷ wall-clock time × 60; values under 60 s are extrapolated.")),
            ("TPM", "TPM", 85,
                Loc.T("（输入 + 输出 token）÷ 墙钟 × 60，对应厂商限流/计费口径；接口未返回 usage 时显示 —。",
                    "(Input + output tokens) ÷ wall-clock time × 60, matching the vendor rate-limit/billing basis; shows — when the API returns no usage.")),
            (Loc.T("输出 TPM", "Output TPM"), "输出TPM", 85,
                Loc.T("仅 completion token ÷ 墙钟 × 60，反映纯生成吞吐。",
                    "Completion tokens only ÷ wall-clock time × 60, reflecting pure generation throughput.")),
            (Loc.T("输出 tok/s", "Output tok/s"), "输出速率", 95,
                Loc.T("所有成功响应的输出 token 总量 ÷ 墙钟，反映并发下的聚合吞吐。",
                    "Total output tokens of all successful responses ÷ wall-clock time, reflecting aggregate throughput under concurrency.")),
            ("TTFT P50", "TTFT_P50", 88, MetricGlossary.Ttft),
            ("TTFT P90", "TTFT_P90", 88, MetricGlossary.Ttft + Loc.T(" P90 是生产常用的尾延迟口径。", " P90 is a commonly used production tail-latency metric.")),
            ("TTFT P95", "TTFT_P95", 88, MetricGlossary.Ttft + Loc.T(" P95 用于观察并发下的尾延迟。", " P95 is used to observe tail latency under concurrency.")),
            ("TTFT P99", "TTFT_P99", 88, MetricGlossary.Ttft + Loc.T(" P99。", " P99.")),
            ("TPOT P50", "TPOT_P50", 88, MetricGlossary.Tpot),
            (Loc.T("单请求 tok/s", "Per-request tok/s"), "单请求速率", 100,
                Loc.T("单个请求的解码速率中位数，对比基础测评可看并发衰减。",
                    "Median per-request decode rate; compare with Quick Check results to see concurrency degradation.")),
            ("TPS P95", "TPS_P95", 80,
                Loc.T("单流解码速率 P95；样本 <20 时显示 —。用于合同口径的平均 vs P95 对比。",
                    "Single-stream decode rate P95; shows — when samples < 20. Used for average vs P95 comparisons in contracts.")),
            ("TPS P99", "TPS_P99", 80,
                Loc.T("单流解码速率 P99；样本 <100 时显示 —。",
                    "Single-stream decode rate P99; shows — when samples < 100.")),
            (Loc.T("平均在途", "Avg In-flight"), "平均在途", 80,
                Loc.T("平均同时在线请求数 = Σ单请求耗时 ÷ 墙钟，反映长连接占用。",
                    "Average concurrent in-flight requests = Σ per-request elapsed ÷ wall-clock time; reflects long-lived connection usage.")),
            (Loc.T("时长 P90", "Duration P90"), "时长_P90", 90,
                Loc.T("单请求端到端耗时 P90；样本 <20 时显示 —。",
                    "Per-request end-to-end duration P90; shows — when samples < 20.")),
            (Loc.T("限流", "Throttled"), "限流", 55,
                Loc.T("HTTP 429 或显式限流错误的次数。", "Count of HTTP 429 or explicit rate-limit errors.")),
            (Loc.T("置信度", "Confidence"), "置信度", 95,
                Loc.T("按成功 TTFT 样本数：<20 低、<100 中、≥100 高；低样本档不参与自动停止的 P95 判定。",
                    "By successful TTFT samples: <20 low, <100 medium, ≥100 high; low-sample tiers are excluded from P95 auto-stop decisions.")),
            (Loc.T("错误", "Errors"), "错误", 160,
                Loc.T("该档位的失败类型与次数；成功时为空。", "Failure types and count for this level; empty when successful.")),
        })
        {
            BenchLoadGrid.Columns.Add(CreateGridTextColumn(header, prop, width, tip,
                BenchLoadNumericProps.Contains(prop), numericColumns));
        }
        SetupGridSorting(BenchLoadGrid, numericColumns.ToArray());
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

    // 数值列单元格：右对齐 + 窄列省略号 + 悬停看全文
    private static Style? _gridCellNumStyle;
    private static Style GridCellNumStyle
    {
        get
        {
            if (_gridCellNumStyle != null) return _gridCellNumStyle;
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            style.Setters.Add(new Setter(ToolTipService.ToolTipProperty,
                new System.Windows.Data.Binding("Text")
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(
                        System.Windows.Data.RelativeSourceMode.Self)
                }));
            _gridCellNumStyle = style;
            return style;
        }
    }

    // ------------------------------------------------------------------ 表格数值列与排序
    private static readonly HashSet<string> BenchNumericProps = new(StringComparer.Ordinal)
    {
        "首Token", "生成速率", "每Token", "Tokens",
    };

    private static readonly HashSet<string> BenchLoadNumericProps = new(StringComparer.Ordinal)
    {
        "并发", "成功率", "QPS", "RPM", "TPM", "输出TPM", "输出速率",
        "TTFT_P50", "TTFT_P90", "TTFT_P95", "TTFT_P99", "TPOT_P50",
        "单请求速率", "TPS_P95", "TPS_P99", "平均在途", "时长_P90", "限流",
    };

    private static readonly HashSet<string> StressNumericProps = new(StringComparer.Ordinal)
    {
        "并发", "错误率", "平均", "P95", "TTFT_P50", "TTFT_P99", "解码速率",
    };

    private static readonly Dictionary<DataGrid, HashSet<DataGridColumn>> GridNumericColumns = new();
    private static readonly HashSet<DataGrid> GridSortingSubscribed = new();
    private static bool _gridSortUpdating;

    private DataGridTextColumn CreateGridTextColumn(string header, string prop, double width, string tip,
        bool numeric, List<DataGridTextColumn> numericColumns)
    {
        var column = new DataGridTextColumn
        {
            Header = HeaderWithTip(header, tip),
            Binding = new System.Windows.Data.Binding(prop),
            Width = width,
            ElementStyle = numeric ? GridCellNumStyle : GridCellTextStyle,
        };
        if (numeric)
        {
            var headerStyle = TryFindResource("NumGridColumnHeader") as Style
                ?? Application.Current?.TryFindResource("NumGridColumnHeader") as Style;
            if (headerStyle is not null) column.HeaderStyle = headerStyle;
            numericColumns.Add(column);
        }
        return column;
    }

    /// <summary>语言切换重建列后刷新数值列集合；每个 grid 只订阅一次 Sorting。</summary>
    private void SetupGridSorting(DataGrid grid, params DataGridTextColumn[] numericColumns)
    {
        GridNumericColumns[grid] = numericColumns.ToHashSet<DataGridColumn>();
        if (!GridSortingSubscribed.Add(grid)) return;
        grid.Sorting += Grid_NumericSorting;
    }

    private static void Grid_NumericSorting(object sender, DataGridSortingEventArgs e)
    {
        if (sender is not DataGrid grid || e.Column is null) return;
        if (_gridSortUpdating)
        {
            e.Handled = true;
            return;
        }
        // 非数值列沿用 WPF 默认排序（字典序 + 表头箭头）
        if (!GridNumericColumns.TryGetValue(grid, out var numericColumns) || !numericColumns.Contains(e.Column))
            return;

        e.Handled = true;
        var ascending = e.Column.SortDirection != ListSortDirection.Ascending;
        var prop = (e.Column as DataGridBoundColumn)?.Binding is System.Windows.Data.Binding binding
            ? binding.Path?.Path
            : null;
        if (string.IsNullOrEmpty(prop) || grid.ItemsSource is null) return;

        try
        {
            _gridSortUpdating = true;
            var rows = grid.ItemsSource.Cast<object>().ToList();
            var sorted = GridSortHelper.Sort(rows, row => row?.GetType().GetProperty(prop)?.GetValue(row)?.ToString(), ascending);
            grid.ItemsSource = sorted;

            foreach (var column in grid.Columns)
            {
                column.SortDirection = ReferenceEquals(column, e.Column)
                    ? (ascending ? ListSortDirection.Ascending : ListSortDirection.Descending)
                    : null;
            }
        }
        finally
        {
            _gridSortUpdating = false;
        }
    }

    private void ShowBenchMetricHelp_Click(object sender, RoutedEventArgs e)
        => new HelpDialog(Loc.T("指标说明 · 快速摸底", "Metrics Guide · Quick Check"), MetricGlossary.BenchmarkHelp, this).ShowDialog();

    private void ShowStressMetricHelp_Click(object sender, RoutedEventArgs e)
        => new HelpDialog(Loc.T("指标说明 · 场景回归", "Metrics Guide · Scenario Regression"), MetricGlossary.StressHelp, this).ShowDialog();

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
        BenchPageTitle.Text = load ? Loc.T("负载压测", "Load Test") : Loc.T("快速摸底", "Quick Check");
        BenchEmptyTitle.Text = load ? Loc.T("还没有压测结果", "No load test results yet") : Loc.T("还没有摸底结果", "No quick check results yet");
        BenchEmptyBody.Text = load
            ? Loc.T("选择模型后，点击「开始并发测试」。", "Select a model, then click 'Start Concurrency Test'.")
            : Loc.T("选择模型后，点击「开始摸底」。", "Select a model, then click 'Start Quick Check'.");
        BenchPageSubtitle.Text = load
            ? Loc.T("固定并发 / 速率 / 阶梯 / 突发 / 混合负载下的容量与时延",
                "Capacity and latency under fixed concurrency / rate / ladder / burst / mixed load")
            : Loc.T("快速摸底多个模型的连通性、首 Token 与生成速率",
                "Quickly check connectivity, first-token latency, and generation rate across models");
        BenchCrumbCurrent.Text = load
            ? Loc.T("综合压测 / 负载压测", "Load Testing / Load Test")
            : Loc.T("快速摸底", "Quick Check");
        BenchResultTitle.Text = load ? Loc.T("并发压测结果", "Concurrency Load Test Results") : Loc.T("摸底结果", "Quick Check Results");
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
            MessageBox.Show(this, Loc.T("请先拉取并选择待测模型", "Please fetch and select models to test first"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }

        var profile = BenchProfileBox.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        // 提示词内置，随负载档位固定，保证不同模型看到完全一致的题目
        var task = profile.Task;

        _benchProfileName = profile.Name;
        _benchProfileDetail = Loc.F("{0:0.#}K 输入 · ≤{1} 输出", "{0:0.#}K input · ≤{1} output",
            profile.InputTokens / 1000.0, profile.MaxTokens);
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
        BenchStatus.Text = Loc.T("正在探测网络…", "Probing network…");
        _loadResults = null;
        BenchGrid.ItemsSource = null;
        BenchLoadGrid.ItemsSource = null;
        BenchEmptyState.Visibility = Visibility.Visible;
        BenchGrid.Visibility = Visibility.Visible;
        BenchLoadGrid.Visibility = Visibility.Collapsed;
        BenchResultTitle.Text = Loc.T("测评结果", "Test Results");
        BenchProgressBar.IsIndeterminate = true;
        BenchProgressBar.Value = 0;
        BenchProgressText.Text = Loc.T("正在探测网络质量…", "Probing network quality…");
        BenchEtaText.Text = Loc.T("估算中", "Estimating");

        // 控件属性只能在 UI 线程读取，先进后台会抛「调用线程无法访问此对象」
        var gateway = Gateway;
        var apiKey = ApiKeyBox.Password;
        var proto = ResolvedProtocol;

        try
        {
            _benchLatency = await Task.Run(() => ApiClient.ProbeLatencyAsync(gateway, apiKey,
                proto, 10, _benchCts.Token), _benchCts.Token);
            UpdateBenchNetworkText();

            // 用户发起测试后才做能力实测（不在拉取模型时偷偷发请求）
            _benchCapabilities = await ResolveCapabilitiesAsync(models, gateway, apiKey, proto,
                text => BenchStatus.Text = text, _benchCts.Token);
            _benchReasoningLabel = BuildBenchReasoningLabel(models, _benchCapabilities);
            var capabilityNote = DescribeCapabilities(
                models.Select(m => (m, _benchCapabilities[m])));
            if (capabilityNote.Length > 0) _benchReasoningLabel += Loc.T("；", "; ") + capabilityNote;
            _benchReasoningNote = _benchReasoningOn == false
                ? string.Join(Loc.T("；", "; "), models.Select(m => _benchCapabilities[m])
                    .Where(c => c.ForcedThinking).Select(c => c.FamilyLabel).Distinct()
                    .Select(l => Loc.F("{0} 无法关闭推理，已用最低推理强度",
                        "{0} cannot disable reasoning; lowest reasoning effort used", l)))
                : "";

            BenchStatus.Text = Loc.F("正在测评 {0} 个模型…", "Testing {0} models…", models.Count);
            _benchStartedAt = DateTime.Now;
            SetBenchProgress(0, models.Count, Loc.T("等待首个模型返回…", "Waiting for the first model to respond…"));
            var progress = new Progress<(string Model, StreamResult? Result, int Done, int Total)>(p =>
            {
                BenchStatus.Text = Loc.F("已完成 {0}/{1}：{2}", "Completed {0}/{1}: {2}", p.Done, p.Total, p.Model);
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
                            ? Loc.T("成功（仅思考）", "Success (thinking only)")
                            : r.Truncated ? Loc.T("成功（截断）", "Success (truncated)") : Loc.T("成功", "Success"))
                        + (r.MaxTokens is int mt && mt > _benchMaxTokens
                            ? Loc.F(" · 预算→{0}", " · budget→{0}", mt) : "")
                        + (r.ReasoningChars > 0
                            ? (_benchReasoningOn == false
                                ? Loc.T(" · 仍含思考（关不掉）", " · still includes thinking (cannot disable)")
                                : Loc.T(" · 含思考", " · includes thinking"))
                            : ""))
                    : ApiClient.Truncate(r.Error ?? Loc.T("失败", "Failed"), 80),
            }).ToList();
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressBar.Value = BenchProgressBar.Maximum;
            BenchProgressText.Text = Loc.F("完成 {0}/{1}", "Completed {0}/{1}", results.Count, results.Count);
            BenchEtaText.Text = Loc.F("总用时 {0}", "Total time {0}", FormatDuration(DateTime.Now - _benchStartedAt));
            BenchStatus.Text = Loc.F("测评完成：成功 {0} / {1}", "Assessment complete: {0} / {1} succeeded",
                    results.Count(r => r.Ok), results.Count)
                + (_benchReasoningNote.Length > 0 ? Loc.F("（{0}）", " ({0})", _benchReasoningNote) : "");
            UpdateBenchExportState();
            var okCount = results.Count(r => r.Ok);
            var avgTtft = results.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value)
                .DefaultIfEmpty(double.NaN).Average();
            var avgTps = results.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value)
                .DefaultIfEmpty(double.NaN).Average();
            SaveHistoryEntry(Loc.T("快速摸底", "Quick Check"),
                Loc.F("{0} 个模型", "{0} models", models.Count), string.Join(", ", models),
                gateway, ProtocolLabel,
                okCount == results.Count ? Loc.T("成功", "Success")
                    : okCount > 0 ? Loc.T("部分失败", "Partial Failure") : Loc.T("失败", "Failed"),
                Loc.F("成功 {0}/{1} · 平均首 Token {2} · 平均 {3:F1} tok/s",
                    "{0}/{1} succeeded · avg first token {2} · avg {3:F1} tok/s",
                    okCount, results.Count, double.IsNaN(avgTtft) ? "—" : $"{avgTtft:F0} ms", avgTps),
                BuildBenchReportHtml(),
                new { kind = "quick", time = _benchTime, base_url = gateway, protocol = ProtocolLabel,
                    concurrency = _benchConcurrency, repeat = _benchRepeat, max_tokens = _benchMaxTokens, results });
        }
        catch (OperationCanceledException)
        {
            StopBenchDurationTimer();
            BenchStatus.Text = Loc.T("已停止", "Stopped");
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = Loc.T("已停止", "Stopped");
            BenchEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _benchStartedAt));
        }
        catch (Exception ex)
        {
            BenchStatus.Text = Loc.T("测评失败", "Assessment failed");
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = Loc.T("测评失败", "Assessment failed");
            BenchEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _benchStartedAt));
            MessageBox.Show(this, ex.Message, Loc.T("测评失败", "Assessment Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            StopBenchDurationTimer();
            BenchStartButton.IsEnabled = true;
            BenchLoadStartButton.IsEnabled = true;
            BenchStopButton.IsEnabled = false;
            SetBenchViewEnabled(true);
            UpdateBenchExportState();
            _benchCts?.Dispose();
            _benchCts = null;
        }
    }

    private void BenchLoadMode_Changed(object sender, SelectionChangedEventArgs e) => UpdateBenchLoadModeText();

    private void UpdateBenchLoadModeText()
    {
        if (BenchLoadRoundsPanel is null || BenchLoadRatePanel is null || BenchLoadTotalPanel is null
            || BenchLoadBurstPanel is null || BenchLoadDurationPanel is null
            || BenchLoadConcurrencyLabel is null || BenchLoadHint is null
            || BenchLoadModeBox is null)
            return;
        var mode = BenchLoadModeBox.SelectedIndex;
        var rateMode = mode is 1 or 3 or 4;
        var burstMode = mode == 3;
        var durationMode = mode == 5;
        BenchLoadRoundsPanel.Visibility = mode is 0 or 2 ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadRatePanel.Visibility = rateMode ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadTotalPanel.Visibility = mode is 1 or 4 ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadBurstPanel.Visibility = burstMode ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadDurationPanel.Visibility = durationMode ? Visibility.Visible : Visibility.Collapsed;
        BenchLoadConcurrencyLabel.Text = rateMode ? Loc.T("最大在途", "Max In-flight") : Loc.T("并发", "Concurrency");
        BenchLoadHint.Text = mode switch
        {
            1 => Loc.T("泊松到达；实际在途超过上限时排队，墙钟包含未完成的尾流",
                "Poisson arrivals; requests queue when in-flight exceeds the limit; wall-clock time includes unfinished tails"),
            2 => Loc.T("1→2→4…直到所选并发；持续失败（失败≥2 且失败率≥1%）或 P95 首字超体验阈值/基线 5 倍时自动停止",
                "1→2→4… up to the selected concurrency; stops on sustained failures (≥2 failures and ≥1% failure rate) or P95 TTFT over the experience threshold / 5× baseline"),
            3 => Loc.T("从 0 线性爬升到目标速率并保持；观察突发限速、429 与排队情况",
                "Ramp linearly from 0 to the target rate and hold; observe burst throttling, 429s, and queueing"),
            4 => Loc.T("30% 轻量对话 + 40% 标准负载 + 30% Agent 4K，按权重随机混合",
                "30% light chat + 40% standard load + 30% Agent 4K, randomly mixed by weight"),
            5 => Loc.T("固定并发持续指定时长；按时间推进进度，用于持续容量与长时间稳定性观察",
                "Fixed concurrency for a set duration; time-based progress for sustained capacity and long-run stability"),
            _ => Loc.T("固定请求数：并发 × 轮次；针对当前选中的单个模型执行",
                "Fixed request count: concurrency × rounds; runs against the currently selected single model"),
        };
    }

    /// <summary>并发/速率压测：固定并发、固定速率或自动阶梯，针对单个模型执行。</summary>
    private async void StartLoadTest_Click(object sender, RoutedEventArgs e)
    {
        var model = BenchLoadModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, Loc.T("请先拉取并选择待测模型", "Please fetch and select a model to test first"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var models = new List<string> { model };
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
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
            5 => LoadMode.Duration,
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
        var duration = Math.Clamp(double.TryParse(BenchLoadDurationBox.Text.Trim(), out var durationValue)
            ? durationValue : 600, 1, 86400);
        var randomizePrompt = BenchLoadNonceBox.IsChecked == true;
        var levels = mode == LoadMode.Ladder
            ? ConcurrencyService.BuildLadder(concurrency)
            : new[] { concurrency };
        var burstTotal = (int)Math.Clamp(Math.Round(rate * (burstRamp * 0.5 + burstHold)), 1, 5000);
        var perModel = mode switch
        {
            LoadMode.Rate or LoadMode.Mixed => totalRequests,
            LoadMode.Burst => burstTotal,
            LoadMode.Duration => 0,
            _ => levels.Sum(level => level * rounds),
        };
        var planned = perModel;
        var estimatedTotal = mode == LoadMode.Duration
            ? Math.Max(1, (int)Math.Round(concurrency * duration / 8.0))
            : planned;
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
            DurationSeconds = duration,
            MixClasses = mode == LoadMode.Mixed ? mixClasses : null,
            AutoStop = BenchLoadAutoStopCheck.IsChecked != false,
            TimeoutSeconds = profile.TimeoutSeconds,
        };
        if (planned > 800 || (mode == LoadMode.Duration && (duration >= 60 || concurrency >= 32)))
        {
            var shape = mode switch
            {
                LoadMode.Rate => Loc.F("按 {0:0.#} req/s 发 {1} 个请求", "{1} requests at {0:0.#} req/s", rate, totalRequests),
                LoadMode.Ladder => Loc.F("阶梯并发 {0}（每级 {1} 轮）", "Ladder concurrency {0} ({1} rounds per level)",
                    string.Join("→", levels), rounds),
                LoadMode.Burst => Loc.F("从 0 爬升到 {0:0.#} req/s（{1:0.#}s），保持 {2:0.#}s",
                    "Ramp from 0 to {0:0.#} req/s ({1:0.#}s), hold {2:0.#}s", rate, burstRamp, burstHold),
                LoadMode.Mixed => Loc.F("按 30/40/30 混合负载发 {0} 个请求（最大在途 {1}）",
                    "Send {0} requests with 30/40/30 mixed load (max in-flight {1})", totalRequests, concurrency),
                LoadMode.Duration => Loc.F("{0} 路并发持续 {1:0.#} 秒", "{0} concurrent streams for {1:0.#} s", concurrency, duration),
                _ => Loc.F("每个模型 {0} 路 × {1} 轮", "{0} concurrent streams × {1} rounds per model", concurrency, rounds),
            };
            var ok = MessageBox.Show(this,
                Loc.F("将对 {0} 执行压测：{1}，共约 {2} 个请求。\n", "Load test on {0}: {1}, about {2} requests total.\n",
                    model, shape, estimatedTotal) +
                Loc.T("高并发可能触发上游 429 限流或产生较多费用，是否继续？",
                    "High concurrency may trigger upstream 429 rate limits or incur higher costs. Continue?"),
                Loc.T("确认并发测试", "Confirm Concurrency Test"), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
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
        _benchProfileDetail = Loc.F("{0:0.#}K 输入 · ≤{1} 输出", "{0:0.#}K input · ≤{1} output",
            profile.InputTokens / 1000.0, profile.MaxTokens);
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
        BenchResultTitle.Text = Loc.T("并发压测结果", "Concurrency Load Test Results");
        BenchProgressBar.IsIndeterminate = true;
        BenchProgressBar.Value = 0;
        BenchProgressText.Text = Loc.T("正在探测网络质量…", "Probing network quality…");
        BenchEtaText.Text = Loc.T("估算中", "Estimating");
        BenchStatus.Text = Loc.T("正在探测网络…", "Probing network…");
        BenchHtmlButton.IsEnabled = BenchPdfButton.IsEnabled = BenchMdButton.IsEnabled = BenchRawButton.IsEnabled = false;

        var gateway = Gateway;
        var apiKey = ApiKeyBox.Password;
        var proto = ResolvedProtocol;

        try
        {
            _benchLatency = await Task.Run(() => ApiClient.ProbeLatencyAsync(gateway, apiKey,
                proto, 10, _benchCts.Token), _benchCts.Token);
            UpdateBenchNetworkText();

            // 用户发起测试后才做能力实测
            BenchStatus.Text = Loc.T("正在识别模型推理口径…", "Identifying model reasoning profiles…");
            _benchCapabilities = await ResolveCapabilitiesAsync(models, gateway, apiKey, proto,
                text => BenchStatus.Text = text, _benchCts.Token);
            _benchReasoningLabel = BuildBenchReasoningLabel(models, _benchCapabilities);
            var capabilityNote = DescribeCapabilities(
                models.Select(m => (m, _benchCapabilities[m])));
            if (capabilityNote.Length > 0) _benchReasoningLabel += Loc.T("；", "; ") + capabilityNote;

            _benchStartedAt = DateTime.Now;
            if (mode == LoadMode.Duration)
            {
                BenchProgressBar.IsIndeterminate = false;
                BenchProgressBar.Minimum = 0;
                BenchProgressBar.Maximum = 100;
                BenchProgressBar.Value = 0;
                BenchProgressText.Text = Loc.F("定时持续：{0} 路并发 · 总时长 {1}", "Timed load: {0} streams · {1} total", concurrency, FormatDuration(TimeSpan.FromSeconds(duration)));
                BenchEtaText.Text = Loc.F("已用 00:00 · 预计剩余 {0}", "Elapsed 00:00 · ETA {0}", FormatDuration(TimeSpan.FromSeconds(duration)));
                StartBenchDurationTimer(duration);
            }
            else
            {
                SetBenchProgress(0, planned, Loc.T("等待首批响应…", "Waiting for the first batch of responses…"));
            }
            var shapeText = mode switch
            {
                LoadMode.Rate => Loc.F("按 {0:0.#} req/s 发 {1} 个请求（最大在途 {2}）",
                    "{1} requests at {0:0.#} req/s (max in-flight {2})", rate, totalRequests, concurrency),
                LoadMode.Ladder => Loc.F("阶梯并发 {0}", "Ladder concurrency {0}", string.Join("→", levels)),
                LoadMode.Burst => Loc.F("0→{0:0.#} req/s（爬升 {1:0.#}s，保持 {2:0.#}s）",
                    "0→{0:0.#} req/s (ramp {1:0.#}s, hold {2:0.#}s)", rate, burstRamp, burstHold),
                LoadMode.Mixed => Loc.F("混合负载 {0} 个请求（30/40/30）",
                    "Mixed load: {0} requests (30/40/30)", totalRequests),
                LoadMode.Duration => Loc.F("{0} 路并发持续 {1:0.#} 秒", "{0} concurrent streams for {1:0.#} s", concurrency, duration),
                _ => Loc.F("{0} 路并发 × {1} 轮", "{0} concurrent streams × {1} rounds", concurrency, rounds),
            };
            BenchStatus.Text = Loc.F("正在并发测试 {0}：{1}…", "Concurrency testing {0}: {1}…", model, shapeText);
            var progress = new Progress<(string Model, int Done, int Total, int ModelIndex, int ModelCount)>(p =>
            {
                if (mode == LoadMode.Duration)
                {
                    BenchStatus.Text = Loc.F("正在定时持续 {0}：{1} 路并发 · 已发 {2} 个请求",
                        "Timed load on {0}: {1} streams · {2} requests sent", model, concurrency, p.Done);
                    return;
                }
                var doneAll = (p.ModelIndex - 1) * perModel + p.Done;
                BenchStatus.Text = Loc.F("模型 {0}/{1}：{2}（{3}/{4}）", "Model {0}/{1}: {2} ({3}/{4})",
                    p.ModelIndex, p.ModelCount, p.Model, p.Done, p.Total);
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
                目标速率 = mode switch
                {
                    LoadMode.Rate or LoadMode.Burst or LoadMode.Mixed => $"{rate:0.#} req/s",
                    _ => "—",
                },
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
                置信度 = r.LowSample
                    ? Loc.F("低（n={0}）", "Low (n={0})", r.Samples)
                    : r.Samples < 100 ? Loc.F("中（n={0}）", "Medium (n={0})", r.Samples)
                    : Loc.F("高（n={0}）", "High (n={0})", r.Samples),
            }).ToList();
            StopBenchDurationTimer();
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressBar.Value = BenchProgressBar.Maximum;
            BenchProgressText.Text = Loc.F("完成 {0} 个档位", "Completed {0} levels", outcome.Levels.Count);
            BenchEtaText.Text = Loc.F("总用时 {0}", "Total time {0}", FormatDuration(DateTime.Now - _benchStartedAt));
            BenchStatus.Text = (outcome.StopReason.Length > 0
                    ? Loc.F("并发测试完成（{0}）", "Concurrency test complete ({0})", outcome.StopReason)
                    : Loc.T("并发测试完成", "Concurrency test complete"))
                + Loc.T("：", ": ") + string.Join(Loc.T("；", "; "), outcome.Levels.Select(r =>
                    Loc.F("{0} {1} · 成功率 {2:F0}% · QPS {3:F2}",
                        "{0} {1} · success rate {2:F0}% · QPS {3:F2}",
                        r.Model,
                        r.Rate is null
                            ? Loc.F("并发 {0}", "concurrency {0}", r.Concurrency)
                            : Loc.F("{0:0.#} req/s", "{0:0.#} req/s", r.Rate),
                        r.SuccessRate, r.Qps)));
            UpdateBenchExportState();
            SaveHistoryEntry(Loc.T("负载压测", "Load Test"), model, model,
                gateway, ProtocolLabel,
                outcome.Levels.Any(r => r.Throttled > 0 || r.Failed > 0)
                    ? Loc.T("部分失败", "Partial Failure") : Loc.T("成功", "Success"),
                Loc.F("档位 {0} · 成功 {1}/{2}", "Levels {0} · succeeded {1}/{2}",
                        outcome.Levels.Count, outcome.Levels.Sum(r => r.Success), outcome.Levels.Sum(r => r.Planned)) +
                (string.IsNullOrWhiteSpace(outcome.StopReason) ? "" : Loc.F(" · 停止：{0}", " · stopped: {0}", outcome.StopReason)),
                BuildBenchReportHtml(),
                new { kind = "load", time = _loadTime, base_url = gateway, protocol = ProtocolLabel,
                    options, results = outcome.Levels, stop_reason = outcome.StopReason });
        }
        catch (OperationCanceledException)
        {
            StopBenchDurationTimer();
            BenchStatus.Text = Loc.T("已停止", "Stopped");
            BenchProgressBar.IsIndeterminate = false;
            BenchProgressText.Text = Loc.T("已停止", "Stopped");
            BenchEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _benchStartedAt));
        }
        catch (Exception ex)
        {
            StopBenchDurationTimer();
            BenchStatus.Text = Loc.T("并发测试失败", "Concurrency test failed");
            BenchProgressBar.IsIndeterminate = false;
            BenchEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _benchStartedAt));
            MessageBox.Show(this, ex.Message, Loc.T("并发测试失败", "Concurrency Test Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            StopBenchDurationTimer();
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
        BenchStatus.Text = Loc.T("正在停止…", "Stopping…");
    }

    private string BenchReportName(string ext)
        => _benchViewIsLoad
            ? Loc.F("模型并发测试报告_{0:yyyyMMdd_HHmmss}{1}", "Concurrency-Test-Report_{0:yyyyMMdd_HHmmss}{1}", _loadTime, ext)
            : Loc.F("快速摸底报告_{0:yyyyMMdd_HHmmss}{1}", "Quick-Check-Report_{0:yyyyMMdd_HHmmss}{1}", _benchTime, ext);

    private void SaveHistoryEntry(string module, string title, string model, string baseUrl,
        string protocol, string status, string summary, string? html, object? raw)
    {
        try
        {
            var rawJson = raw is null ? null : JsonSerializer.Serialize(raw,
                new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            var entry = HistoryService.Save(module, title, model, baseUrl, protocol, status, summary, html, rawJson);
            if (entry is not null)
                StatusBar.Text = Loc.F("历史已保存：{0} · {1:HH:mm:ss}", "History saved: {0} · {1:HH:mm:ss}", module, entry.CreatedAt);
            RefreshAllEmptyRecent();
        }
        catch { /* 历史保存不能影响测试 */ }
    }

    /// <summary>测试保存历史后同步刷新各空状态的「最近运行」入口（线程安全）。</summary>
    private void RefreshAllEmptyRecent()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(RefreshAllEmptyRecent); return; }
        foreach (var panel in new[] { BenchRecentPanel, StressRecentPanel, AuthRecentPanel, QuotaRecentPanel, AssessmentRecentPanel })
            panel?.Reload();
    }

    /// <summary>从空状态「全部历史」跳到历史任务页（沿用现有切页与列表加载）。</summary>
    public void ShowHistoryTab()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(ShowHistoryTab); return; }
        MainTabs.SelectedIndex = 8;
        SelectNavForTab(8);
        LoadHistory();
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
        var path = Save(this, Loc.T("导出 HTML 报告", "Export HTML Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"), BenchReportName(".html"));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, html, Encoding.UTF8);
        BenchStatus.Text = Loc.F("HTML 报告已保存：{0}", "HTML report saved: {0}", path);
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
        var path = Save(this, Loc.T("导出 Markdown 报告", "Export Markdown Report"),
            Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"),
            isLoad
                ? Loc.F("模型并发测试报告_{0:yyyyMMdd_HHmmss}.md", "Concurrency-Test-Report_{0:yyyyMMdd_HHmmss}.md", _loadTime)
                : Loc.F("快速摸底报告_{0:yyyyMMdd_HHmmss}.md", "Quick-Check-Report_{0:yyyyMMdd_HHmmss}.md", _benchTime));
        if (string.IsNullOrWhiteSpace(path)) return;
        var markdown = isLoad
            ? Reports.ConcurrencyMarkdown(Gateway, ProtocolLabel, _loadOptions ?? new LoadOptions(),
                _benchMaxTokens, _benchProfileName, _benchReasoningLabel, _loadTime, _loadResults!,
                _loadStopReason)
            : Reports.BenchmarkMarkdown(Gateway, ProtocolLabel, _benchConcurrency,
                _benchRepeat, _benchMaxTokens, _benchAgent, _benchResults!, _benchTime,
                _benchProfileName, _benchProfileDetail, _benchReasoningLabel, _benchLatency);
        File.WriteAllText(path, markdown, Encoding.UTF8);
        BenchStatus.Text = Loc.F("Markdown 已保存：{0}", "Markdown saved: {0}", path);
    }

    private void ExportBenchRaw_Click(object sender, RoutedEventArgs e)
    {
        var isLoad = _benchViewIsLoad;
        if (isLoad ? _loadResults is null : _benchResults is null) return;
        var path = Save(this, Loc.T("导出原始 JSON", "Export Raw JSON"),
            Loc.T("JSON 文件|*.json|所有文件|*.*", "JSON Files|*.json|All Files|*.*"),
            isLoad
                ? Loc.F("模型并发测试原始数据_{0:yyyyMMdd_HHmmss}.json", "Concurrency-Test-Raw-Data_{0:yyyyMMdd_HHmmss}.json", _loadTime)
                : Loc.F("快速摸底原始数据_{0:yyyyMMdd_HHmmss}.json", "Quick-Check-Raw-Data_{0:yyyyMMdd_HHmmss}.json", _benchTime));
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
        BenchStatus.Text = Loc.F("原始数据已保存：{0}", "Raw data saved: {0}", path);
    }

    // ------------------------------------------------------------------ 模型深度性能测试
    private void BuildStressGrid()
    {
        StressGrid.Columns.Clear();
        var numericColumns = new List<DataGridTextColumn>();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            (Loc.T("轮次", "Round"), "轮次", 55,
                Loc.T("第几轮。多轮样本合并后计算总分位，轮次列用于观察轮间波动。",
                    "Round number. Quantiles are computed from merged multi-round samples; this column shows variance between rounds.")),
            (Loc.T("场景", "Scenario"), "场景", 190, ""),
            (Loc.T("分组", "Group"), "分组", 100, ""),
            (Loc.T("并发", "Concurrency"), "并发", 60, ""),
            (Loc.T("成功/总", "Success/Total"), "成功总", 80,
                Loc.T("成功请求 ÷ 总请求；HTTP 200 但无任何输出也按失败计。",
                    "Successful requests ÷ total requests; HTTP 200 with no output also counts as failure.")),
            (Loc.T("置信度", "Confidence"), "置信度", 85,
                Loc.T("成功样本 <20 标为低、<100 中、≥100 高；低样本的 P95/P99 不稳定，仅供参考。",
                    "Successful samples: <20 low, <100 medium, ≥100 high; P95/P99 with low samples are unstable and for reference only.")),
            (Loc.T("错误率", "Error Rate"), "错误率", 80, MetricGlossary.ErrorRate),
            (Loc.T("平均 ms", "Avg ms"), "平均", 90, MetricGlossary.EndToEnd),
            ("P95 ms", "P95", 90, MetricGlossary.P50P95P99),
            ("TTFT P50", "TTFT_P50", 95, MetricGlossary.Ttft),
            ("TTFT P99", "TTFT_P99", 95, MetricGlossary.Ttft + Loc.T(" P99 用于观察尾延迟。", " P99 is used to observe tail latency.")),
            ("tok/s", "解码速率", 100, MetricGlossary.OutputTps),
        })
        {
            StressGrid.Columns.Add(CreateGridTextColumn(header, prop, width, tip,
                StressNumericProps.Contains(prop), numericColumns));
        }
        SetupGridSorting(StressGrid, numericColumns.ToArray());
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
                MessageBox.Show(this,
                    Loc.F("未在 {0} 找到图片/视频素材。", "No image/video assets found in {0}.", SampleAssets.ExeSamplesDir),
                    Loc.T("缺少多模态素材", "Missing Multimodal Assets"));
                return;
            }
        }
        if (scenarios.Count == 0)
        {
            MessageBox.Show(this, Loc.T("请至少选择一个测试项", "Please select at least one test scenario"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var model = StressModelBox.Text.Trim();
        UpdateOfficialLabel();
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, Loc.T("请填写模型", "Please enter a model"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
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
        StressSummaryText.Text = Loc.T("正在执行…", "Running…");
        StressStatus.Text = Loc.T("正在执行…", "Running…");
        _stressStartedAt = DateTime.Now;
        _stressCts = new CancellationTokenSource();
        StressStartButton.IsEnabled = false;
        StressStopButton.IsEnabled = true;
        StressProgressBar.IsIndeterminate = true;
        StressProgressText.Text = Loc.T("正在识别模型类型…", "Identifying model type…");
        StressEtaText.Text = Loc.T("估算中", "Estimating");

        try
        {
            // 推理是“运行状态”而不是档位：Auto 时按实测能力判断；用户可强制按开启/关闭对比。
            StressStatus.Text = Loc.T("正在实测模型能力…", "Probing model capabilities…");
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
                    ? Loc.T("对标官方：未收录该模型的官方基准，按推理关闭处理",
                        "Official-aligned: no official profile for this model; treated as reasoning off")
                    : official.ReasoningOn is bool officialOn
                        ? Loc.F("对标官方：{0} 官方基准为推理{1}", "Official-aligned: {0} official profile sets reasoning {1}",
                            official.DisplayName, officialOn ? Loc.T("开启", "on") : Loc.T("关闭", "off"))
                        : Loc.F("对标官方：{0} 未公布推理口径，按关闭处理",
                            "Official-aligned: {0} has no published reasoning setting; treated as off", official.DisplayName);
                if (!reasoning)
                    _stressReasoningBasis += Loc.T("。", ". ") + plan.Note;
            }
            else if (requested is bool forced)
            {
                reasoning = forced;
                // 关不掉推理的模型仍要保留 ≥1024 预算，否则思考会吃光 max_tokens
                budgetReasoning = forced || ReasoningControl.NeedsReasoningBudget(plan, forced);
                _stressReasoningBasis = Loc.F("手动指定：推理{0}", "Manual: reasoning {0}",
                    reasoning ? Loc.T("开启", "on") : Loc.T("关闭", "off"));
                if (forced == false)
                    _stressReasoningBasis += Loc.T("。", ". ") + plan.Note;
            }
            else
            {
                // 能力实测已在上面完成：默认行为来自探测 A（未探测到时沿用能力库的 default_on）。
                reasoning = capability.DefaultOn ?? capability.ForcedThinking;
                budgetReasoning = reasoning || capability.ForcedThinking;
                _stressReasoningBasis = capability.Source.StartsWith("probe", StringComparison.Ordinal)
                    ? Loc.F("实测能力：{0}", "Probed capability: {0}", capability.Evidence)
                    : Loc.F("能力库（未能实测）：{0}", "Capability library (not probed): {0}", capability.Notes);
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
                _stressReasoningBasis = Loc.F(
                        "强制思考（无法关闭），实际请求仍会返回思考；评分按推理模式标准（首 Token 含思考等待）。{0}",
                        "Forced thinking (cannot be disabled); requests still return thinking, and scoring uses reasoning-mode criteria (first-token latency includes thinking wait). {0}",
                        capability.Notes) +
                    (capability.Source.StartsWith("probe", StringComparison.Ordinal)
                        ? Loc.F("（实测：{0}）", " (Probed: {0})", capability.Evidence) : "");
            _stressBaselineKey = StressService.BaselineKey(Gateway, model, reasoning);
            _stressBaseline = _perfBaselines.GetValueOrDefault(_stressBaselineKey);
            UpdateStressBaselineLabel();
            var minOutput = ModelPolicy.MinOutputFor(capability);
            _stressAutoBudget = ModelPolicy.EffectiveMaxTokens(_stressMaxTokens, 0, budgetReasoning, minOutput);
            _stressBudgetRaised = budgetReasoning
                                  && (_stressMaxTokens == 0 || _stressMaxTokens < minOutput);
            var runningMode = capability.ForcedThinking
                ? Loc.T("强制思考", "Forced thinking")
                : reasoning ? Loc.T("推理开启", "Reasoning on") : Loc.T("推理关闭", "Reasoning off");
            StressStatus.Text = Loc.F("{0}；{1}，输出上限 {2} tokens，正在执行…",
                "{0}; {1}, output limit {2} tokens, running…",
                _stressReasoningBasis, runningMode, _stressAutoBudget);

            var jobsPerRound = Math.Max(1, scenarios.Sum(s => StressService.JobCount(s, _stressRepeat)));
            _stressRounds = Math.Max(1, IntOf(StressRoundsBox, 3));
            var totalJobs = jobsPerRound * _stressRounds;
            StressProgressBar.IsIndeterminate = false;
            StressProgressBar.Minimum = 0;
            StressProgressBar.Maximum = totalJobs;
            StressProgressBar.Value = 0;
            _stressStartedAt = DateTime.Now;
            SetStressProgress(0, totalJobs, Loc.T("准备请求…", "Preparing requests…"),
                scenarios.Count > 0 ? scenarios[0].Name : "");

            // 多轮独立执行：每轮重新建连并按同一参数复测，最后合并样本计算 P50/P75/P90/P99
            for (var round = 1; round <= _stressRounds; round++)
            {
                _stressCts.Token.ThrowIfCancellationRequested();
                var currentRound = round;
                var baseDone = (round - 1) * jobsPerRound;
                StressStatus.Text = Loc.F("第 {0}/{1} 轮执行中…", "Round {0}/{1} in progress…", round, _stressRounds);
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
                        StressProgressText.Text = Loc.F("第 {0}/{1} 轮 · 定时压测中：{2}",
                            "Round {0}/{1} · timed load test: {2}", currentRound, _stressRounds, p.Scenario);
                        StressEtaText.Text = Loc.T("按设定时长结束", "Ends after the configured duration");
                        return;
                    }
                    StressProgressBar.IsIndeterminate = false;
                    SetStressProgress(baseDone + p.Done, totalJobs,
                        Loc.F("第 {0}/{1} 轮 · {2}/{3}", "Round {0}/{1} · {2}/{3}",
                            currentRound, _stressRounds, p.ScenarioIndex, p.ScenarioCount), p.Scenario);
                });
                await StressService.RunSuiteAsync(Gateway, ApiKeyBox.Password, model, ResolvedProtocol,
                    scenarios, _stressRepeat, _stressAutoBudget > 0 ? _stressAutoBudget : null,
                    progress, live, _stressCts.Token, requested, capability);

                if (round < _stressRounds)
                {
                    SetStressProgress(round * jobsPerRound, totalJobs,
                        Loc.F("第 {0}/{1} 轮完成，轮间冷却…", "Round {0}/{1} complete, cooling down…", round, _stressRounds), "");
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
                sb.AppendLine(Loc.F("推理判定：{0}", "Reasoning basis: {0}", _stressReasoningBasis));
            if (_stressReasoningOn)
                sb.AppendLine(ModelPolicy.RuleNote(true, _stressAutoBudget));
            else if (_stressBudgetRaised)
                sb.AppendLine(Loc.F(
                    "推理对比口径为关闭，但探测到思考迹象：输出上限按 {0} tokens 执行，避免思考吃光预算造成空正文。",
                    "Reasoning comparison is set to off, but thinking signs were detected: output limit set to {0} tokens to avoid empty content when thinking consumes the budget.",
                    _stressAutoBudget));
            sb.AppendLine(Loc.F(
                "文本请求：成功 {0}/{1}（有效输出失败率 {2:F2}%，接口错误率 {3:F2}%）；全部请求接口成功率 {4}/{5}（{6:F2}% 失败）",
                "Text requests: {0}/{1} succeeded (effective-output failure rate {2:F2}%, API error rate {3:F2}%); overall API success {4}/{5} ({6:F2}% failed)",
                _stressSummary.ChatSuccess, _stressSummary.ChatTotal,
                _stressSummary.ChatErrorRate, _stressSummary.ChatApiErrorRate,
                _stressSummary.HttpSuccess, _stressSummary.Total, _stressSummary.ApiErrorRate));
            if (_stressSummary.MmTotal > 0)
            {
                sb.AppendLine(Loc.F(
                    "多模态识别：成功 {0}/{1}（失败率 {2:F2}%，接口错误率 {3:F2}%）；图片/视频作为输入，首字含视觉编码与上传",
                    "Multimodal recognition: {0}/{1} succeeded (failure rate {2:F2}%, API error rate {3:F2}%); images/videos are sent as input, so first-token latency includes vision encoding and upload",
                    _stressSummary.MmSuccess, _stressSummary.MmTotal,
                    _stressSummary.MmErrorRate, _stressSummary.MmApiErrorRate));
                sb.AppendLine(Loc.F(
                    "多模态 TTFT P50/P90/P99 = {0} / {1} / {2} ms；TPOT P50/P99 = {3} / {4} ms；解码 P50 = {5} tok/s（不与文本混算）",
                    "Multimodal TTFT P50/P90/P99 = {0} / {1} / {2} ms; TPOT P50/P99 = {3} / {4} ms; decode P50 = {5} tok/s (not mixed with text)",
                    Show(_stressSummary.MmTtftP50), Show(_stressSummary.MmTtftP90), Show(_stressSummary.MmTtftP99),
                    Show(_stressSummary.MmTpotP50), Show(_stressSummary.MmTpotP99), Show(_stressSummary.MmOutputTps)));
            }
            var modeText = (_stressCapability?.ForcedThinking ?? !ReasoningControl.Resolve(_stressModel).CanDisable)
                ? Loc.T("强制思考（无法关闭）", "Forced thinking (cannot disable)")
                : _stressReasoningOn ? Loc.T("开启", "On") : Loc.T("关闭", "Off");
            sb.AppendLine(Loc.F(
                "模型定位：{0}　｜　推理模式：{1}　｜　全部请求 {2} 次，成功 {3}，失败 {4}，错误率 {5:F2}%",
                "Model tier: {0} | Reasoning mode: {1} | Requests: {2}, succeeded: {3}, failed: {4}, error rate: {5:F2}%",
                StressService.TierLabel(_stressTier), modeText,
                _stressSummary.Total, _stressSummary.Success, _stressSummary.Failed, _stressSummary.ErrorRate));
            if (_stressSummary.ChatTotal > 0)
            {
                sb.AppendLine(Loc.F(
                    "文本性能（仅 ScenarioKind.Chat，不含多模态/缓存/容量）：首 Token P50/P75/P90/P99 = {0} / {1} / {2} / {3} ms",
                    "Text performance (ScenarioKind.Chat only; excluding multimodal/cache/capacity): first token P50/P75/P90/P99 = {0} / {1} / {2} / {3} ms",
                    Show(_stressSummary.TtftP50), Show(_stressSummary.TtftP75),
                    Show(_stressSummary.TtftP90), Show(_stressSummary.TtftP99)));
                if (_stressSummary.TtfaP50 is not null)
                    sb.AppendLine(Loc.F(
                        "文本首字（非思考正文）P50/P75/P90/P99 = {0} / {1} / {2} / {3} ms",
                        "Text first-visible token (non-thinking content) P50/P75/P90/P99 = {0} / {1} / {2} / {3} ms",
                        Show(_stressSummary.TtfaP50), Show(_stressSummary.TtfaP75),
                        Show(_stressSummary.TtfaP90), Show(_stressSummary.TtfaP99)));
                sb.AppendLine(Loc.F(
                    "文本每 Token 间隔 P50/P99 = {0} / {1} ms，解码速度 P50 = {2} tok/s，单请求最大包间隔 P99 = {3} ms",
                    "Text inter-token latency P50/P99 = {0} / {1} ms, decode speed P50 = {2} tok/s, max inter-token gap per request P99 = {3} ms",
                    Show(_stressSummary.TpotP50), Show(_stressSummary.TpotP99),
                    Show(_stressSummary.OutputTps), Show(_stressSummary.ItlMaxP99)));
                if (_stressSummary.CacheHitRate is not null)
                    sb.AppendLine(Loc.F(
                        "文本缓存命中率 = {0:F1}%（cached {1} / prompt {2} tokens）",
                        "Text cache hit rate = {0:F1}% (cached {1} / prompt {2} tokens)",
                        _stressSummary.CacheHitRate, _stressSummary.CachedTokens, _stressSummary.PrefillTokens));
            }
            else
            {
                sb.AppendLine(Loc.T(
                    "文本性能：本次未运行按次数的文本场景，未计算文本分位（缓存/容量结果单列于下方）。",
                    "Text performance: no count-based text scenarios were run, so text quantiles are not computed (cache/capacity results are listed separately below)."));
            }
            if (_stressSummary.Rounds.Count > 1)
            {
                sb.AppendLine(Loc.F(
                    "多轮采集：共 {0} 轮独立执行，以上分位为合并样本；轮间对照：",
                    "Multi-round collection: {0} independent rounds; quantiles above use merged samples; between-round comparison:",
                    _stressSummary.Rounds.Count));
                foreach (var r in _stressSummary.Rounds)
                    sb.AppendLine(Loc.F(
                        "  第 {0} 轮：样本 {1}/{2}，TTFT P50/P99 = {3} / {4} ms，TPOT P50 = {5} ms，解码 P50 = {6} tok/s",
                        "  Round {0}: samples {1}/{2}, TTFT P50/P99 = {3} / {4} ms, TPOT P50 = {5} ms, decode P50 = {6} tok/s",
                        r.Round, r.TextSuccess, r.TextTotal, Show(r.TtftP50), Show(r.TtftP99),
                        Show(r.TpotP50), Show(r.OutputTps)));
            }
            if (official is not null)
                sb.AppendLine(Loc.F(
                    "官方基准：{0} · 推理{1} · {2}；{3}（来源 {4}）",
                    "Official profile: {0} · reasoning {1} · {2}; {3} (source {4})",
                    official.DisplayName,
                    official.ReasoningOn switch { true => Loc.T("开启", "on"), false => Loc.T("关闭", "off"), _ => Loc.T("未公布", "not published") },
                    official.Multimodal switch { true => Loc.T("含多模态", "multimodal"), false => Loc.T("文本", "text"), _ => Loc.T("口径未说明", "unspecified") },
                    official.Benchmarks, official.Source));
            foreach (var cr in _stressResults.Where(r => r.Scenario.Kind == ScenarioKind.Cache))
            {
                var delta = cr.CacheHitRate is not null && cr.CacheTheoretical is not null
                    ? cr.CacheHitRate - cr.CacheTheoretical : null;
                var verdict = StressService.CacheVerdict(cr);
                sb.AppendLine(Loc.F(
                    "缓存：{0} 实测 {1}% · 理论 {2}% · 差值 {3} 个百分点 → {4}",
                    "Cache: {0} measured {1}% · theoretical {2}% · delta {3} percentage points → {4}",
                    cr.Scenario.Name, Show(cr.CacheHitRate), Show(cr.CacheTheoretical), Show(delta), verdict));
            }
            foreach (var cap in _stressResults.Where(r => r.Scenario.DurationSeconds > 0))
                sb.AppendLine(Loc.F(
                    "容量：{0} 并发 {1}，{2:F0}s 内 {3} 次请求，{4} tokens/min，成功 {5}/{6}",
                    "Capacity: {0} concurrency {1}, {3} requests in {2:F0}s, {4} tokens/min, {5}/{6} succeeded",
                    cap.Scenario.Name, StressService.ConcurrencyOf(cap.Scenario), cap.Duration, cap.Total,
                    Show(cap.TokensPerMinute), cap.Success, cap.Total));
            if (_stressTier == ModelTier.Acceptance && _stressSummary.Total < 1000)
                sb.AppendLine(Loc.F(
                    "采样提示：本次 {0} 次请求，验证 99.9% 成功率建议至少 1000 次（可提高重复次数）。",
                    "Sampling note: {0} requests this run; verifying a 99.9% success rate is recommended with at least 1000 requests (increase repeat count).",
                    _stressSummary.Total));
            if (_stressSummary.ChatTotal > 0)
                sb.AppendLine(Loc.F(
                    "文本端到端 P50/P95/P99 = {0} / {1} / {2} ms（参考，随输出长度变化）",
                    "Text end-to-end P50/P95/P99 = {0} / {1} / {2} ms (reference only; varies with output length)",
                    Show(_stressSummary.LatencyP50), Show(_stressSummary.LatencyP95), Show(_stressSummary.LatencyP99)));
            if (_stressSummary.ReasoningTokens > 0)
                sb.AppendLine(Loc.F(
                    "文本思考输出：共 {0} 个思考 token，{1} 次只返回思考、没有正文，{2} 次因 max_tokens 截断。",
                    "Text thinking output: {0} thinking tokens, {1} responses returned thinking only without content, {2} responses truncated by max_tokens.",
                    _stressSummary.ReasoningTokens, _stressSummary.ReasoningOnly, _stressSummary.Truncated) +
                              (_stressReasoningOn
                                  ? ""
                                  : (_stressCapability?.CanDisable ?? plan.CanDisable)
                                      ? Loc.T(" 已请求关闭推理但仍观察到思考，建议把「推理」切到开启后按推理模式标准复测。",
                                          " Reasoning was requested off but thinking was still observed; switch Reasoning to On and re-test using reasoning-mode criteria.")
                                      : " " + capability.Notes));
            else if (_stressReasoningOn)
                sb.AppendLine(Loc.T(
                    "推理模式：本次已按开启对比，但未观察到思考 token；请确认该模型/接口是否真的开启了推理。",
                    "Reasoning mode: this run was compared with reasoning on, but no thinking tokens were observed; check whether reasoning is truly enabled for this model/API."));
            if (_stressBaseline is not null)
                sb.AppendLine(Loc.F(
                    "历史基线（{0:yyyy-MM-dd HH:mm}）：首 Token P50 {1} ms，每 Token 间隔 {2} ms，解码速度 {3} tok/s",
                    "Historical baseline ({0:yyyy-MM-dd HH:mm}): first token P50 {1} ms, inter-token interval {2} ms, decode speed {3} tok/s",
                    _stressBaseline.At, Show(_stressBaseline.TtftP50), Show(_stressBaseline.TpotP50), Show(_stressBaseline.OutputTps)));
            StressSummaryText.Text = sb.ToString();
            SetStressProgress((int)StressProgressBar.Maximum, (int)StressProgressBar.Maximum,
                "全部完成", Loc.F("用时 {0}", "Duration {0}", FormatDuration(DateTime.Now - _stressStartedAt)));
            StressStatus.Text = Loc.T("压测完成", "Load test complete");
            StressHtmlButton.IsEnabled = StressPdfButton.IsEnabled = StressMdButton.IsEnabled = StressRawButton.IsEnabled = true;
            StressBaselineButton.IsEnabled = true;
            SaveHistoryEntry(Loc.T("场景回归", "Scenario Regression"), _stressModel, _stressModel, Gateway, ProtocolLabel,
                _stressOverall == "通过" ? Loc.T("成功", "Success")
                    : _stressOverall == "预警" ? Loc.T("部分失败", "Partial Failure") : Loc.T("失败", "Failed"),
                Loc.F("场景 {0} · 请求 {1} · 成功 {2} · {3}",
                    "Scenarios {0} · requests {1} · succeeded {2} · {3}",
                    _stressResults.Count, _stressSummary.Total, _stressSummary.Success, _stressOverall),
                BuildStressReportHtml(),
                new { model = _stressModel, base_url = Gateway, protocol = ProtocolLabel, time = _stressTime,
                    tier = _stressTier, rounds = _stressRounds, repeat = _stressRepeat,
                    summary = _stressSummary, results = _stressResults, perf = _stressPerf, overall = _stressOverall });
        }
        catch (OperationCanceledException)
        {
            StressStatus.Text = Loc.T("已停止", "Stopped");
            StressProgressText.Text = Loc.T("已停止", "Stopped");
            StressEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _stressStartedAt));
        }
        catch (Exception ex)
        {
            StressStatus.Text = Loc.T("压测失败", "Load test failed");
            StressProgressBar.IsIndeterminate = false;
            StressProgressText.Text = Loc.T("压测失败", "Load test failed");
            StressEtaText.Text = Loc.F("已用 {0}", "Elapsed {0}", FormatDuration(DateTime.Now - _stressStartedAt));
            MessageBox.Show(this, ex.Message, Loc.T("压测失败", "Load Test Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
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
        if (done <= 0 || total <= 0)
            return Loc.T("已用 00:00 · 预计剩余 估算中", "Elapsed 00:00 · ETA estimating");
        var elapsed = DateTime.Now - startedAt;
        var remain = TimeSpan.FromSeconds(elapsed.TotalSeconds / done * Math.Max(0, total - done));
        return Loc.F("已用 {0} · 预计剩余 {1}", "Elapsed {0} · ETA {1}",
            FormatDuration(elapsed), FormatDuration(remain));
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
            StressProgressText.Text = Loc.F("完成 {0}/{1}", "Completed {0}/{1}", done, total);
            StressEtaText.Text = current;
            return;
        }
        var pct = done * 100.0 / total;
        StressProgressText.Text = done <= 0
            ? Loc.F("准备请求… · 当前：{0}", "Preparing requests… · current: {0}", current)
            : Loc.F("进度 {0}/{1}（{2:F0}%） · 场景 {3} · 当前：{4}",
                "Progress {0}/{1} ({2:F0}%) · scenario {3} · current: {4}",
                done, total, pct, scenarioIndex, current);
        StressEtaText.Text = EtaText(_stressStartedAt, done, total);
    }

    private void StartBenchDurationTimer(double totalSeconds)
    {
        StopBenchDurationTimer();
        if (BenchProgressBar is null) return;
        var duration = TimeSpan.FromSeconds(Math.Max(1, totalSeconds));
        _benchLoadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _benchLoadTimer.Tick += (_, _) =>
        {
            var elapsed = DateTime.Now - _benchStartedAt;
            if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
            var pct = Math.Clamp(elapsed.TotalSeconds / duration.TotalSeconds * 100, 0, 99.5);
            BenchProgressBar.Value = pct;
            var remain = duration - elapsed;
            if (remain < TimeSpan.Zero) remain = TimeSpan.Zero;
            BenchProgressText.Text = Loc.F("定时持续 {0} / {1} · 剩余 {2}", "Timed load {0} / {1} · {2} remaining",
                FormatDuration(elapsed), FormatDuration(duration), FormatDuration(remain));
            BenchEtaText.Text = Loc.F("已用 {0} · 预计剩余 {1}", "Elapsed {0} · ETA {1}",
                FormatDuration(elapsed), FormatDuration(remain));
        };
        _benchLoadTimer.Start();
    }

    private void StopBenchDurationTimer()
    {
        if (_benchLoadTimer is null) return;
        _benchLoadTimer.Stop();
        _benchLoadTimer = null;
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
            ? Loc.F("准备测评… · 当前：{0}", "Preparing assessment… · current: {0}", current)
            : Loc.F("进度 {0}/{1}（{2:F0}%） · 当前：{3}",
                "Progress {0}/{1} ({2:F0}%) · current: {3}", done, total, pct, current);
        BenchEtaText.Text = EtaText(_benchStartedAt, done, total);
    }

    private static StressRow ToStressRow(StressScenarioResult result) => new()
    {
        轮次 = $"R{result.Round}",
        场景 = result.Scenario.Name,
        分组 = StressService.GroupLabel(result.Scenario),
        并发 = result.Scenario.Concurrency.ToString(),
        成功总 = $"{result.Success}/{result.Total}",
        置信度 = result.Success < 20
            ? Loc.F("低（n={0}）", "Low (n={0})", result.Success)
            : result.Success < 100
                ? Loc.F("中（n={0}）", "Medium (n={0})", result.Success)
                : Loc.F("高（n={0}）", "High (n={0})", result.Success),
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
        StressStatus.Text = Loc.T("正在停止…（等待当前请求结束）", "Stopping… (waiting for the current request to finish)");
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
        0 => Loc.T("推理关闭", "Reasoning off"),
        1 => Loc.T("推理开启", "Reasoning on"),
        3 => Loc.T("推理对标官方", "Reasoning official-aligned"),
        _ => Loc.T("推理自动", "Reasoning auto"),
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
            ? Loc.F("{0} · 无自基线", "{0} · no self baseline", mode)
            : Loc.F("{0} · 自基线 {1:MM-dd}", "{0} · self baseline {1:MM-dd}", mode, _stressBaseline.At);
        StressBaselineButton.Content = _stressBaseline is null
            ? Loc.T("设为基线", "Set Baseline")
            : Loc.T("更新基线", "Update Baseline");
        StressBaselineText.ToolTip = _stressBaseline is null
            ? Loc.F("{0}\n{1}\n报告只呈现实测数据，不设 SLO 或通过判定\n尚未采集自基线",
                "{0}\n{1}\nReports show measured data only, with no SLO or pass/fail verdict\nNo self baseline captured yet",
                StressService.TierLabel(_stressTier), ReasoningModeLabel())
            : Loc.F("{0}\n{1}\n报告只呈现实测数据，不设 SLO 或通过判定\n自基线采集于 {2:yyyy-MM-dd HH:mm}",
                "{0}\n{1}\nReports show measured data only, with no SLO or pass/fail verdict\nSelf baseline captured at {2:yyyy-MM-dd HH:mm}",
                StressService.TierLabel(_stressTier), ReasoningModeLabel(), _stressBaseline.At);
        UpdateOfficialLabel();
    }

    private void StressModel_Changed(object sender, RoutedEventArgs e) => UpdateOfficialLabel();

    private static string ShortOfficial(string model)
    {
        var p = OfficialProfiles.Match(model);
        if (p is null) return Loc.T("未收录", "Not collected");
        var reasoning = p.ReasoningOn switch
        {
            true => Loc.T("推理开", "Reasoning on"),
            false => Loc.T("推理关", "Reasoning off"),
            _ => Loc.T("推理未公布", "Reasoning not published"),
        };
        var mm = p.Multimodal switch
        {
            true => Loc.T("含多模态", "Multimodal"),
            false => Loc.T("文本", "Text"),
            _ => "",
        };
        var tps = p.DecodeTps is double t
            ? Loc.F(" · 官方 {0:0} tok/s", " · official {0:0} tok/s", t) : "";
        return $"{reasoning}{(mm.Length > 0 ? " · " + mm : "")}{tps}";
    }

    private static string OfficialNoteFor(string model)
    {
        var p = OfficialProfiles.Match(model);
        if (p is null)
            return Loc.T("未收录该模型的官方基准；报告只展示本次实测数据。",
                "No official profile is available for this model; the report shows measured data only.");
        return Loc.F("{0}；官方基准：{1}；发布 {2}，来源 {3}。{4}",
            "{0}; official benchmarks: {1}; published {2}, source {3}. {4}",
            OfficialProfiles.Describe(p), p.Benchmarks, p.Published, p.Source, p.Note);
    }

    private void UpdateOfficialLabel()
    {
        if (StressOfficialText is null) return;
        var model = StressModelBox?.Text?.Trim() ?? "";
        var profile = OfficialProfiles.Match(model);
        StressOfficialText.Text = profile is null
            ? Loc.T("官方基准：未收录", "Official profile: not available")
            : OfficialProfiles.Describe(profile);
        StressOfficialText.ToolTip = profile is null
            ? Loc.T("该模型暂未收集到官方基准；报告只展示本次实测数据。如需补充，请在 OfficialProfiles.cs 中加入。",
                "No official profile has been collected for this model yet; the report shows measured data only. To add one, edit OfficialProfiles.cs.")
            : Loc.F(
                "{0} · {1}\n官方推理口径：{2}\n官方基准输入：{3}\n官方基准：{4}\n{5}发布：{6}\n来源：{7}\n{8}",
                "{0} · {1}\nOfficial reasoning setting: {2}\nOfficial benchmark input: {3}\nOfficial benchmarks: {4}\n{5}Published: {6}\nSource: {7}\n{8}",
                profile.Vendor, profile.DisplayName,
                profile.ReasoningOn switch { true => Loc.T("开启", "on"), false => Loc.T("关闭", "off"), _ => Loc.T("未公布", "not published") },
                profile.Multimodal switch { true => Loc.T("含多模态", "multimodal"), false => Loc.T("文本", "text"), _ => Loc.T("未说明", "unspecified") },
                profile.Benchmarks,
                profile.DecodeTps is double t ? Loc.F("官方解码速度：{0:0} tok/s\n", "Official decode speed: {0:0} tok/s\n", t) : "",
                profile.Published, profile.Source, profile.Note);
    }

    private void CaptureStressBaseline_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        _stressBaselineKey = StressService.BaselineKey(Gateway, _stressModel, _stressReasoningOn);
        _stressBaseline = StressService.Capture(_stressSummary);
        _perfBaselines[_stressBaselineKey] = _stressBaseline;
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不阻断 */ }
        UpdateStressBaselineLabel();
        StressStatus.Text = Loc.T("已把本次结果保存为该模型 / 端点的历史基线",
            "Current results saved as the historical baseline for this model / endpoint");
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
        var path = Save(this, Loc.T("导出 HTML 报告", "Export HTML Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            Loc.F("场景回归报告_{0:yyyyMMdd_HHmmss}.html", "Scenario-Regression-Report_{0:yyyyMMdd_HHmmss}.html", _stressTime));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, html, Encoding.UTF8);
        StressStatus.Text = Loc.F("HTML 报告已保存：{0}", "HTML report saved: {0}", path);
    }

    private async void ExportStressPdf_Click(object sender, RoutedEventArgs e)
    {
        var html = BuildStressReportHtml();
        if (html is null) return;
        StressPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, html,
                Loc.F("场景回归报告_{0:yyyyMMdd_HHmmss}.pdf", "Scenario-Regression-Report_{0:yyyyMMdd_HHmmss}.pdf", _stressTime),
                msg => StressStatus.Text = msg);
        }
        finally
        {
            StressPdfButton.IsEnabled = true;
        }
    }

    private void ExportStressMd_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        var path = Save(this, Loc.T("导出 Markdown 报告", "Export Markdown Report"),
            Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"),
            Loc.F("场景回归报告_{0:yyyyMMdd_HHmmss}.md", "Scenario-Regression-Report_{0:yyyyMMdd_HHmmss}.md", _stressTime));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, Reports.StressMarkdown(_stressModel, Gateway, _stressProtocol, _stressRepeat,
            _stressResults, _stressSummary, _stressPerf, _stressOverall, _stressEvalTier, _stressBaseline,
            _stressTime, _stressReasoningOn, _stressAutoBudget,
            StressService.TierLabel(_stressTier), _stressReasoningBasis,
            _stressRounds, OfficialNoteFor(_stressModel),
            ReasoningControl.EffortLabel(_stressCapability ?? ModelCapabilityRegistry.Resolve(_stressModel), _stressReasoningOn), _stressCapability),
            Encoding.UTF8);
        StressStatus.Text = Loc.F("Markdown 已保存：{0}", "Markdown saved: {0}", path);
    }

    private void ExportStressRaw_Click(object sender, RoutedEventArgs e)
    {
        if (_stressSummary is null) return;
        var path = Save(this, Loc.T("导出原始 JSON", "Export Raw JSON"),
            Loc.T("JSON 文件|*.json|所有文件|*.*", "JSON Files|*.json|All Files|*.*"),
            Loc.F("场景回归原始数据_{0:yyyyMMdd_HHmmss}.json", "Scenario-Regression-Raw-Data_{0:yyyyMMdd_HHmmss}.json", _stressTime));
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
        StressStatus.Text = Loc.F("原始数据已保存：{0}", "Raw data saved: {0}", path);
    }

    // ── 模型掺水检测 ─────────────────────────────────────────────

    private async void StartAuth_Click(object sender, RoutedEventArgs e)
    {
        if (_authCts is not null) return;
        var model = AuthModelBox.Text.Trim();
        if (model.Length == 0)
        {
            MessageBox.Show(this, Loc.T("请填写或选择要检测的模型", "Please enter or select a model to check"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter a Base URL"), Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        var proto = ResolvedProtocol;
        if (proto != "anthropic")
        {
            var go = MessageBox.Show(this,
                Loc.T("当前协议不是 Anthropic Messages。缓存读写与思考签名两项会被跳过，只检查响应格式。\n\n" +
                      "检测 Claude 中转时，请先把顶部「协议」切换为 Anthropic。是否仍要继续？",
                    "The current protocol is not Anthropic Messages. Cache read/write and thinking signature checks will be skipped; only response format will be checked.\n\n" +
                    "To check a Claude relay, first switch 'Protocol' at the top to Anthropic. Continue anyway?"),
                Loc.T("协议提示", "Protocol Notice"), MessageBoxButton.YesNo, MessageBoxImage.Question);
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
        AuthStatusText.Text = Loc.T("准备检测…", "Preparing check…");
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
                    .Select(c => Loc.F("【{0}】\n{1}", "[{0}]\n{1}", c.Name, c.Raw)))
                is { Length: > 0 } raw ? ApiClient.Truncate(raw, 5000) : Loc.T("（无原始响应）", "(No raw response)");

            var pass = report.Checks.Count(c => c.Status == AuthCheckStatus.Pass);
            var fail = report.Checks.Count(c => c.Status == AuthCheckStatus.Fail);
            AuthStatusText.Text = fail > 0
                ? Loc.F("检测完成：{0} 项未通过，{1} 项通过", "Check complete: {0} failed, {1} passed", fail, pass)
                : Loc.F("检测完成：{0} 项通过，其余为警告/跳过", "Check complete: {0} passed; the rest are warnings/skipped", pass);
            AuthEtaText.Text = Loc.F("用时 {0:F1}s", "Elapsed {0:F1}s", (DateTime.Now - started).TotalSeconds) +
                               (report.ReturnedModel.Length > 0
                                   ? Loc.F(" · 返回模型 {0}", " · returned model {0}", report.ReturnedModel) : "");
            AuthExportButton.IsEnabled = AuthPdfButton.IsEnabled = true;
            var warn = report.Checks.Count(c => c.Status == AuthCheckStatus.Warn);
            SaveHistoryEntry(Loc.T("掺水检测", "Model Authenticity Check"), report.Model, report.Model, Gateway, ProtocolLabel,
                fail > 0 ? Loc.T("失败", "Failed") : Loc.T("成功", "Success"),
                Loc.F("通过 {0} · 警告 {1} · 失败 {2}", "Passed {0} · warnings {1} · failed {2}", pass, warn, fail),
                Reports.AuthenticityHtml(report), report);
        }
        catch (OperationCanceledException)
        {
            AuthStatusText.Text = Loc.T("已停止", "Stopped");
        }
        catch (Exception ex)
        {
            AuthStatusText.Text = Loc.T("检测失败", "Check failed");
            MessageBox.Show(this, ex.Message, Loc.T("检测失败", "Check Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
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
        AuthStatusText.Text = Loc.T("正在停止…", "Stopping…");
    }

    private void ClearAuth_Click(object sender, RoutedEventArgs e)
    {
        _authReport = null;
        AuthCheckList.ItemsSource = null;
        AuthEmptyState.Visibility = Visibility.Visible;
        AuthRawBox.Text = "";
        AuthRawBox.Visibility = Visibility.Collapsed;
        AuthExportButton.IsEnabled = AuthPdfButton.IsEnabled = false;
        AuthStatusText.Text = Loc.T("就绪", "Ready");
        AuthEtaText.Text = "";
    }

    private void ExportAuth_Click(object sender, RoutedEventArgs e)
    {
        if (_authReport is null) return;
        var path = Save(this, Loc.T("导出掺水检测报告", "Export Authenticity Check Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            Loc.F("模型掺水检测报告_{0:yyyyMMdd_HHmmss}.html", "Model-Authenticity-Report_{0:yyyyMMdd_HHmmss}.html", _authReport.At));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, Reports.AuthenticityHtml(_authReport), Encoding.UTF8);
        AuthStatusText.Text = Loc.F("报告已保存：{0}", "Report saved: {0}", path);
    }

    private async void ExportAuthPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_authReport is null) return;
        AuthPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, Reports.AuthenticityHtml(_authReport),
                Loc.F("模型掺水检测报告_{0:yyyyMMdd_HHmmss}.pdf", "Model-Authenticity-Report_{0:yyyyMMdd_HHmmss}.pdf", _authReport.At),
                msg => AuthStatusText.Text = msg);
        }
        finally
        {
            AuthPdfButton.IsEnabled = true;
        }
    }
}
