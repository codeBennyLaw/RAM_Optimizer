$ErrorActionPreference = "Stop"

$rids = @("win-x64", "win-x86", "win-arm64")

foreach ($rid in $rids) {
    Write-Host "Publishing for $rid ..."
    dotnet publish .\RAM_Optimizer.vbproj -c Release -r $rid --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false -o ".\publish\$rid"
}

Write-Host "Done. Outputs are in .\publish\<rid>"
