# Build OmenLights.exe (needs .NET Framework 4.x, included with Windows)
$csc = "${env:WINDIR}\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "csc.exe not found at $csc"
    exit 1
}
$out = Join-Path $PSScriptRoot "OmenLights.exe"
& $csc /nologo /target:winexe /platform:x64 /optimize /out:$out `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    (Join-Path $PSScriptRoot "OmenLights.cs")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built $out"
