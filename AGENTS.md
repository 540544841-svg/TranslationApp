# AGENTS.md — 译印 INKSEAL 项目规则

> 通用行为准则（中文作答、每次任务结束给下一步建议等）见 `~/.codex/AGENTS.md`；
> 这里只放**本项目特有的硬性规则**。

## 1. 发布前必须先清掉正在运行的实例

发 `publish\TranslationApp.exe` 之前，**先把正在跑的译印实例停掉**，再打包。

原因（两条都是踩过的坑）：

- 正在运行的实例会锁住 `publish\TranslationApp.exe`，新包根本写不进去，只能改名绕开，
  于是 `publish\` 里、`out\` 里堆一堆 `running-old-*.exe`。
- 更要命的是单实例守卫（互斥体 `Local\TranslationApp.SingleInstance`）：用户双击新 exe 时
  只会把**旧窗口**唤到前台——看起来“更新了”，实际看到的还是老界面，然后反复被质疑没重新打包。

做法：

- 发布**一律走 `build\publish.ps1`**，它开头就会 `Stop-Process -Name TranslationApp -Force`
  并等文件句柄释放；不要手工 `dotnet publish -o publish` 绕过这一步。
- 发布完成后把实例起回来（或明确告诉用户去启动），别让用户面对一个凭空消失的托盘图标。
- 若确实需要在实例运行期间出临时包做比对，输出到临时目录（如 `out\publish-staging`），
  不要覆盖 `publish\`。

## 2. 安装包不能只靠手跑

`publish\TranslationApp.exe`（主程序）与 `publish\setup\译印-Setup-<版本>.exe`（安装包）是**两条**产物：

- 主程序：`build\publish.ps1`；
- 安装包：`build\make-setup.ps1`（它内部会先跑一遍 `publish.ps1`，再把主程序当载荷嵌进安装器）。

踩过的坑：只跑了 `publish.ps1` 就发版，`publish\setup\` 里还是上一版的安装包；而发版脚本对安装包是
「有就用、没有就跳过」，于是整版发出去毫无提示，用户装到的还是旧版本。

做法：

- 发版一律走 `build\publish-release.ps1`，它**默认先重建安装包**（`-SkipSetup` 才跳过），
  并在版本对不上时直接报错停下；
- 只更新主程序交付（不进安装包）时，跑完 `build\publish.ps1` 要明确告诉用户
  「安装包没有重出」，或者顺手跑 `build\make-setup.ps1`。

<!-- mem:brief:start -->
> 本节由 `mem` 自动维护，勿手改。

当前项目：TranslationApp（in_progress）
下一步：1) 在 github.com 可达的网络下用 latest.json 真下载校验；2) 启动 publish 实例做一次手动冒烟（俄语截图、开代理时 Bing）；3) 若长期只能走 SSH，考虑把 origin fetch 改为 SSH 以免反复 21s 超时
最近：
- 2026-12-13 Ponytail 全量审查修复 28 项并发布 v0.3.6
- 2026-12-13 Ponytail 全量审查并修复：Core 7 处（ClipboardMonitor 关闭竞态、本地 API 常数时间 …
- 2026-11-15 v0.3.6 Bing 锁死直连：工厂新增 CreateDirect（UseProxy=false），HttpClien…
自动存档：1 条，最近 12-13 06:00（未整理）
代码图谱：2 个项目（看书软件/自动选品，缓存 0 天）｜找模块 mem code <词>
<!-- mem:brief:end -->

<!-- mem:testgate:start -->
## 交付门禁（mem init 自动生成）

- 任何代码改动在声称「已完成」前，必须实际运行标准测试命令并把输出贴进答复：`dotnet test`
- 测试不存在或未通过时，如实标注「未验证」，不得声称完成
<!-- mem:testgate:end -->
