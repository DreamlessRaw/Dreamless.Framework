---
name: dreamless-module
description: >-
  按 Dreamless 现有分层新增管理模块：实体、DTO、服务、控制器、权限码、菜单与字段种子、AdminTable 页面。
  在新增页面、CRUD、实体、权限、菜单、字段、导入导出，或用户提到 pageCode、BaseTenantEntity、AdminTable、SchemaFields、低代码生成时使用。
---

# 新增 Dreamless 管理模块

手写模块以职位为样板，不要另起一套分层、ORM 或页面结构。样板文件：

- `backend/Dreamless.Core/Entities/SystemEntities.cs` 中的 `SysPosition`
- `backend/Dreamless.Application/Dtos/Dtos.cs` 中的 `PositionQuery` / `PositionListDto` / `PositionSaveDto` / `PositionImportDto`
- `backend/Dreamless.Application/Abstractions/IServices.cs` 中的 `IPositionService`
- `backend/Dreamless.Application/Common/FrameworkTypes.cs` 中的 `Permissions.Position*`
- `backend/Dreamless.Infrastructure/Services/PositionService.cs`
- `backend/Dreamless.WebApi/Controllers/SystemControllers.cs` 中的 `PositionsController`
- `backend/Dreamless.Infrastructure/Persistence/DbSeeder.cs` 中 `system.position` 的菜单、按钮、字段
- `frontend/src/pages/system/position/index.tsx`

## 先选基类

- 平台级、不按租户隔离（租户、菜单）：`BaseEntity`
- 业务数据默认：`BaseTenantEntity`。登录后的查询已按当前租户过滤，宿主管理员也不跨租户
- 还要按部门做数据范围：`BaseDeptEntity`，`DeptId` 可空
- 纯关联表可以不继承 `BaseEntity`，自行声明主键

## 命名

同一资源用三套分隔符，不要混用。

| 用途 | 职位示例 |
| --- | --- |
| 表名 | `SysPosition` |
| pageCode | `system:position` |
| 权限码 | `system:position:list` / `add` / `edit` / `delete` / `import` / `export` |
| 菜单码 | `system.position`，按钮 `system.position.add` |
| 路由 / 组件 | `/system/position` ，`system/position/index` |
| 字段文案键 | `field.system.position.name`（pageCode 的冒号改成点） |
| 菜单文案键 | `menu.system.position` |
| 接口 | `/api/positions` |

`FieldName`、DTO 属性、表格 `dataIndex` 用 camelCase。`Code` 列 `LockVisible = true`。

## 落地顺序

1. 实体放 `Dreamless.Core`。字符串加 `[SugarColumn(Length = …)]`，可空值加 `IsNullable = true`。字符串列的 nvarchar 由 SqlSugar 统一处理，不必再写 `DataType`。
2. 在 `Dtos.cs` 增加 `XxxQuery : PageQuery`、`XxxListDto`、`XxxSaveDto`、需要导入时再加 `XxxImportDto`。导出表头和导入列名用字段文案键，过滤器用 `InfrastructureHeaderFilter`。
3. 在 `IServices.cs` 增加 `IXxxService : IAppService`。实现类会按接口自动注册为 Scoped，不要再手写 DI。
4. 在 `Permissions` 增加常量。控制器只用这些常量。
5. 服务放 `Dreamless.Infrastructure/Services`，主构造函数注入 `ISqlSugarClient`、`ICurrentUser`、`IFieldAccessService`、`IExcelService`、`ILocalizationService`。页面码写成 `private const string Page`。
6. 控制器放 `Dreamless.WebApi/Controllers`。类上 `[Authorize]`，每个动作 `[HasPermission]`。方法只转给服务。导出返回 xlsx。
7. 在 `DbSeeder` 里幂等补菜单、按钮、`SysField`、`SysI18n`（zh-CN 与 en-US），并调用现有的字段授权。用菜单码做 `AnyAsync` 判断，重复启动不能插第二套。
8. 页面放 `frontend/src/pages/{模块}/{资源}/index.tsx`。菜单 `Component` 去掉 `.tsx` 后能对上 `import.meta.glob('./pages/**/*.tsx')`。不要在 `App.tsx` 注册管理页路由。
9. 页面自己调用的 `t('…')` 同时写入 `zh-CN.json` 和 `en-US.json`。列名和菜单名来自接口，不要再在前端语言包里复制一份。

## 服务写法

对照 `PositionService`：

- 列表先关键字，再 `QueryFilter.Apply`，再可选的精确条件，再 `QuerySort.Apply`。没有排序时按 `Sort`、`Id`。分页用 `NormalizedPage` / `NormalizedSize`。
- 映射成 ListDto 后调用 `fields.Mask`。没有查看权限的值不能出现在响应里。
- 新增和修改用 `fields.CopyEditable`，然后写回租户和需要 trim 的必填项。`TenantId == 0` 时用 `current.TenantId`。
- 编码在当前租户内唯一。失败抛 `BusinessException(await l10n.T("error.xxx", "中文兜底"))`，找不到用 404。
- 删除只把 `IsDeleted` 设为 true，并用 `UpdateColumns` 更新 `IsDeleted`、`UpdateTime`、`UpdateUserId`。有子数据时先拒绝。
- 不要再手写 `IsDeleted == false` 或 `TenantId == current.TenantId`。这两条是 SqlSugar 全局过滤器。
- 导入先 `excel.ReadAsync`，有错就原样返回 `Errors`；按业务键更新已有行，否则新增。导出复用列表查询，走 `excel.ExportAsync`。

## 页面写法

照 `frontend/src/pages/system/position/index.tsx`：

- `AdminTable` 的 `pageCode`、`permissions`、导入导出地址和接口路径与后端一致。`request` 使用 `@/api/client` 的 `api`，路径不带 `/api`。
- 表单用 `ModalForm` + `SchemaFields`，`width` 和 `modalProps` 用 `wideModal`。新建默认值至少包含 `status: 'Enabled'`。
- 保存成功后 `message.success(t('common.saved'))`，关闭弹窗并 `actionRef.current?.reload()`。
- 只有字段元数据表达不了的控件才放进 `SchemaFields` 的 `renderers`，并尊重 `column.canEdit`。部门、角色这类关联参照 `pages/system/user/index.tsx`。

## 低代码生成

表已经在库里、且就是单表 CRUD 时，走「开发工具 / 低代码生成」，不要再手写一套平行文件。生成物在各项目的 `Generated/` 与 `frontend/src/pages/{模块}/{资源}/`。生成后要重新编译并重启 API，再重新登录。

有树、主从、额外动作、跨表校验或特殊字段控件时用手写流程，仍复用上面的权限、字段和页面约定。

## 完成前核对

- 权限常量、菜单按钮、`HasPermission`、前端 `permissions` 四处码一致
- 新字段进了 `SysField`，并给已经配置过字段权限的角色授权，否则这些角色看不到新列
- 空库启动后菜单、字段和中英文文案都在
- 列表被 Mask，保存走 CopyEditable，删除是软删除
