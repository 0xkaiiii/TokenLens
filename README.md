<p align="center">
  <img src="assets/tokenlens-128.png" width="96" height="96" alt="Token Lens 图标">
</p>

<h1 align="center">Token Lens</h1>

<p align="center">
  <b>大模型 API 测试与测评台</b><br>
  测连通性、速度、并发、配额与容量，再把实测指标折算成「能服务多少人」。
</p>

<p align="center">
  <b>LLM API testing &amp; capacity assessment workbench for Windows</b><br>
  Measure latency, throughput, concurrency, quota and capacity — then translate the numbers into how many users your model can serve.
</p>

<p align="center">
  <a href="#简体中文">简体中文</a> · <a href="#english">English</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/平台-Windows%2010%2F11%20x64-0078D4?style=flat-square&logo=windows&logoColor=white" alt="平台：Windows 10/11 x64">
  <img src="https://img.shields.io/badge/.NET-8-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 8">
  <img src="https://img.shields.io/badge/UI-WPF-4F46E5?style=flat-square" alt="WPF">
  <img src="https://img.shields.io/badge/版本-v1.4.0-111827?style=flat-square" alt="版本 v1.4.0">
  <img src="https://img.shields.io/badge/大小-约%2085%20MB-6B7280?style=flat-square" alt="大小约 85 MB">
  <img src="https://img.shields.io/badge/License-MIT-22C55E?style=flat-square" alt="License: MIT">
</p>

![Token Lens 模型服务能力评估](docs/screenshots/ui-assessment.png)

## 简体中文

### 这是什么

Token Lens 是一个运行在 Windows 上的本地大模型 API 测试工具。用来测试大模型 API 的连通性、速度、并发、配额和容量，再把实测指标按七类业务场景折算成可服务注册人数、忙时活跃人数、首要瓶颈与目标缺口，并导出为 HTML、PDF 或 JSON 报告。

- **绿色单文件**：只有一个 `TokenLens.exe`，双击即可运行；不需要安装 .NET 运行时，也不写注册表。
- **覆盖完整链路**：从对话体验、快速摸底、负载压测，到模型服务能力评估、配额诊断、回归与缓存、多端点服务能力对比与 Claude / Anthropic 中转掺水检测。
- **只给数据，不编评分**：报告只呈现实测指标、风险与建议，不合成综合总分；同类参考阈值只作参考分级，不作为合同验收结论。
- **中英双语**：界面与所有导出报告支持简体中文 / English；首次启动跟随系统语言（系统不是中文时默认 English），可在顶栏地球菜单随时切换。

### 功能

| 页面 | 用来做什么 |
| --- | --- |
| 对话测试 | 发送文本、图片、音频或视频，查看模型回复；支持一键复制输出 |
| 多模态测试 | 文生图 / 文生视频，设置尺寸与数量，自动保存结果并导出对比报告 |
| 快速摸底 | 多选模型并行测试连通性、首 Token 时延（TTFT）、生成速率、TPOT、错误与截断 |
| 负载压测 | 针对单个模型施加并发 / 速率压力，按业务意图分三种模式：稳态并发（可勾选「按时长持续」，用于持续容量与长时间稳定性）、自动阶梯、固定速率（可勾选「包含爬升/突发」）；自动停止有最小样本与持续失败门槛，结果标注置信度 |
| 模型服务能力评估 | 一次跑完 1K / 8K / 16K / 32K / 128K 输入档爬坡与可选配额探测（默认关闭）；缓存口径可选冷缓存基线或热缓存（按场景内置命中率构造稳定前缀并预热实测），按输入档与并发展示体验与资源、对照宣称与实测 RPM/TPM，折算业务场景可服务人数与首要瓶颈；支持断点续测与阶段进度条 / 冷却倒计时动效。页头分两个页签：单次评估 / 服务能力对比 |
| 服务能力对比（评估页内页签） | 从历史任务选择 2–5 个同类型任务，横向对比可服务用户区间、最紧场景、极限 / 体验最佳 RPM、TPM、目标覆盖与使用建议；渠道名称可编辑并记住，支持导出 HTML / PDF 对比表 |
| 配额诊断 | 独立页面（位于「评估与核验」分组，评估页下方、模型掺水检测上方）。默认只探测 RPM / TPM（合计）/ 并发流数（输入 TPM、输出 TPM 收进进阶选项，默认收起）；五维阶梯加压到首个 429，单次 429 冷却复测确认，限流后等待窗口冷却，给出上限区间、置信度与保守安全值下限，并解析 `Retry-After`；可由 RPM 阶梯推断突发桶 |
| 回归与缓存 | 独立页面（位于「评估与核验」分组，配额诊断下方、模型掺水检测上方）。默认「综合对话流回归」（流式 + 多轮）与「业务长文本模板回归」，可选「缓存命中验证」（相同前缀重复 / 带历史多轮 / 冷前缀对照），支持自基线与官方基准对照；持续容量请用负载压测「稳态并发 + 按时长持续」 |
| 模型掺水检测 | 检查响应结构、缓存读写、思考签名等行为，验证 Claude / Anthropic 中转是否遵循官方行为 |
| 历史任务 | 自动保存 HTML 报告与原始数据，支持打开报告、导出 HTML / PDF / Markdown / JSON、删除记录 |

