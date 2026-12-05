---
trigger: glob
description: Dreamless 数据库实体、索引、表列说明与预留字段约定
globs: "**/backend/Dreamless.Core/Entities/*.cs, **/backend/Dreamless.Infrastructure/Persistence/*.cs"
---

# 数据库与实体

- 新增实体必须加入 `backend/Dreamless.Infrastructure/Persistence/SqlSugarSetup.cs` 中的 `EntityTypes.All`，否则 `CodeFirst.InitTables` 不会建表或同步列。
- 实体表和字段应标注 `[SugarTable("...", "表说明")]` 与 `[SugarColumn(..., ColumnDescription = "...")]`，并在 `DbSeeder.EnsureTableDescriptions()` 中幂等补充 SQL Server `MS_Description`，确保低代码生成可读取说明。
- 租户表的组合索引以 `nameof(TenantId)` 开头；软删除与租户隔离由 SqlSugar 全局过滤器处理，业务查询不要重复过滤 `IsDeleted == false` 或 `TenantId == current.TenantId`。
- 仅用于外部系统对接的预留字段（如 `SysUser.ExternalId`、`SysDept.ExternalId`）：不要写入 `SysField` 元数据（前端不展示），导出 DTO 标记 `[ExporterHeader(IsIgnore = true)]`，服务 `Copy()` 中仅在 `dto.Xxx != null` 时更新，防止前端表单保存覆盖外部同步值。
