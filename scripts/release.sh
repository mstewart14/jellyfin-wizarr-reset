#!/usr/bin/env bash
# Publishes the version in Directory.Build.props: builds, adds it to manifest.json (the Jellyfin plugin
# repository file), commits and tags, pushes, and creates the GitHub release with the zip.
# Needs: a clean main branch, a CHANGELOG.md section for the version, podman, gh logged in.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"
repo="mstewart14/jellyfin-wizarr-reset"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)"
abi="$(sed -n 's:.*<JellyfinVersion>\(.*\)</JellyfinVersion>.*:\1:p' Directory.Build.props).0"
tag="v$version"
zip="artifacts/jellyfin-wizarr-reset_$version.zip"

[[ "$(git branch --show-current)" == main ]] || { echo "Release from main." >&2; exit 1; }
[[ -z "$(git status --porcelain)" ]] || { echo "Commit or stash your changes first." >&2; exit 1; }
! git rev-parse -q --verify "refs/tags/$tag" >/dev/null || { echo "$tag already exists." >&2; exit 1; }
notes="$(python3 scripts/changelog.py "$version")"

./scripts/build.sh

python3 - "$version.0" "$abi" "$(md5sum "$zip" | cut -d' ' -f1)" \
  "https://github.com/$repo/releases/download/$tag/$(basename "$zip")" "$notes" <<'PY'
import datetime, json, pathlib, sys
version, abi, checksum, url, notes = sys.argv[1:]
path = pathlib.Path("manifest.json")
manifest = json.loads(path.read_text())
plugin = manifest[0]
plugin["versions"] = [v for v in plugin["versions"] if v["version"] != version]
plugin["versions"].insert(0, {
    "version": version,
    "changelog": notes,
    "targetAbi": abi,
    "sourceUrl": url,
    "checksum": checksum,
    "timestamp": datetime.datetime.now(datetime.UTC).strftime("%Y-%m-%dT%H:%M:%SZ"),
})
path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")
PY

git add manifest.json
git commit -q -m "Release $tag"
git tag -a "$tag" -m "Release $tag"
git push origin main "$tag"
gh release create "$tag" "$zip" --repo "$repo" --title "$tag" --notes "$notes"
echo "Released $tag"
