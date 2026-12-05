---
name: dreamless-system-config
description: >-
  指导在 Dreamless 中新增租户级系统参数（SysConfig）、网站品牌配置（名称/副标题/Logo/Favicon/版权）或默认业务参数，并打通后端校验读取与前端实时同步。
  当用户提到系统配置、SysConfig、SystemConfigKeys、SiteConfig、默认密码、站点品牌、Favicon 或通用参数时使用。
---

# 新增与扩展 Dreamless 系统配置

系统配置按租户存储在 `SysConfig`，允许的类型有 `text`、`textarea`、`image`、`password`、`bool`、`number`。站点品牌与公开参数通过 `/api/configs/public` 和 `/api/configs/site` 下发，其余参数由后端服务按键读取。

## 落地步骤

1. **定义参数键常量**
   - 在 `backend/Dreamless.Application/Common/FrameworkTypes.cs` 的 `SystemConfigKeys` 中新增只读常量，避免散落字符串硬编码。

2. **写入幂等默认配置种子**
   - 在 `backend/Dreamless.Infrastructure/Persistence/DbSeeder.cs` 的 `EnsureConfigFeature()` 中补充默认配置项（`ConfigName`、`ConfigKey`、`ConfigValue`、`ValueType`、`IsSystem`、`Sort`、`Remark`），按 `(TenantId, ConfigKey)` 判重。
   - 系统内置项设 `IsSystem = true`（不允许删除或修改 `ConfigKey`/`ValueType`）。

3. **后端读取与校验**
   - 若参数需要特殊校验（例如密码最小长度、数值范围），在 `backend/Dreamless.Infrastructure/Services/ConfigService.cs` 的 `ValidateValue(...)` 中补充约束。
   - 对业务服务暴露专用读取方法（放在 `IConfigService` 与 `ConfigService`，如 `GetDefaultPasswordAsync()`），业务模块注入 `IConfigService` 读取。
   - 图片类配置（Logo、Favicon 等）复用 `/api/configs/upload` 与 `MediaStorage.SaveImageAsync`。

4. **前端站点品牌同步（如界面需展示）**
   - 同步扩展 `SiteConfigDto`（`backend/Dreamless.Application/Dtos/Dtos.cs`）与 `ConfigService.ToSiteConfig()`（`ConfigService.cs`）。
   - 在 `frontend/src/theme/siteConfig.tsx` 中更新 `SiteConfig` 类型与 `SiteConfigProvider`，按需刷新页面标题、Logo、Favicon 或页脚。
   - 在 `frontend/src/pages/system/config/index.tsx` 保存系统配置后调用 `reloadSiteConfig()` 让改动即时生效。

## 验证清单

- 执行后端编译：`cd backend && dotnet build --no-restore`
- 执行前端构建：`cd frontend && npm run build`
- 核对要点：新参数在空白库与已有库启动时都能幂等写入 `DbSeeder`，非系统配置仍受字段权限 `Mask` / `CopyEditable` 保护。
