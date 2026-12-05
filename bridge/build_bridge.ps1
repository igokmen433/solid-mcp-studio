param(
    [string]$SolidWorksDir = ""
)

$ErrorActionPreference = "Stop"

$BridgeDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$BinDir = Join-Path $BridgeDir "bin"
New-Item -ItemType Directory -Force -Path $BinDir | Out-Null

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "64-bit .NET Framework csc.exe not found at $Csc"
}

$RedistCandidates = New-Object System.Collections.Generic.List[string]

if (-not [string]::IsNullOrWhiteSpace($SolidWorksDir)) {
    $RedistCandidates.Add((Join-Path $SolidWorksDir "api\redist"))
    $RedistCandidates.Add($SolidWorksDir)
}

if (-not [string]::IsNullOrWhiteSpace($env:SOLIDWORKS_DIR)) {
    $RedistCandidates.Add((Join-Path $env:SOLIDWORKS_DIR "api\redist"))
    $RedistCandidates.Add($env:SOLIDWORKS_DIR)
}

# Auto-detect SolidWorks installation from COM LocalServer32 registry entry
try {
    $clsidKey = Get-ItemProperty -Path "Registry::HKEY_CLASSES_ROOT\SldWorks.Application\CLSID" -ErrorAction SilentlyContinue
    if ($clsidKey -and $clsidKey.'(default)') {
        $clsid = $clsidKey.'(default)'
        $srvKey = Get-ItemProperty -Path "Registry::HKEY_CLASSES_ROOT\CLSID\$clsid\LocalServer32" -ErrorAction SilentlyContinue
        if ($srvKey -and $srvKey.'(default)') {
            $exePath = $srvKey.'(default)'.Trim('"') -replace '\s+/.*$', ''
            if (Test-Path $exePath) {
                $regSwDir = Split-Path -Parent $exePath
                $RedistCandidates.Add((Join-Path $regSwDir "api\redist"))
                $RedistCandidates.Add($regSwDir)
            }
        }
    }
} catch { }

# Default standard install locations
$RedistCandidates.Add("C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist")
$RedistCandidates.Add("C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS")

$SldWorksDll = $null
$SwConstDll = $null
foreach ($dir in $RedistCandidates) {
    if ([string]::IsNullOrWhiteSpace($dir)) { continue }
    $sw = Join-Path $dir "SolidWorks.Interop.sldworks.dll"
    $sc = Join-Path $dir "SolidWorks.Interop.swconst.dll"
    if ((Test-Path $sw) -and (Test-Path $sc)) {
        $SldWorksDll = $sw
        $SwConstDll = $sc
        break
    }
}

if (-not $SldWorksDll) {
    throw "Could not locate SolidWorks.Interop.sldworks.dll and SolidWorks.Interop.swconst.dll. Pass -SolidWorksDir 'D:\path\to\SOLIDWORKS' or set SOLIDWORKS_DIR env var."
}

# Stop any running sw_bridge.exe so csc.exe can overwrite it cleanly
Get-Process -Name "sw_bridge" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

# Copy redistributable interop assemblies read-only into bridge\bin if not already present
$DestSw = Join-Path $BinDir "SolidWorks.Interop.sldworks.dll"
$DestSc = Join-Path $BinDir "SolidWorks.Interop.swconst.dll"
if (-not (Test-Path $DestSw)) { Copy-Item -Path $SldWorksDll -Destination $DestSw -Force }
if (-not (Test-Path $DestSc)) { Copy-Item -Path $SwConstDll -Destination $DestSc -Force }

$OutExe = Join-Path $BinDir "sw_bridge.exe"
$Sources = Get-ChildItem -Path $BridgeDir -Filter "*.cs" | Select-Object -ExpandProperty FullName

$ArgsList = @(
    "/nologo",
    "/target:exe",
    "/platform:x64",
    "/optimize+",
    "/out:$OutExe",
    "/reference:$SldWorksDll",
    "/reference:$SwConstDll",
    "/reference:System.Web.Extensions.dll",
    "/reference:System.Drawing.dll"
) + $Sources

Write-Host "Compiling sw_bridge.exe ($($Sources.Count) source files)..."
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

Write-Host "Build succeeded: $OutExe"
