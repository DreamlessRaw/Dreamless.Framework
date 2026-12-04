---
trigger: always_on
description: Dreamless 的分层、租户隔离和权限边界
---

# Dreamless

前后端分离的管理框架：.NET 10、SQL Server、SqlSugar、JWT、React、Ant Design Pro。

- Core 放实体和枚举。Application 放 DTO、服务接口、`Permissions`、`PageQuery`。Infrastructure 放服务、SqlSugar、种子和 Excel。WebApi 只做薄控制器。
- 实现 `IAppService` 的类会自动注册为 Scoped。不要再手写这条 DI。
- 管理页路由来自菜单的 `Component`（`system/position/index` → `frontend/src/pages/system/position/index.tsx`）。不要在 `App.tsx` 里登记管理页。
- 权限码是 `{模块}:{资源}:{动作}`，动作用 `list`、`add`、`edit`、`delete`、`import`、`export`。常量放在 `Permissions`。菜单码用点：`system.position`。
- 租户是默认隔离。业务实体继承 `BaseTenantEntity`；还要部门数据范围时继承 `BaseDeptEntity`。宿主管理员跳过按钮和字段权限，查询仍限当前租户。
- 删除是软删除。`IsDeleted == false` 和当前租户过滤由 SqlSugar 全局过滤器负责，业务查询里不要再写一遍。
- 列表返回前 `fields.Mask`，写入用 `fields.CopyEditable`。业务失败抛 `BusinessException(await l10n.T("error.xxx", "中文兜底"))`。
- 列名和菜单名来自接口文案。前端语言包只放页面自己用 `t()` 调用的界面文案，中英文一起改。
- 新模块要幂等写入 `DbSeeder`（菜单、按钮、字段、文案、字段授权）。标准单表 CRUD 优先走低代码生成；生成文件在 `Generated/` 下。
