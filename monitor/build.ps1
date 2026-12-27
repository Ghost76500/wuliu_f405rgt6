param(
    [switch]$RunSelfTest,
    [string]$RenderPreview = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$out = Join-Path $root "WuliuMonitor.exe"
$manifest = Join-Path $src "app.manifest"
$icon = Join-Path $src "app.ico"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) {
    throw "未找到 .NET Framework 4.x 编译器：$csc"
}

$sources = @(Get-ChildItem -LiteralPath $src -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName })
$arguments = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/codepage:65001",
    "/warn:4",
    "/win32manifest:$manifest",
    "/win32icon:$icon",
    "/out:$out",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll"
) + $sources

& $csc $arguments
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码 $LASTEXITCODE"
}

$item = Get-Item -LiteralPath $out
Write-Host ("已生成 {0} ({1:N0} bytes)" -f $item.FullName, $item.Length)

if ($RunSelfTest) {
    $report = Join-Path $env:TEMP "wuliu_monitor_selftest.txt"
    $process = Start-Process -FilePath $out -ArgumentList "--self-test=$report" -Wait -PassThru
    if (Test-Path -LiteralPath $report) {
        Get-Content -LiteralPath $report -Encoding UTF8
    }
    if ($process.ExitCode -ne 0) {
        throw "自检失败，退出码 $($process.ExitCode)"
    }
}

if (-not [string]::IsNullOrWhiteSpace($RenderPreview)) {
    $process = Start-Process -FilePath $out -ArgumentList "--render-preview=$RenderPreview" -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        throw "预览渲染失败，退出码 $($process.ExitCode)"
    }
    Write-Host "已生成界面预览：$RenderPreview"
}
