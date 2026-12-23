#Requires -Version 5.1
[CmdletBinding()]
param([switch] $Test, [switch] $Screenshots, [switch] $Package)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
Push-Location -LiteralPath $root
try {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (!(Test-Path -LiteralPath "$fx\csc.exe")) { $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $compiler = Join-Path $fx 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 on Windows first.' }
    $out = Join-Path $root 'build'
    [void][IO.Directory]::CreateDirectory($out)
    $refs = @('/nologo','/optimize+','/codepage:65001','/r:System.Web.Extensions.dll','/r:System.Xaml.dll',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$fx\WPF\WindowsBase.dll",
        "/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll")
    $sources = @('src\AssemblyInfo.cs','src\App.cs','src\Face.cs','src\Meter.cs','src\LiveQuota.cs')
    function Invoke-Compiler([string[]]$Options) {
        & $compiler @refs @Options
        if ($LASTEXITCODE -ne 0) { throw "C# compilation failed with status $LASTEXITCODE" }
    }
    function Invoke-Tool([string]$File, [string]$Argument) {
        & $File $Argument
        if ($LASTEXITCODE -ne 0) { throw "$File returned $LASTEXITCODE" }
    }
    Invoke-Compiler @('/out:build\Artwork.exe','tools\Artwork.cs')
    Invoke-Tool "$out\Artwork.exe" $out
    $refs += @('/resource:build\quotaring.png,quotaring.png','/resource:LICENSE,LICENSE')
    Invoke-Compiler (@('/t:winexe','/win32icon:build\quotaring.ico','/out:build\QuotaRing.exe') + $sources)
    if ($Test) {
        foreach ($name in @('UsageChecks','DialChecks','WidgetChecks')) {
            Invoke-Compiler (@("/main:$name","/out:build\$name.exe","tests\$name.cs") + $sources)
            Invoke-Tool "$out\$name.exe" $out
        }
    }
    if ($Screenshots) {
        Invoke-Compiler (@('/main:Showcase','/out:build\Showcase.exe','tools\Showcase.cs') + $sources)
        Invoke-Tool "$out\Showcase.exe" (Join-Path $root 'docs')
    }
    if ($Package) {
        $dist = Join-Path $root 'dist'
        $stage = Join-Path $out ('package-' + [Guid]::NewGuid().ToString('N'))
        [void][IO.Directory]::CreateDirectory($dist)
        [void][IO.Directory]::CreateDirectory($stage)
        $files = @('build\QuotaRing.exe','scripts\Install.ps1','scripts\Uninstall.ps1','LICENSE','START-HERE.txt')
        $sums = foreach ($file in $files) {
            Copy-Item -LiteralPath $file -Destination $stage
            $name = Split-Path $file -Leaf
            $hash = (Get-FileHash -LiteralPath (Join-Path $stage $name) -Algorithm SHA256).Hash
            "$hash  $name"
        }
        $sums | Set-Content -LiteralPath "$stage\SHA256SUMS.txt" -Encoding ASCII
        Copy-Item -LiteralPath "$stage\QuotaRing.exe" -Destination $dist -Force
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = 'QuotaRing-Windows.zip'
        $zip = Join-Path $out (([Guid]::NewGuid().ToString('N')) + '.zip')
        [IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip)
        Copy-Item -LiteralPath $zip -Destination "$dist\$archive" -Force
        @('QuotaRing.exe',$archive) | ForEach-Object {
            $hash = (Get-FileHash -LiteralPath (Join-Path $dist $_) -Algorithm SHA256).Hash
            "$hash  $_"
        } | Set-Content -LiteralPath "$dist\SHA256SUMS.txt" -Encoding ASCII
        Write-Host 'Release files are ready in dist\.'
    }
    Write-Host 'Build complete. Run build\QuotaRing.exe on Windows.'
} finally { Pop-Location }
