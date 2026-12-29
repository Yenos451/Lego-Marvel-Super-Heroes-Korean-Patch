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
$dataDir = Join-Path $root "data"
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

# Build embedded resource flags for true single-EXE distribution:
# - Own XAPOFX1_5.dll (MPL-2.0)
# - 2-column Korean TSVs, credits titles, glossary (CC BY-NC-SA 4.0)
# - Noto Sans KR Black TTF + SIL OFL 1.1 license text + CC BY-NC-SA 4.0 + MPL-2.0 LICENSE
$resFlags = @()
$proxyDll = Join-Path $appOutDir "XAPOFX1_5.dll"
if (-not (Test-Path $proxyDll)) {
    throw "Proxy DLL not found at $proxyDll. Build loader\build_loader.ps1 -Configuration $Configuration first!"
}
$resFlags += "/resource:$proxyDll,LMSH.XAPOFX1_5.dll"

$fontTtf = Join-Path $PSScriptRoot "assets\fonts\NotoSansKR-Black.ttf"
if (-not (Test-Path $fontTtf)) {
    throw "Bundled font not found at $fontTtf"
}
$resFlags += "/resource:$fontTtf,LMSH.NotoSansKR-Black.ttf"

$oflTxt = Join-Path $root "licenses\OFL-NotoSansKR.txt"
if (-not (Test-Path $oflTxt)) {
    throw "Font OFL license not found at $oflTxt"
}
$resFlags += "/resource:$oflTxt,LMSH.OFL-NotoSansKR.txt"

$ccTxt = Join-Path $root "licenses\CC-BY-NC-SA-4.0.txt"
if (-not (Test-Path $ccTxt)) {
    throw "Translation CC license not found at $ccTxt"
}
$resFlags += "/resource:$ccTxt,LMSH.CC-BY-NC-SA-4.0.txt"

$appLicense = Join-Path $root "LICENSE"
if (Test-Path $appLicense) {
    $resFlags += "/resource:$appLicense,LMSH.LICENSE.txt"
}

$tsvDir = Join-Path $dataDir "translations"
foreach ($f in (Get-ChildItem -Path $tsvDir -Filter "*.tsv" | Sort-Object Name)) {
    $resFlags += "/resource:$($f.FullName),LMSH.tsv.$($f.Name)"
}
$creditsTsv = Join-Path $dataDir "credits_titles.tsv"
if (Test-Path $creditsTsv) {
    $resFlags += "/resource:$creditsTsv,LMSH.credits_titles.tsv"
}
$glossaryMd = Join-Path $dataDir "glossary.md"
if (Test-Path $glossaryMd) {
    $resFlags += "/resource:$glossaryMd,LMSH.glossary.md"
}

$guiFlags = @("/nologo", "/target:winexe", "/platform:anycpu") + $commonRefs + $cfgFlags + $resFlags
if (Test-Path $iconPath) {
    $guiFlags += "/win32icon:$iconPath"
}

$sharedCore = @(
    (Join-Path $srcDir "DatBuilder.cs"),
    (Join-Path $srcDir "DatReader.cs"),
    (Join-Path $srcDir "EmbeddedAssets.cs"),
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

# 2. Standalone Single-EXE GUI Korean Patcher (LMSH_Korean_Patcher.exe)
$patcherOut = Join-Path $appOutDir "LMSH_Korean_Patcher.exe"
Write-Host "[Build] Compiling Single-EXE LMSH_Korean_Patcher.exe ($Configuration v1.0.0.0) -> $patcherOut"
& $csc @guiFlags "/out:$patcherOut" @sharedCore @guiHelpers (Join-Path $srcDir "PatcherApp.cs")
if ($LASTEXITCODE -ne 0) { throw "LMSH_Korean_Patcher.exe compilation failed ($LASTEXITCODE)" }

# 3. Standalone Single-EXE GUI Translation Editor (LMSH_Translation_Editor.exe)
$editorOut = Join-Path $appOutDir "LMSH_Translation_Editor.exe"
Write-Host "[Build] Compiling Single-EXE LMSH_Translation_Editor.exe ($Configuration v1.0.0.0) -> $editorOut"
& $csc @guiFlags "/out:$editorOut" @sharedCore @guiHelpers (Join-Path $srcDir "EditorApp.cs")
if ($LASTEXITCODE -ne 0) { throw "LMSH_Translation_Editor.exe compilation failed ($LASTEXITCODE)" }

Write-Host "[Build] All tools compiled cleanly ($Configuration)!"
