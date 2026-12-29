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
$iconPath = Join-Path $PSScriptRoot "assets\app_icon.ico"
$cfgLower = $Configuration.ToLowerInvariant()
$cliOutDir = Join-Path $PSScriptRoot ("bin\" + $cfgLower)
$appOutDir = Join-Path $root ("build\" + $cfgLower)
New-Item -ItemType Directory -Force -Path $cliOutDir | Out-Null
New-Item -ItemType Directory -Force -Path $appOutDir | Out-Null

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$commonRefs = @(
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Xaml.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll"
)
$cfgFlags = if ($Configuration -eq "Debug") {
    @("/debug+", "/optimize-", "/define:DEBUG")
} else {
    @("/debug-", "/optimize+", "/define:RELEASE")
}
$guiFlags = @("/nologo", "/target:winexe", "/platform:anycpu") + $commonRefs + $cfgFlags
if (Test-Path $iconPath) {
    $guiFlags += "/win32icon:$iconPath"
}

$sharedCore = @(
    (Join-Path $srcDir "DatBuilder.cs"),
    (Join-Path $srcDir "DatReader.cs"),
    (Join-Path $srcDir "Ft2Builder.cs"),
    (Join-Path $srcDir "TextPatcher.cs"),
    (Join-Path $srcDir "PatchService.cs")
)
$guiHelpers = @(
    (Join-Path $srcDir "ThemeHelper.cs")
)

# 1. CLI tool (lmsh-patcher.exe)
$cliOut = Join-Path $cliOutDir "lmsh-patcher.exe"
Write-Host "[Build] Compiling CLI lmsh-patcher.exe ($Configuration) -> $cliOut"
& $csc /nologo /target:exe /platform:anycpu "/out:$cliOut" @commonRefs @cfgFlags @sharedCore (Join-Path $srcDir "Program.cs")
if ($LASTEXITCODE -ne 0) { throw "lmsh-patcher.exe compilation failed ($LASTEXITCODE)" }

# 2. GUI Korean Patcher (LMSH_Korean_Patcher.exe)
$patcherOut = Join-Path $appOutDir "LMSH_Korean_Patcher.exe"
Write-Host "[Build] Compiling GUI LMSH_Korean_Patcher.exe ($Configuration v1.0.0.0) -> $patcherOut"
& $csc @guiFlags "/out:$patcherOut" @sharedCore @guiHelpers (Join-Path $srcDir "PatcherApp.cs")
if ($LASTEXITCODE -ne 0) { throw "LMSH_Korean_Patcher.exe compilation failed ($LASTEXITCODE)" }

# 3. GUI Translation Editor (LMSH_Translation_Editor.exe)
$editorOut = Join-Path $appOutDir "LMSH_Translation_Editor.exe"
Write-Host "[Build] Compiling GUI LMSH_Translation_Editor.exe ($Configuration v1.0.0.0) -> $editorOut"
& $csc @guiFlags "/out:$editorOut" @sharedCore @guiHelpers (Join-Path $srcDir "EditorApp.cs")
if ($LASTEXITCODE -ne 0) { throw "LMSH_Translation_Editor.exe compilation failed ($LASTEXITCODE)" }

Write-Host "[Build] All tools compiled cleanly ($Configuration)!"
