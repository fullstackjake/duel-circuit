#!/bin/zsh
# Copies the Windows game in build/windows to a Steam Deck over SSH (docs/BUILDING.md, "Steam Deck"). The Deck runs it
# through Proton. Run it again after each new Windows build: only changed files are sent. The save is not in the game
# folder (Proton keeps it in the game's own prefix), so this never touches it.
#   tools/deck_push.sh                      to deck@steamdeck:Games/DuelCircuit
#   tools/deck_push.sh deck@192.168.1.50    another address
#   tools/deck_push.sh deck@steamdeck Games/DuelCircuitTest
# Once on the Deck (Desktop Mode, Konsole): "passwd" to set a password, then "sudo systemctl enable --now sshd".
# Files in the Deck's folder that the build no longer has are removed (old data would otherwise linger).
set -e
cd "$(dirname "$0")/.."
host="${1:-deck@steamdeck}"
dest="${2:-Games/DuelCircuit}"
win="build/windows"
source="$win/Duel Circuit_Data/StreamingAssets/licenses/SOURCE.txt"
if [ ! -f "$win/Duel Circuit.exe" ] || [ ! -f "$source" ]; then
  echo "No Windows game in $win: build it first (docs/BUILDING.md, \"Build the Windows game\")." >&2; exit 1
fi
echo "Sending: $(grep -m1 'Built from commit' "$source" || echo 'a build with no commit line')"
ssh "$host" "mkdir -p '$dest'"
rsync -a --delete --info=stats1 \
  --exclude build.log \
  --exclude '*_BurstDebugInformation_DoNotShip' \
  --exclude '*_BackUpThisFolder_ButDontShipItWithYourGame' \
  "$win/" "$host:$dest/"
echo "Done. On the Deck the game is ~/$dest/Duel Circuit.exe."
