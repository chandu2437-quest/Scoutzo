# Copilot instructions

Read `AGENTS.md` at the repository root before making changes: it holds the product context, architecture rules, current status and the spec for the next step.

Key rules: modules reference only other modules' `.Contracts` projects; no NuGet versions in .csproj files (use Directory.Packages.props); create modules with `scripts/new-module.sh`; build in layers and stop for review after each layer; keep `dotnet build` and `dotnet test` green.
