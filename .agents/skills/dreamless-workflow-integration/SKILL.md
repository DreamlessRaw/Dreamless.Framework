---
name: dreamless-workflow-integration
description: >-
  指导将业务单据接入 Dreamless 的 Elsa Workflows 3 审批流：配置 approval_biz_type 字典、发起带 BizType/BizId 的审批单、实现并注册 IApprovalCallback 回写业务状态、在前端展示审批状态与进度时间轴。
  当用户提到审批接入、业务审批、IApprovalCallback、BizType、BizId、Elsa 工作流集成时使用。
---

# 接入 Dreamless 审批工作流

Dreamless 使用 Elsa Workflows 3 持久化书签驱动审批，业务单据通过 `(BizType, BizId)` 与审批单 `WfRequest` 解耦关联，审批结束由 `ApprovalEngine` 自动调度匹配的 `IApprovalCallback`。

## 落地步骤

1. **配置业务类型字典**
   - 在 `backend/Dreamless.Infrastructure/Persistence/DbSeeder.cs` 的 `approval_biz_type` 字典中幂等新增业务类型编码与中英文名称（例如 `order`、`leave`）。
   - 注意同一租户内每个 `BizType` 仅允许启用一条 `WfFlow` 审批流程。

2. **发起审批单**
   - 在业务实体中按需保留审批状态字段（如 `ApprovalStatus?` 或关联状态）。
   - 在业务服务中注入 `IApprovalService`，发起审批时传入 `BizType`、`BizId`（业务主键）、`Title`、`Content` 等信息；不要在业务代码里绕过 `ApprovalEngine` 直接改动 `WfRequest.Status` 或 `WfTask`。

3. **实现 `IApprovalCallback` 回调**
   - 在 `backend/Dreamless.Infrastructure/Services/` 新增实现 `IApprovalCallback`（接口定义在 `backend/Dreamless.Application/Abstractions/IServices.cs`）：
     - `BizType` 返回与字典一致的业务类型标识；
     - `OnFinishedAsync(ApprovalFinishedEvent context)` 根据 `context.Status`（`Approved` / `Rejected` / `Cancelled`）和 `(context.TenantId, context.BizId)` 幂等回写业务状态（注意后台触发时可能需要显式按 `context.TenantId` 定位记录）。

4. **手动注册 DI（关键）**
   - `IApprovalCallback` **不继承** `IAppService`，不会被 `AddDreamless` 的程序集扫描自动注册。
   - 必须在 `backend/Dreamless.Infrastructure/DependencyInjection.cs` 中显式添加：
     ```csharp
     services.AddScoped<IApprovalCallback, XxxApprovalCallback>();
     ```

5. **前端展示审批状态与详情**
   - 业务列表字段配置 `approvalStatus` 字典码后，`AdminTable` 会自动渲染彩色 `<Tag>`，无需在页面单独定制列颜色。
   - 查看审批流转时间轴可复用 `frontend/src/pages/workflow/ApprovalDetail.tsx`。

## 验证清单

- 执行后端编译：`cd backend && dotnet build --no-restore`
- 执行前端构建：`cd frontend && npm run build`
- 核对要点：
  - `approval_biz_type` 字典中存在对应 `BizType`
  - `DependencyInjection.cs` 已注册 `IApprovalCallback`
  - 回调 `OnFinishedAsync` 对重复或终态通知保持幂等
