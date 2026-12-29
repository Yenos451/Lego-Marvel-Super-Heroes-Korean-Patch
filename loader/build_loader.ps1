param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"

# Locate Visual Studio 32-bit (x86) developer environment
$vsRoots = @(
    "C:\Program Files\Microsoft Visual Studio",
    "C:\Program Files (x86)\Microsoft Visual Studio"
)
$vcvars = $null
foreach ($r in $vsRoots) {
    if (Test-Path $r) {
        $found = Get-ChildItem -Path $r -Filter "vcvarsamd64_x86.bat" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($found) { $vcvars = $found.FullName; break }
        $found = Get-ChildItem -Path $r -Filter "vcvars32.bat" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($found) { $vcvars = $found.FullName; break }
    }
}
if (-not $vcvars) {
    throw "Visual Studio x86 vcvars bat not found!"
}

$root = Split-Path -Parent $PSScriptRoot
$srcCpp = Join-Path $PSScriptRoot "src\xapofx_proxy.cpp"
$srcDef = Join-Path $PSScriptRoot "src\xapofx1_5.def"
$outDir = Join-Path $root ("build\" + $Configuration.ToLowerInvariant())
$objDir = Join-Path $PSScriptRoot ("obj\" + $Configuration.ToLowerInvariant())
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path $objDir | Out-Null

$outDll = Join-Path $outDir "XAPOFX1_5.dll"

if ($Configuration -eq "Debug") {
    $clFlags = "/nologo /W4 /MTd /Od /Zi /D_DEBUG /LD"
    $linkFlags = "/DEBUG"
} else {
    $clFlags = "/nologo /W4 /MT /O2 /DNDEBUG /LD"
    $linkFlags = "/OPT:REF /OPT:ICF"
}

$cmd = "`"$vcvars`" >nul && cl.exe $clFlags /Fo`"$objDir\\`" /Fd`"$objDir\\`" `"$srcCpp`" /Fe`"$outDll`" /link $linkFlags /DEF:`"$srcDef`" kernel32.lib"
Write-Host "[Build] Compiling 32-bit XAPOFX1_5.dll ($Configuration) -> $outDll"
cmd.exe /c $cmd
if ($LASTEXITCODE -ne 0) {
    throw "XAPOFX1_5.dll compilation failed with exit code $LASTEXITCODE"
}
Write-Host "[Build] Success ($Configuration): $outDll"
