---
trigger: glob
description: Dreamless 管理页的表格、表单和接口约定
globs: "**/frontend/src/**/*.ts, **/frontend/src/**/*.tsx"
---

# 管理页

新页面照 `frontend/src/pages/system/position/index.tsx`。列表用 `AdminTable`，表单用 `ModalForm` 加 `SchemaFields`，宽度用 `wideModal`。

- `pageCode` 与后端 `SysField.PageCode` 相同，例如 `system:position`。
- `permissions` 使用 `system:position:add` 这一类权限码。有导入导出时同时传 `importUrl`、`exportUrl`、`templateUrl`。
- 请求走 `@/api/client` 的 `api`，路径从资源名开始，例如 `/positions`。不要加 `/api`，也不要另建 axios。
- 列和表单项来自 `/meta/pages/{pageCode}/columns`。`SchemaFields` 能表达的字段不要手写；关联、树、上传放进 `renderers`，并遵守 `column.canEdit`。
- 新建默认值包含 `status: 'Enabled'`。保存后提示 `t('common.saved')`，关闭弹窗并 `actionRef.current?.reload()`。
- 界面文案用 `useTranslation()`。列名不要写进 `locales/*.json`。
- 菜单能打开页面即可，不要在 `App.tsx` 增加管理页路由。

```tsx
<AdminTable
  ref={actionRef}
  pageCode="system:position"
  permissions={{ create: 'system:position:add', edit: 'system:position:edit', delete: 'system:position:delete' }}
  request={(params) => api.get('/positions', { params }).then((response) => response.data)}
/>
```
