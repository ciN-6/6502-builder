#Requires -Version 5.1
# Thin wrapper: the logic lives in tools/install.py. Bash twin: tools/install.sh.
foreach ($candidate in @(@('python3'), @('python'), @('py', '-3'))) {
    $found = Get-Command $candidate[0] -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $found) { continue }
    $prefix = @($candidate | Select-Object -Skip 1)
    & $found.Source @prefix -c 'import sys; sys.exit(int(sys.version_info < (3, 9)))' 2> $null
    if ($LASTEXITCODE -eq 0) {
        & $found.Source @prefix (Join-Path $PSScriptRoot 'install.py') @args
        exit $LASTEXITCODE
    }
}
[Console]::Error.WriteLine('install.ps1: Python 3.9 or newer is required (python3, python or py -3 on PATH). Install it from https://www.python.org/downloads/')
exit 1
