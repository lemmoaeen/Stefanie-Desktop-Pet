param([switch]$Integration, [switch]$Lifecycle)
& (Join-Path $PSScriptRoot "tests\run-tests.ps1") `
    -Integration:$Integration -Lifecycle:$Lifecycle
exit $LASTEXITCODE
