$ErrorActionPreference = "Stop"

$BridgeDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$BinDir = Join-Path $BridgeDir "bin"
New-Item -ItemType Directory -Force -Path $BinDir | Out-Null

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "64-bit .NET Framework csc.exe not found at $Csc"
}

$RedistCandidates = @(
    "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist",
    "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS"
)

$SldWorksDll = $null
$SwConstDll = $null
foreach ($dir in $RedistCandidates) {
    $sw = Join-Path $dir "SolidWorks.Interop.sldworks.dll"
    $sc = Join-Path $dir "SolidWorks.Interop.swconst.dll"
    if ((Test-Path $sw) -and (Test-Path $sc)) {
        $SldWorksDll = $sw
        $SwConstDll = $sc
        break
    }
}

if (-not $SldWorksDll) {
    throw "Could not locate SolidWorks.Interop.sldworks.dll and SolidWorks.Interop.swconst.dll"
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
