---
name: dreamless-db-schema
description: >-
  指导在 Dreamless 中新增或修改 SQL Server 数据表、字段、索引与 MS_Description 表/列说明，区分前端可见字段与对接预留字段，并同步到本地 Docker SQL Server。
  当用户提到加字段、建表、修改实体、索引、表说明、列说明、外部ID、数据库迁移或 MS_Description 时使用。
---

# 修改数据库结构与表列说明

Dreamless 使用 SqlSugar `CodeFirst.InitTables` 自动同步表结构，同时依赖 SQL Server 的 `MS_Description` 扩展属性向低代码工具提供表与字段说明。

## 落地步骤

1. **修改或新增实体**
   - 在 `backend/Dreamless.Core/Entities/` 选择合适的基类：全局/平台表用 `BaseEntity`，租户隔离表用 `BaseTenantEntity`，含部门数据范围用 `BaseDeptEntity`。
   - 标注 `[SugarTable("TableName", "表中文说明")]` 与 `[SugarColumn(Length = ..., IsNullable = ..., ColumnDescription = "列中文说明")]`。
   - 租户表的索引通过 `[SugarIndex]` 声明并以 `nameof(TenantId)` 开头；对已有数据的表新增字段应设为可空（`IsNullable = true`）或提供数据库默认值。
   - **如果是全新实体**：务必将其类型加入 `backend/Dreamless.Infrastructure/Persistence/SqlSugarSetup.cs` 的 `EntityTypes.All`。

2. **区分“前端可见字段”与“预留对接字段”**
   - **前端展示字段**：
     - 同步添加到 `Dtos.cs`（Query / ListDto / SaveDto / ExportDto / ImportDto）；
     - 在 `DbSeeder` 中补充 `SysField`、`SysI18n`（`zh-CN` 与 `en-US`）及已有角色字段授权。
   - **仅用于系统对接的预留字段（如 `ExternalId`）**：
     - **不要**写入 `SysField`，前端表格、搜索栏和弹窗表单即不会展示；
     - 在导出 DTO 标记 `[ExporterHeader(IsIgnore = true)]`；
     - 在服务 `Copy()` 中使用 `if (dto.Xxx != null)` 手动赋值（空字符串置 `null`，否则 `Trim()`），确保前端表单省略该字段时不覆盖已同步的值。

3. **补充 `MS_Description` 表/列说明**
   - 在 `backend/Dreamless.Infrastructure/Persistence/DbSeeder.cs` 的 `EnsureTableDescriptions()` 中幂等补充表与重要列的 `MS_Description`，便于「开发工具 / 低代码生成」（`CodeGenService.TablesAsync`）自动读取中文说明与建议菜单标题。

4. **立即同步到本地 Docker SQL Server（可选）**
   - 如不等待重启 API 触发 `InitTables` 或需要立即在运行中的数据库验证，可使用 `sqlcmd` 执行幂等 DDL：
     ```sql
     IF COL_LENGTH(N'dbo.<TableName>', N'<ColumnName>') IS NULL
         ALTER TABLE [dbo].[<TableName>] ADD [<ColumnName>] NVARCHAR(128) NULL;

     IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'<IndexName>' AND object_id = OBJECT_ID(N'dbo.<TableName>', N'U'))
         CREATE INDEX [<IndexName>] ON [dbo].[<TableName>] ([TenantId] ASC, [<ColumnName>] ASC);
     ```
   - 通过 `sys.sp_addextendedproperty` 补充 `MS_Description` 后，查询 `sys.columns` 关联 `sys.extended_properties` 确认数据类型、可空性与说明。
   - 注意不要把真实数据库密码提交进 `.agents/` 或其他版本库文件。

## 验证清单

- 执行后端编译：`cd backend && dotnet build --no-restore`
- 查询数据库确认目标列、索引与 `MS_Description` 已创建；重启正在运行的 WebApi 使新实体和 DTO 映射生效。
