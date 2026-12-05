---
name: dreamless-verify
description: >-
  按 Dreamless 工程规范执行前后端编译检查、Docker SQL Server 库表与种子核验及常见运行问题排查。
  当完成代码修改需要验收、排查构建/启动错误、检查数据库表结构或确认低代码生成结果时使用。
---

# Dreamless 构建与数据库核验

每次修改代码后，按变更范围执行对应的构建与数据库核验，避免只改一端或遗漏运行时生效步骤。

## 1. 后端编译验证

```bash
cd backend && dotnet build --no-restore
```

- 在受限沙盒环境下若提示“无法确定用户的主目录 / `DOTNET_CLI_HOME`”，说明需要申请外部执行权限来访问本机 `.dotnet` 与 NuGet 缓存。
- 若新增了 NuGet 包或首次拉取依赖，去掉 `--no-restore` 执行 `dotnet build`。

## 2. 前端类型检查与生产构建

```bash
cd frontend && npm run build
```

- 该命令依次执行 `tsc --noEmit && vite build`，会同时校验 TypeScript 类型、JSX 与打包产物。
- 涉及语言包改动时，确认 `frontend/src/locales/zh-CN.json` 与 `frontend/src/locales/en-US.json` 成对更新且无 JSON 语法错误。

## 3. 本地 Docker SQL Server 核验

当变更涉及实体、索引、`DbSeeder` 种子或表列说明时，可直接连入本机 Docker SQL Server（容器名 `mssql`、库名 `Dreamless`）核验，命令中密码使用环境变量或占位符 `<SA_PASSWORD>`：

```bash
docker exec mssql /opt/mssql-tools18/bin/sqlcmd -S 127.0.0.1 -U sa -P "<SA_PASSWORD>" -C -d Dreamless -Q "
SELECT t.name AS TableName, c.name AS ColumnName, TYPE_NAME(c.user_type_id) AS DataType, c.is_nullable, ep.value AS Description
FROM sys.columns c
INNER JOIN sys.tables t ON c.object_id = t.object_id
LEFT JOIN sys.extended_properties ep ON ep.major_id = c.object_id AND ep.minor_id = c.column_id AND ep.class = 1 AND ep.name = N'MS_Description'
WHERE t.name = N'<TableName>';
"
```

## 4. 低代码与运行时生效排查清单

- **低代码生成产物**：检查前后端各项目 `Generated/` 目录及 `frontend/src/pages/{模块}/{资源}/`。
- **后端改完接口没生效**：运行中的 `Dreamless.WebApi` 不会热加载 C# 代码，修改服务、实体、DTO 或控制器后需重新编译并重启后端进程。
- **新菜单/新权限看不到**：确认 `DbSeeder` 已幂等写入并执行过，且前端需要退出重新登录以刷新权限码与动态菜单树。
