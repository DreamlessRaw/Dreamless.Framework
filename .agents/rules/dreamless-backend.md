---
trigger: glob
description: Dreamless 后端实体、服务和控制器约定
globs: "**/backend/**/*.cs"
---

# 后端

实体继承 `BaseEntity`、`BaseTenantEntity` 或 `BaseDeptEntity`。主键是 `long` 自增。字符串写 `[SugarColumn(Length = …)]`，可空列加 `IsNullable = true`。nvarchar 已在 SqlSugar 里统一设置。

服务用主构造函数，页面码做成常量。列表顺序：关键字、`QueryFilter.Apply`、精确条件、`QuerySort.Apply`，默认 `Sort` 再 `Id`。分页用 `NormalizedPage` 和 `NormalizedSize`。

```csharp
var dto = Map(row);
fields.Mask(dto, access);
```

写入先 `fields.CopyEditable`，再补 `TenantId` 和 trim。删除只更新软删除和审计列：

```csharp
entity.IsDeleted = true;
await db.Updateable(entity)
    .UpdateColumns(x => new { x.IsDeleted, x.UpdateTime, x.UpdateUserId })
    .ExecuteCommandAsync();
```

控制器保持 `[Authorize]`，每个动作加 `[HasPermission(Permissions.Xxx)]`。方法体只调用服务。导出的 Content-Type 是 `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`。

导出 DTO 用 `[ExcelExporter]` 和 `[ExporterHeader(DisplayName = "field.system.position.name")]`，导入用 `[ExcelImporter]` 与 `InfrastructureHeaderFilter`。表头是文案键，不是中文硬编码。

种子用菜单码或 `PageCode + FieldName` 做存在判断。字段文案键是 `field.{pageCode 把冒号换成点}.{field}`。新字段要走现有字段授权，否则已收紧字段权限的角色看不到它。
