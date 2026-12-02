#!/bin/bash
# Runs ON the Steam Deck (Desktop Mode, Konsole): installs or updates Duel Circuit from the newest GitHub release
# (docs/BUILDING.md, "Steam Deck"). The game is the Windows build; Steam runs it through Proton.
#   bash deck_update.sh               into ~/Games/DuelCircuit
#   bash deck_update.sh ~/Games/DC    into another folder
# It does nothing when the newest release is already installed. The save is not in the game folder (Proton keeps it in
# the game's own prefix), so replacing the folder never touches it. Needs curl and python3 (both ship with SteamOS).
set -e
repo="fullstackjake/duel-circuit"
dest="${1:-$HOME/Games/DuelCircuit}"
stamp="$dest/.release"

# The newest release, pre-releases included ("/releases/latest" would skip them).
info=$(curl -fsSL "https://api.github.com/repos/$repo/releases?per_page=1")
read -r tag url < <(printf '%s' "$info" | python3 -c '
import json, sys
releases = json.load(sys.stdin)
if not releases: sys.exit("no releases")
r = releases[0]
zips = [a["browser_download_url"] for a in r["assets"] if a["name"].endswith("-win64.zip")]
if not zips: sys.exit("the newest release has no win64 zip")
print(r["tag_name"], zips[0])')

if [ -f "$stamp" ] && [ "$(cat "$stamp")" = "$tag" ]; then
  echo "Duel Circuit $tag is already installed in $dest."; exit 0
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
echo "Downloading Duel Circuit $tag..."
curl -fL --progress-bar -o "$work/game.zip" "$url"
python3 -c 'import sys, zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])' "$work/game.zip" "$work/out"
if [ ! -f "$work/out/Duel Circuit/Duel Circuit.exe" ]; then
  echo "The zip has no \"Duel Circuit/Duel Circuit.exe\": nothing changed." >&2; exit 1
fi

# Swap the folder: the old one is kept beside it until the new one is in place.
mkdir -p "$(dirname "$dest")"
if [ -d "$dest" ]; then rm -rf "$dest.old"; mv "$dest" "$dest.old"; fi
mv "$work/out/Duel Circuit" "$dest"
echo "$tag" > "$stamp"
rm -rf "$dest.old"
echo "Installed Duel Circuit $tag in $dest."
echo "First time: in Steam, Games > Add a Non-Steam Game > Browse to \"$dest/Duel Circuit.exe\","
echo "then its Properties > Compatibility > force a Proton version."
