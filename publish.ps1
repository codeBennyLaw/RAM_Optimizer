param(
    [string]$OutputRoot = ".\publish"
)

$ErrorActionPreference = "Stop"

$rids = @("win-x64", "win-x86", "win-arm64")

foreach ($rid in $rids) {
    Write-Host "Publishing for $rid ..."
    dotnet publish .\RAM_Optimizer.vbproj -c Release -r $rid --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false -o (Join-Path $OutputRoot $rid)
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $rid with exit code $LASTEXITCODE."
    }
}

Write-Host "Done. Outputs are in $OutputRoot\<rid>"
