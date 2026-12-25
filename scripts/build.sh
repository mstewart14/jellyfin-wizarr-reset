#!/usr/bin/env bash
# Tests and packages the plugin in a throwaway .NET SDK container; nothing is installed on the host.
# Output: artifacts/jellyfin-wizarr-reset_<version>.zip (unzip into Jellyfin's plugins folder).
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
image="mcr.microsoft.com/dotnet/sdk:9.0"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")"
abi="$(sed -n 's:.*<JellyfinVersion>\(.*\)</JellyfinVersion>.*:\1:p' "$root/Directory.Build.props").0"
out="$root/artifacts"
pkg="$out/Wizarr Password Reset_$version"
changelog="$(python3 "$root/scripts/changelog.py" "$version" | python3 -c 'import json,sys; print(json.dumps(sys.stdin.read().strip()))')"

rm -rf "$out"
mkdir -p "$pkg"

podman run --rm \
  -v "$root:/src:Z" \
  -v jellyfin-wizarr-reset-nuget:/root/.nuget/packages \
  -w /src \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 -e DOTNET_NOLOGO=1 \
  "$image" bash -ec '
    dotnet test tests/Jellyfin.Plugin.WizarrReset.Tests -c Release --logger "console;verbosity=normal"
    dotnet publish src/Jellyfin.Plugin.WizarrReset -c Release -o /src/artifacts/publish
  '

cp "$out/publish/Jellyfin.Plugin.WizarrReset.dll" "$pkg/"
# Jellyfin shows <plugin folder>/<imagePath> on the plugin card; a catalog install saves the image under the same name.
cp "$root/images/thumb.png" "$pkg/thumb.png"
cat > "$pkg/meta.json" <<JSON
{
  "category": "Authentication",
  "changelog": $changelog,
  "description": "Answers Jellyfin's \"Forgot password\" with a one-time Wizarr reset link sent by e-mail.",
  "guid": "544ce727-0fa1-4fb2-b67a-e8cd0ef0def7",
  "name": "Wizarr Password Reset",
  "overview": "E-mailed Wizarr reset links instead of PIN files.",
  "owner": "mstewart14",
  "targetAbi": "$abi",
  "timestamp": "$(date -u +%Y-%m-%dT%H:%M:%SZ)",
  "version": "$version.0",
  "status": "Active",
  "autoUpdate": false,
  "imagePath": "thumb.png",
  "assemblies": ["Jellyfin.Plugin.WizarrReset.dll"]
}
JSON
(cd "$out" && zip -qr "jellyfin-wizarr-reset_$version.zip" "$(basename "$pkg")")
ls -l "$out/publish" | grep -v ' \.' || true
echo "Built $out/jellyfin-wizarr-reset_$version.zip"
