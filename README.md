# Dreamless

前后端分离的多租户企业级管理框架：**.NET 10** + **SQL Server** + **SqlSugar** + **JWT** + **Elsa Workflows 3** + **Hangfire** + **SignalR** + **Magicodes.IE** + **React 18** + **Ant Design Pro**。

---

## 目录结构

```text
Dreamless/
├── .agents/                  # AI 开发约定与模块生成技能（rules / skills）
├── backend/
│   ├── Dreamless.Core/       # 实体（BaseEntity / BaseTenantEntity / BaseDeptEntity）与枚举
│   ├── Dreamless.Application/# DTO、服务接口（IAppService 自动注册）、权限常量、分页查询模型
│   ├── Dreamless.Infrastructure/ # 服务实现、SqlSugar 过滤器与审计、DbSeeder、Excel、Elsa 工作流、低代码引擎
│   └── Dreamless.WebApi/     # 薄控制器、JWT 鉴权、权限校验、异常与审计中间件、Hangfire、SignalR Hub
├── frontend/
│   └── src/
│       ├── assets/iconfont/  # 本地 Iconfont（iconfont.js / iconfont.json / *.svg）自动发现目录
│       ├── components/       # AdminTable（拖拽调宽/列设置）、SchemaFields、IconPicker 等
│       ├── layouts/          # ProLayout 主框架与动态站点品牌（名称 / Logo / Favicon / 版权）
│       ├── locales/          # zh-CN / en-US 界面文案
│       ├── pages/            # 按菜单 Component 动态映射的业务页面 + 个人资料页
│       └── theme/            # 主题色、暗黑模式、字号与站点配置 Context
└── docker-compose.yml        # 备用独立 SQL Server 2022 容器（映射端口 1434）
```

---

## 快速启动

### 1. 准备数据库（SQL Server 2022）

当前 [appsettings.json](backend/Dreamless.WebApi/appsettings.json) 默认连接本机 **1433** 端口上的 SQL Server Docker 容器（库名 `Dreamless`）：

```text
Server=127.0.0.1,1433;Database=Dreamless;User Id=sa;Password=Asura@520;TrustServerCertificate=True;Encrypt=False;
```

如果本机没有现成的 1433 SQL Server，可用仓库自带的 [docker-compose.yml](docker-compose.yml) 启动一个映射在 **1434** 端口的容器，并通过环境变量 `DREAMLESS_CONNECTION` 覆盖连接串：

```bash
docker compose up -d
export DREAMLESS_CONNECTION="Server=127.0.0.1,1434;Database=Dreamless;User Id=sa;Password=Dreamless@2026;TrustServerCertificate=True;Encrypt=False;"
```

### 2. 启动后端

```bash
cd backend
dotnet run --project Dreamless.WebApi --launch-profile http
```

- 首次启动会自动建库、CodeFirst 建表、执行字段补丁，并由 `DbSeeder` 幂等写入菜单、按钮、字段元数据、字典、系统配置与演示数据。
- API 地址：`http://localhost:5088`
- Hangfire 面板：`http://localhost:5088/hangfire`

### 3. 启动前端

另开一个终端：

```bash
cd frontend
npm install
npm run dev
```

- 前端地址：`http://localhost:5173`（Vite 已将 `/api` 和 WebSocket `/hubs` 代理到 `http://localhost:5088`）。

---

## 演示账号

租户编码统一为 `default`：

| 用户 | 密码 | 说明 |
| --- | --- | --- |
| `admin` | `Admin@123456` | 宿主管理员，跳过按钮权限、字段权限和数据范围 |
| `clerk` | `Clerk@123456` | 研发部，角色 `Clerk`，数据范围「本部门及下级」，不能查看、导出邮箱和手机 |
| `fe` | `Clerk@123456` | 前端组（研发部下级），`clerk` 可见 |
| `marketing` | `Clerk@123456` | 市场部，`clerk` 不可见 |

> 右上角支持 **中文 / English** 实时切换、主题色、日间/夜间模式与字号缩放。菜单与列名来自后端接口，界面文案来自前端语言包；Excel 导入表头跟随当前语言，导入时请使用同一种语言下载的模板。

---

## 核心能力

- **多租户与数据权限**：业务实体继承 `BaseTenantEntity`（自动租户隔离）或 `BaseDeptEntity`（叠加部门范围）。数据范围按角色取并集：全部、本部门及下级、本部门、仅本人、自定义部门。
- **字段级 RBAC**：角色可分别配置字段的「查看 / 编辑 / 导出」权限；无查看权限的字段不返回明文。
- **可定制表格列（`AdminTable`）**：支持用户按页面保存列显示、顺序、固定列、多列默认排序与自定义列宽（支持表头右侧拖拽调宽、双击恢复自动宽度，或在「列设置」抽屉中调整）；未设宽度时默认按内容自动撑宽。状态与审批状态均带颜色标签区分。
- **系统配置与个人中心**：
  - 「系统管理 / 系统配置」可按租户配置网站名称、副标题、Logo、浏览器标签页图标（Favicon）、用户默认密码（新建/导入留空自动生效）与底部版权信息，并实时同步到登录页、标签栏与顶栏；
  - 右上角头像菜单可进入「个人资料」修改个人头像、基本信息及密码。
- **可视化菜单图标**：菜单管理与代码生成接入 `IconPicker`，内置全量 Ant Design 图标（线框/实底/双色）并支持从 [iconfont.cn](https://www.iconfont.cn/) 下载 `iconfont.js` / `iconfont.json` 或 `.svg` 放到 `frontend/src/assets/iconfont/` 目录自动识别。
- **字典、导入导出与审计日志**：内置「字典管理」；基于 Magicodes.IE 实现导入导出（受字段可导出/可编辑约束）；支持在线开关与切换操作日志存储目标（数据库 / 文件）。
- **低代码生成**：在「开发工具 / 低代码生成」按「自定义/其他」「系统配置」「Elsa 工作流」「Hangfire」分类浏览数据表（演示表 `Biz_Customer`），预览并生成前后端代码及菜单/字段种子。生成后需重新编译并重启 API，再重新登录刷新菜单。
- **审批流（Elsa Workflows 3）**：
  - 使用 Elsa 3 持久化挂起与书签恢复驱动审批流转，业务审批单状态支持颜色区分与进度时间轴；
  - 流程设计器支持拖拽排序、上下移动、复制/删除节点，每个节点支持多用户或多角色审批、或签（`Any`）/ 会签（`All`）；
  - 流程按业务类型（`BizType`，绑定 `approval_biz_type` 字典）限制同一类型仅允许启用一条流程，审批单支持关联 `(BizType, BizId)` 并在审批结束时自动触发 `IApprovalCallback` 回调。
- **实时通知与后台任务**：基于 SignalR（`/hubs/notify`）实现站内消息实时推送，基于 Hangfire 调度周期任务。

---

## 配置与安全提醒

- 后端核心配置位于 [appsettings.json](backend/Dreamless.WebApi/appsettings.json)（连接串、JWT、CORS、日志存储）。
- 生产环境上线前请务必更换数据库 `sa` 密码与 JWT 签名密钥（`Jwt:Key` 至少 32 字节）。
