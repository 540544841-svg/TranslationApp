#requires -Version 5.1
<#
.SYNOPSIS
    给 Windows 安装俄语（西里尔）OCR 识别包，让「译印」能正确识别俄语截图。

.DESCRIPTION
    背景（2026-11-09 定位）：Windows OCR 是按语言包分识别器的。系统只装了
    en-US / ja / zh-Hans-CN 时，俄语会被 en-US 引擎读成形近拉丁字母的乱码
    （г→r、р→p、о→0、т→T），翻译结果就是原样乱码。装好俄语识别包后，
    译印的 auto 多跑择优会自动把 ru-RU 纳入候选，识别文本判为俄语并按 ru→目标语言翻译。

    需要管理员权限（DISM 能力安装）。请用下面的方式启动（会弹 UAC）：

        Start-Process powershell -Verb RunAs -ArgumentList `
            '-NoProfile','-ExecutionPolicy','Bypass','-File',"<仓库>\build\install-ocr-ru.ps1"

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File build\install-ocr-ru.ps1
#>
[CmdletBinding()]
param(
    [string]$LanguageTag = 'ru-RU'
)

$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw '需要管理员权限：请用 Start-Process powershell -Verb RunAs 启动本脚本（详见脚本头部注释）。'
}

function Get-OcrLanguageTags {
    [Windows.Media.Ocr.OcrEngine, Windows.Foundation, ContentType = WindowsRuntime] | Out-Null
    @([Windows.Media.Ocr.OcrEngine]::AvailableRecognizerLanguages | ForEach-Object { $_.LanguageTag })
}

$before = Get-OcrLanguageTags
$beforeText = if ($before.Count -eq 0) { '（无）' } else { $before -join '、' }
Write-Host ("当前 OCR 识别语言：{0}" -f $beforeText)

$capability = Get-WindowsCapability -Online -Name "Language.OCR*$LanguageTag*" -ErrorAction SilentlyContinue |
    Select-Object -First 1
if (-not $capability) {
    throw "系统能力目录里没有 $LanguageTag 的 OCR 语言包（该能力需要联网的 Windows Update 源）。"
}

Write-Host ("目标能力：{0}（当前状态：{1}）" -f $capability.Name, $capability.State)
if ($capability.State -ne 'Installed') {
    Write-Host '正在安装，走 Windows Update，可能需要几分钟……' -ForegroundColor Yellow
    $result = Add-WindowsCapability -Online -Name $capability.Name
    Write-Host ("安装完成，RestartNeeded={0}" -f $result.RestartNeeded)
    if ($result.RestartNeeded) {
        Write-Warning '需要重启 Windows 后才能生效。'
    }
}

$after = Get-OcrLanguageTags
Write-Host ("安装后 OCR 识别语言：{0}" -f ($after -join '、'))
if ($after -contains $LanguageTag) {
    Write-Host "成功：$LanguageTag 识别包已可用，重启译印后俄语截图即可正确识别。" -ForegroundColor Green
}
else {
    Write-Warning "仍未检测到 $LanguageTag：请重启 Windows 后再运行本脚本复核。"
}
