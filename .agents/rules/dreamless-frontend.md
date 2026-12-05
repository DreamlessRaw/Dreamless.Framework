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
- 树形表格（如部门）使用 `<AdminTable pagination={false} defaultExpandAll ... />`；树形选择器 `ProFormTreeSelect` 加 `treeDefaultExpandAll: true`，`<Tree>` 加 `defaultExpandAll`。
- 图标选择与展示统一使用 `IconPicker` 与 `@/components/icons` 的 `renderIcon()`（支持 Ant Design 图标与 `frontend/src/assets/iconfont/`）。
- 状态和审批状态字段只要配置了字典码（`status`、`approvalStatus`、`approvalTaskStatus`），`AdminTable` 会自动渲染彩色 `<Tag>`，无需在页面重复写列渲染。
- 左右分栏页面（如用户管理、字典管理）在 `styles.css` 中使用 CSS Grid，右侧列表列宽设为 `minmax(0, 1fr)` 并提供 `@media (max-width: 960px)` 单列回退；右侧表格通过 `ref.reload(true)` 联动刷新，不要靠切换 `key` 反复卸载重挂。

```tsx
<AdminTable
  ref={actionRef}
  pageCode="system:position"
  permissions={{ create: 'system:position:add', edit: 'system:position:edit', delete: 'system:position:delete' }}
  request={(params) => api.get('/positions', { params }).then((response) => response.data)}
/>
```
