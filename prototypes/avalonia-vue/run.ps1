# PROTOTYPE, jetable. Compile et lance la version de bureau avec le SDK épinglé.
# Arguments optionnels : --locale=fr --speed=1000000 --instant --short --collide --stats --tab=1 --zoom=2 --shot=<png> --after=<s>
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$env:DOTNET_ROOT = Join-Path $root '.tools\dotnet'
$env:NUGET_PACKAGES = Join-Path $root '.tools\nuget\packages'
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\dotnet-home'
$env:DOTNET_NOLOGO = '1'; $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& (Join-Path $env:DOTNET_ROOT 'dotnet.exe') run -c Release --project (Join-Path $PSScriptRoot 'desktop') -- @args
