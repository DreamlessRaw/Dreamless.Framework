# 本地 Iconfont 图标目录

本目录用于存放从 [iconfont.cn](https://www.iconfont.cn/) 下载到本地的图标资源文件。前端会通过 Vite 自动扫描并注册到菜单「图标」选择器及侧边栏菜单中，无需修改代码。

## 方式一（推荐）：iconfont.cn Symbol 模式

1. 在 iconfont.cn 打开你的图标项目，点击 **「下载至本地」**。
2. 解压压缩包后，将 `iconfont.js`（和可选的 `iconfont.json`）复制到本目录（可直接覆盖本目录中的示例文件，也可以改名并存多组 `*.js` / `*.json`）。
   - `iconfont.js`：提供矢量图标 `<symbol>` 定义（支持单色与多色图标）。
   - `iconfont.json`：提供图标中文名称，用于在图标选择器里按名称搜索。
3. 保存后刷新页面即可在图标选择器的 **「Iconfont 本地资源」** 页签中看到并选中它们，保存到菜单的格式为 `iconfont:<图标id>`（如 `iconfont:icon-warehouse`）。

## 方式二：单个 SVG 文件

直接把从 iconfont.cn 或设计稿导出的 `.svg` 文件放到本目录中，前端会自动注册为 `svg:<文件名>`。

> 注意：数据库 `SysMenu.Icon` 字段最大长度为 64 个字符，请控制图标文件名/Symbol ID 不要过长。
