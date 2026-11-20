#!/usr/bin/env bash
# Creates a new BingeRadar module from the standard template and wires it into the API host.
# Usage: scripts/new-module.sh <PascalCaseName> "<one-line purpose>"
#   e.g. scripts/new-module.sh Watchlists "User watchlists and saved titles"
set -euo pipefail

NAME="${1:?Usage: scripts/new-module.sh <PascalCaseName> \"<purpose>\"}"
PURPOSE="${2:-TODO: describe this module}"
[[ "$NAME" =~ ^[A-Z][A-Za-z0-9]+$ ]] || { echo "Module name must be PascalCase, e.g. Watchlists" >&2; exit 1; }

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOWER="$(echo "$NAME" | tr '[:upper:]' '[:lower:]')"
DIR="$ROOT/src/Modules/$NAME"
MOD="BingeRadar.Modules.$NAME"
CON="$MOD.Contracts"
[[ -e "$DIR" ]] && { echo "Module $NAME already exists at $DIR" >&2; exit 1; }

mkdir -p "$DIR/$CON" "$DIR/$MOD"/{Domain,Application,Infrastructure,Endpoints}
touch "$DIR/$MOD"/{Domain,Application,Infrastructure,Endpoints}/.gitkeep

cat > "$DIR/$CON/$CON.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <!-- Public surface of the $NAME module: interfaces, DTOs and integration events.
       Other modules may reference ONLY this project, never $MOD itself. -->
  <ItemGroup>
    <ProjectReference Include="..\..\..\BuildingBlocks\BingeRadar.SharedKernel\BingeRadar.SharedKernel.csproj" />
  </ItemGroup>
</Project>
XML

cat > "$DIR/$CON/README.md" <<MD
# $CON

Public contracts of the **$NAME** module. Put here only what other modules need:
query/command interfaces, DTOs and integration events. No EF Core, no ASP.NET, no implementation.
MD

cat > "$DIR/$MOD/$MOD.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\BuildingBlocks\BingeRadar.BuildingBlocks\BingeRadar.BuildingBlocks.csproj" />
    <ProjectReference Include="..\\$CON\\$CON.csproj" />
  </ItemGroup>
</Project>
XML

cat > "$DIR/$MOD/${NAME}Module.cs" <<CS
using BingeRadar.BuildingBlocks.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace $MOD;

/// <summary>$PURPOSE</summary>
public sealed class ${NAME}Module : IModule
{
    public string Name => "$LOWER";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
CS

cd "$ROOT"
dotnet sln BingeRadar.slnx add --solution-folder "Modules/$NAME" "$DIR/$CON/$CON.csproj" "$DIR/$MOD/$MOD.csproj" >/dev/null
dotnet add src/Host/BingeRadar.Api/BingeRadar.Api.csproj reference "$DIR/$MOD/$MOD.csproj" >/dev/null

# Register in Program.cs (between the module markers) and add the using.
PROGRAM="src/Host/BingeRadar.Api/Program.cs"
# Python instead of sed -i: GNU sed (Git Bash) and BSD sed (macOS) disagree on -i and \n.
python3 - "$PROGRAM" "$NAME" "$MOD" <<'PY'
import sys
p, name, mod = sys.argv[1:4]
text = open(p).read()
text = text.replace("    // </modules>", f"    new {name}Module(),\n    // </modules>", 1)
text = text.replace("using BingeRadar.BuildingBlocks.Modules;", f"using BingeRadar.BuildingBlocks.Modules;\nusing {mod};", 1)
# keep the 'using BingeRadar.*' block sorted
lines = text.split("\n")
idx = [i for i, l in enumerate(lines) if l.startswith("using BingeRadar.")]
block = sorted(lines[i] for i in idx)
for i, l in zip(idx, block):
    lines[i] = l
open(p, "w").write("\n".join(lines))
PY

echo "Created module $NAME ($LOWER) and registered it in $PROGRAM"
