---
trigger: glob
description: Dreamless Elsa 3 审批流、回调与状态标签约定
globs: "**/backend/**/Workflow*/**/*.cs, **/backend/**/Approval*.cs, **/frontend/src/pages/workflow/**/*.tsx"
---

# 审批工作流

- 审批流基于 Elsa Workflows 3 持久化书签驱动（`ApprovalWorkflow`、`ApprovalActivity`、`ApprovalEngine`），不要绕过引擎直接改写 `WfRequest.Status` 或手动跳过待办任务。
- 同一租户内每个业务类型 `BizType`（对应字典 `approval_biz_type`）只允许启用一条 `WfFlow`；业务审批单通过 `(BizType, BizId)` 关联业务主键。
- 审批结束回调实现 `IApprovalCallback`（定义在 `backend/Dreamless.Application/Abstractions/IServices.cs`）。注意 `IApprovalCallback` 不继承 `IAppService`，不会被自动扫描注册，必须在 `backend/Dreamless.Infrastructure/DependencyInjection.cs` 中手动调用 `services.AddScoped<IApprovalCallback, ...>()`。
- 审批单状态（`Running`/`Approved`/`Rejected`/`Cancelled`）与任务状态（`Pending`/`Approved`/`Rejected`/`Skipped`）统一沿用 `AdminTable` 中的 `STATUS_TAG_COLORS` 配色规范。
