param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$root = Split-Path -Parent $PSScriptRoot
$srcDir = Join-Path $PSScriptRoot "src"
$outDir = Join-Path $PSScriptRoot ("bin\" + $Configuration.ToLowerInvariant())
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$outExe = Join-Path $outDir "lmsh-patcher.exe"
$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$flags = @(
    "/nologo", "/target:exe", "/platform:anycpu", "/out:$outExe",
    "/r:System.Drawing.dll",
    "/r:System.Xaml.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll"
)
if ($Configuration -eq "Debug") {
    $flags += @("/debug+", "/optimize-", "/define:DEBUG")
} else {
    $flags += @("/debug-", "/optimize+", "/define:RELEASE")
}

Write-Host "[Build] Compiling lmsh-patcher ($Configuration) -> $outExe"
& $csc @flags @sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}
Write-Host "[Build] Success ($Configuration): $outExe"
