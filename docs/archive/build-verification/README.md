# 归档：失效的构建/验证脚本

这里的脚本是早期批次的临时验证工具，已被 `build/` 下的正式链路取代：

- `build/publish.ps1`：主程序构建与单文件门禁
- `build/make-setup.ps1`：安装包构建
- `build/publish-release.ps1`：发版（含干净工作区、版本一致性闸门）

| 文件 | 原批次 | 现状 |
|---|---|---|
| `verify-batch2.ps1` | 批 2 静态验证 | 对应断言已并入 `TranslationApp.Tests` |
| `verify-batch2-runtime.ps1` | 批 2 运行时验证 | 同上，运行时冒烟由 CI 的 publish-smoke 承担 |
| `verify-anchor-animation.ps1` | 锚点动画演示 | 界面动效验收改走 `ui-diff anim` |

保留只为追溯历史实现，不再随构建执行。
