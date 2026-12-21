# 服务能力评估 · 场景首 Token 容忍时长（TTFT SLO）调研

> 调研日期：2026-12-21
> 目的：回答“不同业务场景的客户能容忍多久才看到第一个 token”，为「模型服务能力评估」按场景选 SLO 合格档提供依据。

## 一、通用人因与行业基准

- **Nielsen Norman Group（Jakob Nielsen, 1993）**：0.1 s 视为即时响应；1.0 s 是保持用户思路不被打断的上限；10 s 是维持注意力的上限，超过 10 s 需要明确的进度反馈和可中断入口。
  - <https://www.nngroup.com/articles/response-times-3-important-limits/>
- **Google RAIL**：用户输入后 100 ms 内给出响应；页面主内容加载目标 5 s。
  - <https://web.dev/articles/rail>
- **MLPerf Inference**：Server 场景 TTFT/TPOT 目标 2000 ms / 200 ms；Interactive（实时对话）450 ms / 40 ms；Llama 3.1 8B（Small LLM）目标 TTFT ≤ 2 s、TPOT ≤ 100 ms。
  - <https://github.com/mlcommons/inference_policies/blob/master/inference_rules.adoc>
  - <https://mlcommons.org/2025/09/small-llm-inference-5-1/>
- **AWS Agentic AI Lens**：对话/客服目标是数百毫秒到 1 s 内开始输出；Agent 需要把 TTFT 与端到端耗时拆开看，并用流式输出/进度反馈承接多秒级任务；语音场景远比文本严格。
  - <https://docs.aws.amazon.com/wellarchitected/latest/agentic-ai-lens/agentperf02-bp04.html>
- **Azure OpenAI 延迟口径**：`TTLT = TTFT + TBT × Tokens Generated`；TTFT 随 prompt token 增大而上升，长上下文和排队会直接推高 TTFT。
  - <https://learn.microsoft.com/en-us/azure/ai-foundry/openai/how-to/latency>
- **Redis LLM UX**：沿用 0.1 s / 1 s / 10 s 阈值；指出代码助手与客服的容忍曲线不同，长任务可在 2–3 s 先给出可执行的首步/提纲，避免用户长时间空白等待。
  - <https://redis.io/blog/how-to-improve-llm-ux-speed-latency-and-caching/>
  - <https://redis.io/blog/streaming-llm-responses/>
- **代码补全从业者调研（599 人，arXiv:2301.03846）**：token 级补全 85% 期望 ≤200 ms，仅 15% 能接受 >400 ms；语句级补全 83% 希望平均生成一行 <1 s，80% 期望语句级完成 ≤2 s，只有 4% 愿意等 >5 s。
  - <https://arxiv.org/abs/2301.03846>
- **本地调研汇总**（MLPerf/Artificial Analysis/压测实践）：对话类 TTFT P95 可参考 ≤1.5 s，压力场景以分位数为准而非均值。
  - `docs/性能指标测试方案调研.md`
  - `docs/模型负载测试方案调研.md`

## 二、Token Lens 评估场景取值（TTFT P95 上限）

评估用于容量规划，因此采用 **P95 首 Token 延迟**（不是平均），且只在“无 429/错误、成功率 ≥99%、单流 TPS 达场景目标”的健康档中选最高合格档，再乘 0.7 安全系数。

| 场景 | 输入/输出 token | 场景特征 | TTFT P95 容忍上限 | 取值依据 |
| --- | --- | --- | ---: | --- |
| 轻量客服 | 1K / 0.5K | 面向客户的高频短对话 | 1.5 s | 1 s 心流阈值与 Server 2 s 基准之间；客服不能出现 2 s 以上空白 |
| 办公助手 | 8K / 1K | 办公文档/写作辅助 | 2.0 s | 对齐 MLPerf Server TTFT 2 s，属于非实时但高频交互 |
| 知识库问答 | 16K / 0.8K | 检索 + 重排 + 生成（RAG） | 3.0 s | 检索链路额外占用 0.5–1.5 s，端到端首字控制在 3 s 内 |
| 编码助手 | 32K / 2K | 对话式代码生成/解释 | 5.0 s | 代码补全调研中仅 4% 愿意等 >5 s；32K 上下文 prefill 基础上限 |
| 通用 Agent | 32K / 2K | 多步工具调用 | 8.0 s | 需流式进度反馈，仍控制在 10 s 注意力上限内 |
| 长文档审阅 | 64K / 2K | 长文档审阅/摘要 | 15.0 s | 审阅型任务可容忍更长等待，但超过 10 s 必须有进度反馈 |
| 仓库级编码 | 128K / 4K | 仓库级长任务 Agent | 20.0 s | 长上下文 + 多步规划，属于 8–20 s+ 的 Agent 任务窗口 |

> 这些是**业务体验假设**，不同客户可按自身业务调整；报告里会逐场景展示 SLO 与采用的合格档位，方便核对与替换。

## 三、算法落地

1. `CustomerScenario` 新增 `TtftSloMs` 字段，默认场景按上表配置。
2. 每个场景在自己的匹配输入档里，按 `TTFT P95 ≤ TtftSloMs`、无 429/错误、成功率 ≥99%、单流 TPS P50 达标选最高合格档；不再把“仅未限流/成功率达标但 TTFT 已严重超 SLO”的最高档当作容量依据。
3. 后续的 RPM / TPM / 并发 / prefill / decode 五项上限和 0.7 安全系数都基于该合格档计算，再折算可服务注册人数与忙时活跃人数。
4. 报告展示每个场景的 SLO、合格档并发、以及合格档样本量不足 10 的提醒；无任何档位满足 SLO 时明确标出，计为 0 人。
5. 同时修正：场景瓶颈与提升建议使用场景匹配档而非 32K 主档；prefill 匹配使用匹配档实际平均输入；prefill/decode 统一乘安全系数；HTML/Markdown 场景表补齐 SLO 列与口径说明。
6. 新增 **16K 输入档**（约 16K 输入）补足 8K 与 32K 之间知识库问答场景；场景输入落在两档几何中点且对应档位未测时标记为未验证，不再按档位顺序回退。
