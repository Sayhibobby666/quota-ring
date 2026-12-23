#Requires -Version 5.1
<#
.SYNOPSIS
    为当前 Windows 用户安装、更新或修复 QuotaRing。无需管理员权限。
.EXAMPLE
    .\Install.ps1
.EXAMPLE
    .\scripts\Install.ps1 -PackageDirectory .\QuotaRing-Windows
#>
[CmdletBinding()]
param([string] $PackageDirectory = $PSScriptRoot)

$ErrorActionPreference = 'Stop'
$local = [Environment]::GetFolderPath('LocalApplicationData')
if ($local -match '[\\/]#!sandbox\.') {
    throw '检测到临时沙箱目录。请在获得本机授权的普通 Windows 用户环境中操作，或选择免安装版。无需管理员权限。'
}
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
if (!$local -or !$desktop -or ![IO.Directory]::Exists($desktop)) {
    throw '找不到当前用户的本地应用目录或桌面。请在自己的 Windows 账户下重试。'
}
$programs = Join-Path $local 'Programs'
$homeDir = Join-Path $programs 'QuotaRing'
$exe = Join-Path $homeDir 'QuotaRing.exe'
$link = Join-Path $desktop 'QuotaRing.lnk'
$receipt = Join-Path $homeDir 'QuotaRing.install.json'

function Assert-PlainPath([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        if ((Get-Item -LiteralPath $Path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "检测到链接或重定向，已停止以保护原文件。请检查 $Path"
        }
    }
}

function Get-ReleaseHash([string]$Pattern, [string]$FileName) {
    $lines = @($checksums | Where-Object { $_ -match $Pattern })
    if ($lines.Count -ne 1) { throw "发布包中缺少唯一的 $FileName 校验值。请从正式版本页面重新下载完整安装包。" }
    return $lines[0].Substring(0,64)
}

function Assert-FileHash([string]$Path, [string]$Hash) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf) -or
        (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) {
        throw "文件缺失或校验不通过，已停止。请核实来源并检查 $Path"
    }
}

function Get-QuotaRingProcess {
    Get-Process -Name QuotaRing -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
}

function Start-QuotaRing {
    if (Get-QuotaRingProcess) { return }
    $app = Start-Process -FilePath $exe -WorkingDirectory $homeDir -PassThru
    if ($app.WaitForExit(2500) -and !(Get-QuotaRingProcess)) {
        throw '小窗没有保持运行。请查看 Windows 提示，确认系统支持 .NET Framework 4.8。'
    }
}

function Stop-QuotaRing {
    if (!(Get-QuotaRingProcess)) { return }
    $request = Start-Process -FilePath $exe -ArgumentList '--quit' -WorkingDirectory $homeDir -WindowStyle Hidden -PassThru
    if (!$request.WaitForExit(12000) -or $request.ExitCode -ne 0) {
        throw '请右键单击 QuotaRing，选择“退出小窗”，然后重新安装。'
    }
    for ($i = 0; $i -lt 30; $i++) {
        if (!(Get-QuotaRingProcess)) { return }
        Start-Sleep -Milliseconds 100
    }
    throw 'QuotaRing 仍在运行，请退出后重新安装。'
}

# The release archive may put both scripts at its root or in scripts/.
$package = (Get-Item -LiteralPath $PackageDirectory).FullName
if (!$PSBoundParameters.ContainsKey('PackageDirectory') -and
    (Split-Path -Path $package -Leaf) -eq 'scripts' -and
    !(Test-Path -LiteralPath (Join-Path $package 'QuotaRing.exe'))) {
    $package = Split-Path -LiteralPath $package
}
$sumFile = Join-Path $package 'SHA256SUMS.txt'
if (!(Test-Path -LiteralPath $sumFile -PathType Leaf)) {
    throw '找不到 SHA256SUMS.txt。请先完整解压 Windows 发布包，或按编译指南生成发布包。'
}
$checksums = Get-Content -LiteralPath $sumFile -Encoding UTF8
$expected = [ordered]@{
    'QuotaRing.exe' = Get-ReleaseHash '^[0-9a-f]{64}  QuotaRing\.exe$' 'QuotaRing.exe'
    'Uninstall.ps1' = Get-ReleaseHash '^[0-9a-f]{64}  (scripts[/\\])?Uninstall\.ps1$' 'Uninstall.ps1'
}
$inputs = @{
    'QuotaRing.exe' = Join-Path $package 'QuotaRing.exe'
    'Uninstall.ps1' = Join-Path $package 'Uninstall.ps1'
}
if (!(Test-Path -LiteralPath $inputs['Uninstall.ps1'])) {
    $inputs['Uninstall.ps1'] = Join-Path $package 'scripts\Uninstall.ps1'
}
if (!(Test-Path -LiteralPath $inputs['Uninstall.ps1'])) {
    $inputs['Uninstall.ps1'] = Join-Path $PSScriptRoot 'Uninstall.ps1'
}
foreach ($name in $expected.Keys) { Assert-FileHash $inputs[$name] $expected[$name] }
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($inputs['QuotaRing.exe']).ProductName -cne 'QuotaRing') {
    throw '安装包的产品信息不符合 QuotaRing，请重新下载。'
}

