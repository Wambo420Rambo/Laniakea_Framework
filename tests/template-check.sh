#!/bin/bash
# The template guard rail: pack Laniakea and the template, install the template
# into a private hive, generate both modes and build them against the freshly
# packed Laniakea. Run from the repo root: bash tests/template-check.sh
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
feed="$work/feed"
version="$(sed -n 's/.*<LaniakeaVersion>\([^<]*\)<\/LaniakeaVersion>.*/\1/p' "$root/Directory.Build.props")"
test -n "$version"
dotnet pack "$root/src/Laniakea" -c Release -o "$feed" --artifacts-path "$work/build" -p:EnableWindowsTargeting=true -nologo -v q
dotnet pack "$root/templates/Laniakea.Templates" -c Release -o "$feed" --artifacts-path "$work/build" -nologo -v q
# A matching public package or previously restored copy must never mask a candidate regression.
export NUGET_PACKAGES="$work/cache"
dotnet new install "$feed"/Laniakea.Templates.*.nupkg --debug:custom-hive "$work/hive" > /dev/null
# The config in the common parent applies to both generated projects.
cat > "$work/NuGet.Config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="local"><package pattern="Laniakea*" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
build_template() {
  local name="$1"
  shift
  dotnet new laniakea -n "$name" -o "$work/$name" --debug:custom-hive "$work/hive" "$@" > /dev/null
  grep -Fq 'menu.Loaded += () => menu.KeyboardNavigation = settings.KeyboardNavigation;' "$work/$name/Program.cs"
  grep -Fq 'menu.Watch(s => s.KeyboardNavigation, on => menu.KeyboardNavigation = on)' "$work/$name/Program.cs"
  grep -Fq '[Toggle(Label = "Keyboard navigation"), NotShared]' "$work/$name/Settings.cs"
  local guide="$work/$name/AGENTS.md"
  cmp "$root/templates/Laniakea.Templates/content/laniakea/AGENTS.md" "$guide"
  if grep -Eq 'TemplateApp|docs-site/|templates/Laniakea|src/Laniakea|/workspace/' "$guide"; then
    echo "The generated guide contains an unreplaced name or repository path." >&2
    exit 1
  fi
  dotnet build "$work/$name" -nologo -v q -p:EnableWindowsTargeting=true -p:TreatWarningsAsErrors=true
  cmp "$feed/Laniakea.$version.nupkg" "$NUGET_PACKAGES/laniakea/$version/laniakea.$version.nupkg"
}

build_template MyMenu
build_template MyTranslatedMenu --languageSwitch
# Prove the spelling actually selected the optional code rather than two default builds.
if grep -Fq 'using var languageWatch' "$work/MyMenu/Program.cs"; then
  echo "The default template unexpectedly generated the optional language switch." >&2
  exit 1
fi
grep -Fq 'using var languageWatch' "$work/MyTranslatedMenu/Program.cs"
# Build the copyable guide and tutorial fields against an actual generated project.
settings="$work/MyMenu/Settings.cs"
sed '$d' "$settings" > "$work/guide-settings.cs"
awk '/^```csharp/{copy=1; next} /^```$/{copy=0} copy' "$work/MyMenu/AGENTS.md" >> "$work/guide-settings.cs"
awk '/^```csharp title="Settings.cs"/{copy=1; next} /^```$/{copy=0} copy' \
  "$root/docs-site/docs/getting-started/first-menu.mdx" >> "$work/guide-settings.cs"
grep -Fq 'public int VolumePercent' "$work/guide-settings.cs"
grep -Fq 'public float WarmupSeconds' "$work/guide-settings.cs"
printf '}\n' >> "$work/guide-settings.cs"
mv "$work/guide-settings.cs" "$settings"
dotnet build "$work/MyMenu" -nologo -v q -p:EnableWindowsTargeting=true -p:TreatWarningsAsErrors=true
echo "Template check passed: both dotnet new laniakea modes build and include AGENTS.md."
