$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$runner = Join-Path $root 'build\runner.exe'
$env:OWN_TEST_RUNNER = $runner
try {
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -Command {
        $ErrorActionPreference = 'Stop'
        $type = [Reflection.Assembly]::LoadFrom($env:OWN_TEST_RUNNER).GetType('OwnInstaller.Engine')
        $method = $type.GetMethod('UsesWindowsDefaultRestriction',[Reflection.BindingFlags]'Static,NonPublic')
        if (-not $method) { throw 'Falta la decisión de política temporal para el valor predeterminado.' }
        $cases = @(
            @{ Input='Restricted;Undefined;Undefined;Undefined;Undefined;Undefined'; Expected=$true },
            @{ Input='Restricted;Restricted;Undefined;Undefined;Undefined;Undefined'; Expected=$false },
            @{ Input='Restricted;Undefined;Restricted;Undefined;Undefined;Undefined'; Expected=$false },
            @{ Input='Restricted;Undefined;Undefined;Restricted;Undefined;Undefined'; Expected=$false },
            @{ Input='Restricted;Undefined;Undefined;Undefined;Restricted;Undefined'; Expected=$false },
            @{ Input='Restricted;Undefined;Undefined;Undefined;Undefined;Restricted'; Expected=$false },
            @{ Input='AllSigned;Undefined;Undefined;Undefined;AllSigned;Undefined'; Expected=$false },
            @{ Input='RemoteSigned;Undefined;Undefined;Undefined;RemoteSigned;Undefined'; Expected=$false },
            @{ Input=''; Expected=$false },
            @{ Input='Restricted;Undefined;Undefined'; Expected=$false }
        )
        foreach ($case in $cases) {
            if ($method.Invoke($null,@($case.Input)) -ne $case.Expected) { throw "Resultado inesperado: $($case.Input)" }
        }
        Write-Output 'OK  Solo se adapta el valor predeterminado; se respetan las políticas explícitas.'
    }
    if ($LASTEXITCODE) { throw 'Fallaron los casos de política de PowerShell.' }
} finally { Remove-Item Env:\OWN_TEST_RUNNER -ErrorAction SilentlyContinue }
