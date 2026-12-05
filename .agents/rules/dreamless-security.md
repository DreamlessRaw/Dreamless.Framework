---
trigger: glob
description: Dreamless 鉴权、角色等级、文件上传与字段权限安全约定
globs: "**/backend/Dreamless.WebApi/**/*.cs, **/backend/Dreamless.Infrastructure/Security/**/*.cs, **/backend/Dreamless.Infrastructure/Identity/**/*.cs, **/backend/Dreamless.Infrastructure/Services/MediaStorage.cs"
---

# 安全与权限

- 控制器默认标注 `[Authorize]`，每个业务动作显式标注 `[HasPermission(Permissions.Xxx)]`；匿名接口仅限登录、刷新令牌及明确公开的只读端点（如 `/api/configs/public`）。
- 图片、头像与站点资源上传统一通过 `MediaStorage.SaveImageAsync` 处理，禁止控制器直接拼接原始文件名落盘；不要在代码库中硬编码生产密码或 JWT 密钥。
- 用户与角色管理严格遵守角色等级约束（`OwnRoleLevel`）：不能赋予或提升高于当前操作者等级（`Level` 更小）的角色，也不能停用当前登录用户自己。
- 列表返回前必须执行 `fields.Mask`，写入前必须执行 `fields.CopyEditable`；不要绕过字段权限过滤。
