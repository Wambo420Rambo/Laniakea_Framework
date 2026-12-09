#!/bin/bash
# The template guard rail: pack Laniakea and the template, install the template
# into a private hive, create a project from it and build it against the
# freshly packed Laniakea. Run from the repo root: bash tests/template-check.sh
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
feed="$work/feed"
dotnet pack "$root/src/Laniakea" -c Release -o "$feed" -p:EnableWindowsTargeting=true -nologo -v q
dotnet pack "$root/templates/Laniakea.Templates" -c Release -o "$feed" -nologo -v q
dotnet new install "$feed"/Laniakea.Templates.*.nupkg --debug:custom-hive "$work/hive" > /dev/null
dotnet new laniakea -n MyMenu -o "$work/MyMenu" --debug:custom-hive "$work/hive" > /dev/null
cat > "$work/MyMenu/nuget.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
XML
dotnet build "$work/MyMenu" -nologo -v q -p:EnableWindowsTargeting=true -p:TreatWarningsAsErrors=true
echo "Template check passed: dotnet new laniakea builds."
