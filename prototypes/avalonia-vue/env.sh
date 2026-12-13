# PROTOTYPE : même environnement que tools/godot.py, pour bash (source env.sh).
R=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
export DOTNET_ROOT=$R/.tools/dotnet NUGET_PACKAGES=$R/.tools/nuget/packages DOTNET_CLI_HOME=$R/.tools/dotnet-home DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
export PATH=$DOTNET_ROOT:$PATH