常用指标包括首 Token 时延（TTFT）、首字时延（TTFA）、生成速率（tok/s）、TPOT、QPS / RPM / TPM、成功率、错误率、429 限流与时延分位（P50 / P95 / P99）。

### 界面截图

| 模型服务能力评估 | 服务能力对比 |
| --- | --- |
| ![模型服务能力评估](docs/screenshots/ui-assessment.png) | ![服务能力对比](docs/screenshots/ui-compare.png) |
| **对话测试** | **回归与缓存** |
| ![对话测试](docs/screenshots/ui-chat.png) | ![回归与缓存](docs/screenshots/ui-scenario.png) |
| **快速摸底** | |
| ![快速摸底](docs/screenshots/ui-quick.png) | |

### 快速开始

1. 从 [Releases](https://github.com/0xkaiiii/TokenLens/releases/latest) 下载 `TokenLens-v1.4.0.exe`（约 85 MB，适用于 Windows 10 / 11 x64）。
2. 双击运行，点击顶栏的连接状态胶囊，填写 Base URL 与 API Key。协议支持 OpenAI 兼容 / Anthropic / 自动识别，点击「保存」立即生效。
3. 在左侧选择要用的测试页：
   - 快速确认多个模型是否可用 → **快速摸底**
   - 找吞吐拐点、限流位置与持续容量 → **负载压测**（配额归因用 **配额诊断**）
   - 做功能回归、缓存命中验证与基线对比 → **回归与缓存**
   - 把实测能力折算成业务容量、对比多个端点 / 渠道 → **模型服务能力评估**（「单次评估 / 服务能力对比」页签）
4. 结果区「导出 ▾」可导出 HTML / PDF / Markdown / 原始 JSON；报告与原始数据会自动存入「历史任务」。

#### 连接与网络

- 支持 OpenAI 兼容、Anthropic 与自动识别三种协议。
- 支持内网 / VPN 线路自动识别与直连 / 代理选择；连接历史可保留多个 Base URL 与 API Key。
- 默认关闭推理测真实返回；关不掉思考的模型会标明，并按最低档运行。
- 界面外观默认跟随 Windows 浅色 / 深色设置，也可手动切换。
- 界面与导出报告语言默认跟随系统：系统语言为中文时使用简体中文，其他语言默认 English；顶栏可切换「跟随系统 / 简体中文 / English」。

#### 报告与口径

- 报告按「结论 → 主结果 → 证据 → 口径与附录」组织：同一事实只出现一次，不同场景/模型/并发档分别统计，原始明细、提示词与长口径收纳在折叠附录中。
- 测试模块边界：负载压测负责性能曲线与持续容量（稳态并发 + 按时长持续）；回归与缓存负责综合对话流、业务长文本模板与缓存命中验证；配额诊断只做限流维度归因与区间 / 置信度诊断（各维度独立探测、安全值不可直接叠加）；单次评估是唯一输出业务可服务人数与目标覆盖的模块。
- 服务能力评估支持断点续测：手动停止、异常或意外退出后保存已完成并发档 / 输入档 / 配额维度，再次进入可从断点继续；测试过程使用阶段进度条、输入档标签、冷却倒计时条与平滑动效。
- 模型服务能力评估采用场景级“首字等待 + 出字速度（统一 60 tok/s 基本门槛）”体验要求达标档 × 0.7 安全系数；报告按「一页结论 → 实测体验 → 场景容量 → 逐档原始数据 → 附录」组织：场景容量表直接列出达到目标人数所需提升的 RPM / TPM / decode / 并发数值，原始数据表过长内容省略并可悬停查看完整内容；宣称 RPM / TPM 只作对照（手工填写优先，留空从 429 报错查找，不参与容量折算）；附录默认折叠给出口径、概念解释、场景体验要求与行业参考数据来源。人数结果是偏保守的规划容量，不是纯吞吐极限。
- 服务能力对比表把 2–5 份评估报告横向排成对比列，列按综合性能由高到低排列（依次比较目标人数达标场景数、最紧场景可服务人数、体验最佳 RPM、体验最佳 TPM），行内最高值绿色标注；使用建议由目标覆盖自动给出，仅供选型参考。
- 报告页头与页脚带 Token Lens Logo、产品名与版本号。
- PDF 由本机 Edge / Chrome 无头模式生成 A4 版式，自动展开折叠区。
- 分位样本不足时显示为 `—`：P95 需 ≥ 20、P99 需 ≥ 100、P99.9 需 ≥ 1000 个成功样本。
- 所有长指标说明统一在帮助弹窗中查看，按 Esc 关闭。

### 数据存放位置

配置、报告与历史记录都保存在本机，与程序本体分离：

| 内容 | 位置 |
| --- | --- |
| 配置 | `%LOCALAPPDATA%\TokenLens\config.json` |
| 默认输出 | `%LOCALAPPDATA%\TokenLens\outputs\` |
| 历史任务（报告与原始数据） | `%LOCALAPPDATA%\TokenLens\history\` |
| 运行日志 | `%LOCALAPPDATA%\TokenLens\logs\` |
| 多模态测试素材 | exe 同目录 `samples/`（首次启动自动释放） |

### 从源码构建

C# · WPF · .NET 8。需要 **.NET 8 SDK**（仅运行发布好的 exe 不需要）。先安装 SDK：

- 下载安装：<https://dotnet.microsoft.com/download/dotnet/8.0>
- 或使用 winget：`winget install Microsoft.DotNet.SDK.8`

安装后确认 `dotnet --list-sdks` 能看到 `8.x`，在仓库根目录执行：

```powershell
.\build.ps1
```

脚本会自动查找 PATH 或默认安装目录中的 `dotnet` 并检查 SDK 版本；如果 SDK 装在自定义目录，可指定 `DOTNET_EXE`：

```powershell
$env:DOTNET_EXE = "C:\path\to\dotnet.exe"
.\build.ps1
```

脚本会生成自包含单文件 `TokenLens.exe`，并同步 `README.md` 与 `CHANGELOG.md`。

运行回归测试（服务能力评估折算核心，零第三方依赖）：

```powershell
dotnet run --project tests\TokenLens.Tests
```

### 文档

- [更新日志](CHANGELOG.md)
- [性能指标测试方案调研](docs/性能指标测试方案调研.md)
- [模型负载测试方案调研](docs/模型负载测试方案调研.md)
- [服务能力评估体验要求与行业参考数据调研](docs/服务能力评估体验要求与行业参考数据调研.md)

### 反馈

欢迎通过 GitHub Issues 反馈问题与建议。提交问题时请附上 Windows 版本、模型提供方与复现步骤。

### 许可证

本项目基于 [MIT License](LICENSE) 开源。

---

## English

### What is Token Lens

Token Lens is a local Windows desktop tool for testing LLM APIs. It measures connectivity, latency, throughput, concurrency, quota and capacity, then converts the measured limits into registered users served, peak active users, primary bottlenecks and capacity gaps across seven built-in business scenarios — with HTML, PDF, Markdown and JSON report export.

- **Portable single file**: just one `TokenLens.exe`. Double-click to run — no .NET runtime installation, no registry writes.
- **End-to-end coverage**: chat and multimodal tests, quick multi-model probing, load testing, service capability assessment, quota diagnosis, regression & cache, multi-endpoint capability comparison, and Claude/Anthropic reseller authenticity checks.
- **Data, not scores**: reports present measured metrics, risks and recommendations without a composite score; peer SLO grading is a reference only, not a contractual acceptance result.
- **Bilingual UI and reports**: the interface and all exported reports support Simplified Chinese and English; the app follows the Windows display language on first launch (English by default for non-Chinese systems) and can be switched anytime from the globe menu in the top bar.

### Features

| Page | What it does |
| --- | --- |
| Chat test | Send text, images, audio or video and inspect model responses; one-click copy |
| Multimodal test | Text-to-image and text-to-video generation, auto-save results, export comparison reports |
| Quick probe | Test multiple models in parallel: connectivity, TTFT, generation speed, TPOT, errors and truncation |
| Load test | Apply concurrency/rate pressure to a single model in three business-intent modes: Steady concurrency (optionally “Run for a duration” for sustained capacity and long-run stability), Auto ramp, and Fixed rate (optionally “Include ramp/burst”); auto-stop has minimum-sample and sustained-failure gates, and results show confidence |
| Service capability assessment | Run 1K / 8K / 16K / 32K / 128K input tiers with optional quota probing (off by default); choose a cold-cache baseline or warm cache (a stable prefix built at each scenario's built-in hit rate and warmed before measuring); present experience, scenario capacity with required RPM/TPM/decode targets, and raw per-tier data; compare claimed vs measured RPM/TPM and translate measured limits into users served per scenario and the primary bottleneck; supports checkpoint resume and phase progress bars / cooldown countdown animations. Header tabs: Single Assessment / Capability Comparison |
| Capability comparison (assessment tab) | Pick 2–5 service capability assessment history tasks of the same type and compare serviceable-user ranges, tightest scenario, peak / best experience-qualified RPM and TPM, target coverage and usage suggestions in a compact table; channel names are editable and remembered; export to HTML / PDF |
| Quota diagnosis | Standalone page under Evaluation & Verification, below Capability Assessment and above Authenticity Check. By default probes only RPM / TPM (total) / concurrent streams (input TPM and output TPM live under the collapsed advanced option); five-dimension step-up probing to the first 429 with cooldown retry confirmation for a single 429, rate-window cooldown after a trip, upper-bound ranges, confidence, conservative lower-bound safe values, `Retry-After` parsing, and burst-bucket inference from the RPM ladder |
| Regression & Cache | Standalone page under Evaluation & Verification, below Quota Diagnosis and above Authenticity Check. Defaults to Combined Streaming & Multi-Turn Regression and Business Long-Text Template Regression, with an optional Cache-Hit Verification scenario (identical prefix repeat / same history multi-turn / cold-prefix baseline); supports self-baseline and official benchmark comparison. Use Load Test steady concurrency + duration for sustained capacity |
| Reseller authenticity check | Verify response structure, cache read/write and thinking signatures to check whether a Claude/Anthropic relay follows official behavior |
| History | Automatic HTML reports and raw data; open, export to HTML / PDF / Markdown / JSON, delete |

Common metrics include time to first token (TTFT), time to first answer (TTFA), generation speed (tok/s), TPOT, QPS / RPM / TPM, success rate, error rate, 429 throttling and latency percentiles (P50 / P95 / P99).

### Screenshots

| Service capability assessment | Capability comparison |
| --- | --- |
| ![Service capability assessment](docs/screenshots/ui-assessment.png) | ![Capability comparison](docs/screenshots/ui-compare.png) |
| **Chat test** | **Regression & Cache** |
| ![Chat test](docs/screenshots/ui-chat.png) | ![Regression & Cache](docs/screenshots/ui-scenario.png) |
| **Quick probe** | |
| ![Quick probe](docs/screenshots/ui-quick.png) | |

### Quick start

1. Download `TokenLens-v1.4.0.exe` (~85 MB, Windows 10 / 11 x64) from [Releases](https://github.com/0xkaiiii/TokenLens/releases/latest).
2. Double-click to run, then click the connection status pill in the top bar and enter your Base URL and API key. Protocol options: OpenAI-compatible / Anthropic / auto-detect. Click **Save** to apply.
3. Pick a page from the left sidebar:
   - Check which models are available → **Quick probe**
   - Find the throughput knee, rate-limit point and sustained capacity → **Load test** (use **Quota Diagnosis** for rate-limit attribution)
   - Run functional regression, cache-hit validation and baseline comparison → **Regression & Cache**
   - Translate measured capacity into business capacity or compare endpoints / channels → **Service capability assessment** (Single Assessment / Capability Comparison tabs)
4. Use **Export ▾** in the result area for HTML / PDF / Markdown / raw JSON. Reports and raw data are also archived automatically under **History**.

#### Connection & network

- OpenAI-compatible, Anthropic or auto-detected protocol.
- Automatic intranet / VPN route detection with direct or proxy selection; connection history keeps multiple Base URLs and API keys.
- Reasoning is disabled by default to measure the real response; models that cannot disable thinking are flagged and run at their lowest level.
- UI follows the Windows light / dark setting by default, with manual override.
- UI and exported report language follows the system by default: Simplified Chinese for Chinese systems, English otherwise. Switch between Follow system / 简体中文 / English from the top bar.

#### Reports & methodology

- Reports follow **Conclusion → Main results → Evidence → Definitions & Appendix**: each fact appears once, scopes such as scenario / model / load level are reported separately, and raw details, prompts and long definitions stay in folded appendices.
- Module boundaries: Load Test owns performance curves and sustained capacity (steady concurrency + run for a duration); Regression & Cache owns combined streaming/multi-turn regression, the business long-text template, and cache-hit verification; Quota Diagnosis only attributes rate-limit dimensions with ranges and confidence (dimensions are probed independently and safe values cannot be stacked); Single Assessment is the only module that reports business serviceable users and target coverage.
- Service capability assessment supports checkpoint resume: completed concurrency levels, input tiers and quota dimensions are saved after manual stop, errors or unexpected exits, and the run can resume from the checkpoint; the running state uses phase progress chips, input-tier markers, a cooldown countdown bar and smooth animations.
- Service capability assessment uses scenario-level first-token wait and streaming-speed requirements (a uniform 60 tok/s basic threshold) with a 0.7 safety factor. The report follows “Summary → Measured Experience → Scenario Capacity → Raw Per-Tier Data → Appendix”: scenario capacity lists required RPM / TPM / decode / concurrency values to reach each target, raw tables truncate long content with full hover text, claimed RPM / TPM are shown for comparison only (manual entry first; otherwise looked up in 429 errors; never used in capacity calculations), and the folded appendix provides methodology, concept definitions, scenario experience requirements and industry reference data with sources. Reported user counts are a conservative planning capacity, not a raw throughput ceiling.
- The capability comparison sheet lines up 2–5 assessment reports as columns ranked by composite performance (in order: scenarios meeting the target, tightest serviceable users, best experience-qualified RPM, best experience-qualified TPM), highlighting the row's highest value in green; usage suggestions are derived automatically from target coverage and are for selection reference only.
- Report header and footer carry the Token Lens logo, product name and version.
- PDF export uses local Edge / Chrome headless mode for A4 layout and expands collapsed sections automatically.
- Percentiles show `—` when samples are insufficient: P95 needs ≥ 20, P99 needs ≥ 100, P99.9 needs ≥ 1000 successful samples.
- Long metric explanations open in a unified help dialog; press Esc to close.

### Where data is stored

Configuration, reports and history stay on your machine, separate from the executable:

| Item | Location |
| --- | --- |
| Configuration | `%LOCALAPPDATA%\TokenLens\config.json` |
| Default outputs | `%LOCALAPPDATA%\TokenLens\outputs\` |
| History (reports & raw data) | `%LOCALAPPDATA%\TokenLens\history\` |
| Logs | `%LOCALAPPDATA%\TokenLens\logs\` |
| Multimodal sample assets | `samples/` next to the executable (released on first launch) |

### Build from source

C# · WPF · .NET 8. Requires the **.NET 8 SDK** (not needed to run the released exe). Install the SDK first:

- Download: <https://dotnet.microsoft.com/download/dotnet/8.0>
- Or via winget: `winget install Microsoft.DotNet.SDK.8`

Verify `dotnet --list-sdks` shows `8.x`, then run in the repository root:

```powershell
.\build.ps1
```

The script automatically locates `dotnet` on PATH or in standard install folders and checks the SDK version. If the SDK is in a custom location, set `DOTNET_EXE`:

```powershell
$env:DOTNET_EXE = "C:\path\to\dotnet.exe"
.\build.ps1
```

The script produces a self-contained single-file `TokenLens.exe` and syncs `README.md` and `CHANGELOG.md`.

Run the regression tests for the assessment conversion core (no third-party dependencies):

```powershell
dotnet run --project tests\TokenLens.Tests
```

### Documentation

- [Changelog (中文)](CHANGELOG.md)
- [Performance metric research (中文)](docs/性能指标测试方案调研.md)
- [Load testing research (中文)](docs/模型负载测试方案调研.md)

### Feedback

Please use GitHub Issues for bug reports and suggestions. Include your Windows version, model provider and reproduction steps.

### License

Released under the [MIT License](LICENSE).
