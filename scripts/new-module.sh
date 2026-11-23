#!/usr/bin/env bash
# Creates a new Scoutzo module from the standard template and wires it into the API host.
# Usage: scripts/new-module.sh <PascalCaseName> "<one-line purpose>"
#   e.g. scripts/new-module.sh Watchlists "User watchlists and saved titles"
set -euo pipefail

NAME="${1:?Usage: scripts/new-module.sh <PascalCaseName> \"<purpose>\"}"
PURPOSE="${2:-TODO: describe this module}"
[[ "$NAME" =~ ^[A-Z][A-Za-z0-9]+$ ]] || { echo "Module name must be PascalCase, e.g. Watchlists" >&2; exit 1; }

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOWER="$(echo "$NAME" | tr '[:upper:]' '[:lower:]')"
DIR="$ROOT/src/Modules/$NAME"
MOD="Scoutzo.Modules.$NAME"
CON="$MOD.Contracts"
[[ -e "$DIR" ]] && { echo "Module $NAME already exists at $DIR" >&2; exit 1; }

# The layers every module uses (docs/architecture.md; enforced by tests/Scoutzo.ArchitectureTests/LayerTests.cs).
mkdir -p "$DIR/$CON" "$DIR/$MOD"/{Endpoints,Endpoints/Dtos,Endpoints/Mappings,Managers,BusinessObjects,DataObjects,Repositories,ExternalServices}
touch "$DIR/$MOD"/{Endpoints/Dtos,Endpoints/Mappings,Managers,BusinessObjects,DataObjects,Repositories,ExternalServices}/.gitkeep

cat > "$DIR/$CON/$CON.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <!-- Public surface of the $NAME module: interfaces, DTOs and integration events.
       Other modules may reference ONLY this project, never $MOD itself. -->
  <ItemGroup>
    <ProjectReference Include="..\..\..\BuildingBlocks\Scoutzo.SharedKernel\Scoutzo.SharedKernel.csproj" />
  </ItemGroup>
</Project>
XML

cat > "$DIR/$CON/README.md" <<MD
# $CON

Public contracts of the **$NAME** module. Put here only what other modules need:
query/command interfaces, DTOs and integration events. No EF Core, no ASP.NET, no implementation.
Keep them remote-ready: async methods only (no properties), records/enums for data (tests/Scoutzo.ArchitectureTests/ContractTests.cs).
Implement them in the module's Managers.
MD

cat > "$DIR/$MOD/$MOD.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\..\..\BuildingBlocks\Scoutzo.BuildingBlocks\Scoutzo.BuildingBlocks.csproj" />
    <ProjectReference Include="..\\$CON\\$CON.csproj" />
  </ItemGroup>
</Project>
XML

cat > "$DIR/$MOD/${NAME}Module.cs" <<CS
using Scoutzo.BuildingBlocks.Modules;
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
dotnet sln Scoutzo.slnx add --solution-folder "Modules/$NAME" "$DIR/$CON/$CON.csproj" "$DIR/$MOD/$MOD.csproj" >/dev/null
dotnet add src/Host/Scoutzo.Api/Scoutzo.Api.csproj reference "$DIR/$MOD/$MOD.csproj" >/dev/null
dotnet add src/Host/Scoutzo.Worker/Scoutzo.Worker.csproj reference "$DIR/$MOD/$MOD.csproj" >/dev/null

# Register in both hosts' Program.cs (between the module markers) and add the using.
for PROGRAM in src/Host/Scoutzo.Api/Program.cs src/Host/Scoutzo.Worker/Program.cs; do
# Python instead of sed -i: GNU sed (Git Bash) and BSD sed (macOS) disagree on -i and \n.
python3 - "$PROGRAM" "$NAME" "$MOD" <<'PY'
import sys
p, name, mod = sys.argv[1:4]
text = open(p).read()
text = text.replace("    // </modules>", f"    new {name}Module(),\n    // </modules>", 1)
text = text.replace("using Scoutzo.BuildingBlocks.Modules;", f"using Scoutzo.BuildingBlocks.Modules;\nusing {mod};", 1)
# keep the 'using Scoutzo.*' block sorted
lines = text.split("\n")
idx = [i for i, l in enumerate(lines) if l.startswith("using Scoutzo.")]
block = sorted(lines[i] for i in idx)
for i, l in zip(idx, block):
    lines[i] = l
open(p, "w").write("\n".join(lines))
PY
done

echo "Created module $NAME ($LOWER) and registered it in the API and Worker hosts"
