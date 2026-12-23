#Requires -Version 5.1
<#
.SYNOPSIS
    退出并卸载当前用户安装的 QuotaRing，保留窗口偏好和所有 Codex 数据。
.EXAMPLE
    .\Uninstall.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$local = [Environment]::GetFolderPath('LocalApplicationData')
if ($local -match '[\\/]#!sandbox\.') {
    throw '检测到临时沙箱目录。请在获得本机授权的普通 Windows 用户环境中操作，或选择免安装版。无需管理员权限。'
}
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
if (!$local -or !$desktop) { throw '找不到当前用户的本地应用目录或桌面。请在自己的 Windows 账户下重试。' }
$programs = Join-Path $local 'Programs'
$homeDir = Join-Path $programs 'QuotaRing'
$exe = Join-Path $homeDir 'QuotaRing.exe'
$link = Join-Path $desktop 'QuotaRing.lnk'
$receipt = Join-Path $homeDir 'QuotaRing.install.json'
$uninstaller = Join-Path $homeDir 'Uninstall.ps1'

function Get-QuotaRingProcess {
    Get-Process -Name QuotaRing -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
}

function Remove-QuotaRingStartup {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Run', $true)
    if (!$key) { return }
    try {
        $value = $key.GetValue('QuotaRing', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($value -is [string] -and ($value -eq ('"' + $exe + '"') -or $value -eq $exe)) {
            $key.DeleteValue('QuotaRing', $false)
        }
    } finally { $key.Dispose() }
}

$gate = [Threading.Mutex]::new($false, 'Local\QuotaRing.WindowsSetup.v1')
$locked = $false
try {
    try { $locked = $gate.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw '另一个 QuotaRing 安装或卸载任务正在运行，请稍后再试。' }

    foreach ($path in @($programs, $homeDir, $receipt, $exe, $uninstaller)) {
        if ((Test-Path -LiteralPath $path) -and
            ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "检测到链接或重定向，已停止以保护原文件。请检查 $path"
        }
    }
    if (!(Test-Path -LiteralPath $receipt -PathType Leaf)) {
        if ((Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $uninstaller)) {
            throw "缺少安装记录，已保留原文件。请检查 $homeDir"
        }
        Write-Host '当前用户没有通过安装脚本安装 QuotaRing。便携版只需退出后移走下载的程序文件。'
        return
    }

    # A receipt supplies hashes only. It cannot tell the uninstaller which paths to remove.
    $installed = Get-Content -LiteralPath $receipt -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($installed.Product -cne 'QuotaRing' -or $installed.Layout -ne 1) {
        throw "无法确认安装记录，已保留原文件。请检查 $homeDir"
    }
    foreach ($name in @('QuotaRing.exe', 'Uninstall.ps1')) {
        $path = Join-Path $homeDir $name
        if (!(Test-Path -LiteralPath $path)) { continue }
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $installed.Hashes.$name) {
            throw "文件与安装记录不一致，已保留原文件。请检查 $path"
        }
    }
    if ([IO.File]::Exists($exe) -and [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductName -cne 'QuotaRing') {
        throw '未能验证程序身份，已停止卸载。'
    }
    if (Get-QuotaRingProcess) {
        $request = Start-Process -FilePath $exe -ArgumentList '--quit' -WorkingDirectory $homeDir -WindowStyle Hidden -PassThru
        if (!$request.WaitForExit(12000) -or $request.ExitCode -ne 0) {
            throw '请右键单击 QuotaRing，选择“退出小窗”，然后再次卸载。'
        }
        for ($i = 0; $i -lt 30; $i++) {
            if (!(Get-QuotaRingProcess)) { break }
            Start-Sleep -Milliseconds 100
        }
        if (Get-QuotaRingProcess) { throw 'QuotaRing 仍在运行，请退出后再次卸载。' }
    }
    Remove-QuotaRingStartup
    if (Test-Path -LiteralPath $link -PathType Leaf) {
        $shell = New-Object -ComObject WScript.Shell
        $probe = $shell.CreateShortcut($link)
        $prior = $probe.TargetPath
        $probe.TargetPath = $exe
        if ($prior -in @($exe, $probe.TargetPath)) { Remove-Item -LiteralPath $link }
    }

    foreach ($path in @($exe, $uninstaller, $receipt)) {
        if ([IO.File]::Exists($path)) { Remove-Item -LiteralPath $path }
    }
    if (!(Get-ChildItem -LiteralPath $homeDir -Force | Select-Object -First 1)) {
        try { [IO.Directory]::Delete($homeDir, $false) }
        catch { Write-Warning "程序文件已删除，空目录仍在使用。可以稍后移除 $homeDir" }
    } else {
        Write-Host "安装目录中的其他文件已保留。目录为 $homeDir"
    }
    Write-Host '已卸载 QuotaRing。已保留窗口位置偏好和所有 Codex 数据。'
} finally {
    if ($locked) { $gate.ReleaseMutex() }
    $gate.Dispose()
}
