param([int]$Index)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$scriptFile = Join-Path $PSScriptRoot ("step-{0}.ps1" -f $Index)
Set-Location -LiteralPath $env:OWN_INSTALL_DIR
$global:LASTEXITCODE = 0
try {
    & $scriptFile
    $completed = $?
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if (-not $completed) { exit 1 }
    exit 0
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