$gate = [Threading.Mutex]::new($false, 'Local\QuotaRing.WindowsSetup.v1')
$locked = $false
try {
    try { $locked = $gate.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw '另一个 QuotaRing 安装或卸载任务正在运行，请稍后再试。' }

    foreach ($path in @($programs, $homeDir, $receipt, $exe, (Join-Path $homeDir 'Uninstall.ps1'))) {
        Assert-PlainPath $path
    }
    $update = $false
    if (Test-Path -LiteralPath $receipt -PathType Leaf) {
        $installed = Get-Content -LiteralPath $receipt -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($installed.Product -cne 'QuotaRing' -or $installed.Layout -ne 1) {
            throw "无法确认安装记录，原目录已保留。请检查 $homeDir"
        }
        foreach ($name in $expected.Keys) {
            $path = Join-Path $homeDir $name
            if (Test-Path -LiteralPath $path) {
                Assert-FileHash $path $installed.Hashes.$name
                if ($expected[$name] -ne $installed.Hashes.$name) { $update = $true }
            } else { $update = $true }
        }
        if ([IO.File]::Exists($exe) -and [Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductName -cne 'QuotaRing') {
            throw '未能验证旧程序身份，已停止安装。'
        }
    } else {
        if ((Test-Path -LiteralPath $homeDir) -and (Get-ChildItem -LiteralPath $homeDir -Force | Select-Object -First 1)) {
            throw "同名目录已有其他文件。请先备份并移走原目录，再安装。原目录为 $homeDir"
        }
        $update = $true
    }

    $shell = New-Object -ComObject WScript.Shell
    $newLink = !(Test-Path -LiteralPath $link)
    if (!$newLink) {
        # WSH can resolve a redirected Windows user folder to its physical path.
        $probe = $shell.CreateShortcut($link)
        $prior = $probe.TargetPath
        $probe.TargetPath = $exe
        if ($prior -notin @($exe, $probe.TargetPath)) {
            throw '桌面的 QuotaRing 快捷方式已指向其他程序，请先给原快捷方式改名。'
        }
    }

    # Retain the previous files until the new process has started.
    $changed = @()
    $launchedBefore = $false
    $createdLink = $false
    $problem = $null
    $stage = $null
    try {
        if ($update) {
            [void][IO.Directory]::CreateDirectory($homeDir)
            $stage = Join-Path $homeDir ([Guid]::NewGuid().ToString('N'))
            [void][IO.Directory]::CreateDirectory($stage)
            foreach ($name in $expected.Keys) {
                $staged = Join-Path $stage $name
                [IO.File]::Copy($inputs[$name], $staged)
                Assert-FileHash $staged $expected[$name]
            }
            $record = [ordered]@{ Product = 'QuotaRing'; Layout = 1; Hashes = $expected } | ConvertTo-Json
            [IO.File]::WriteAllText((Join-Path $stage 'QuotaRing.install.json'), $record)

            $launchedBefore = [bool](Get-QuotaRingProcess)
            if ($launchedBefore) { Stop-QuotaRing }
            foreach ($name in @('QuotaRing.exe', 'Uninstall.ps1', 'QuotaRing.install.json')) {
                $target = Join-Path $homeDir $name
                $staged = Join-Path $stage $name
                if ([IO.File]::Exists($target)) {
                    [IO.File]::Replace($staged, $target, "$staged.bak")
                } else {
                    [IO.File]::Move($staged, $target)
                }
                $changed += $name
            }
        }

        if ($newLink) {
            $shortcut = $shell.CreateShortcut($link)
            $shortcut.TargetPath = $exe
            $shortcut.WorkingDirectory = $homeDir
            $shortcut.IconLocation = "$exe,0"
            $shortcut.Description = 'QuotaRing · 查看周剩余额度及本机 Token 用量'
            $shortcut.Save()
            $createdLink = $true
            if ($shell.CreateShortcut($link).TargetPath -notin @($exe, $shortcut.TargetPath)) { throw '桌面快捷方式验证失败。' }
        }
        Start-QuotaRing
    } catch {
        $problem = $_
        if ($createdLink -and $shell.CreateShortcut($link).TargetPath -in @($exe, $shortcut.TargetPath)) {
            Remove-Item -LiteralPath $link
        }
        foreach ($name in $changed) {
            $target = Join-Path $homeDir $name
            $old = Join-Path $stage "$name.bak"
            if ([IO.File]::Exists($old)) {
                [IO.File]::Replace($old, $target, (Join-Path $stage $name))
            } else {
                Remove-Item -LiteralPath $target
            }
        }
        if ($launchedBefore -and !(Get-QuotaRingProcess)) { Start-QuotaRing }
    }
    if ($stage) {
        foreach ($name in @('QuotaRing.exe', 'Uninstall.ps1', 'QuotaRing.install.json')) {
            foreach ($file in @($name, "$name.bak")) {
                $temporary = Join-Path $stage $file
                if ([IO.File]::Exists($temporary)) { Remove-Item -LiteralPath $temporary }
            }
        }
        if ([IO.Directory]::Exists($stage)) { [IO.Directory]::Delete($stage, $false) }
    }
    if ($problem) { throw $problem }
    Write-Host 'QuotaRing 已启动。单击圆环查看详情，右键打开设置或退出。'
    Write-Host "如需再次打开，请双击桌面快捷方式。安装目录为 $homeDir"
} finally {
    if ($locked) { $gate.ReleaseMutex() }
    $gate.Dispose()
}
