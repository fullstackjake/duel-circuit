#!/bin/sh
# Builds the rules engine (vendor/ygopro-core) with Duel Circuit's patches (patches/ygopro-core/*.patch) and copies
# libocgcore.dylib to the Unity plugins. Safe to run again: a patch already applied is skipped.
# The patches: DUEL_SECOND_PLAYER_STARTS (player 1 takes the first turn: going second after the coin toss), effect sets
# ordered by creation instead of memory address (so a replay plays out exactly like the duel it recorded),
# DUEL_SHUFFLE_AFTER_DECK_LOOK (the Deck is shuffled after any look at it), duel snapshots (0004: a scratch duel's
# whole heap in one private arena, saved and restored in place; OCG_CreateDuelInArena and friends, JAK-122), and
# DUEL_CLONES_OWN_SERIAL (0005: a cloned effect ends and recharges like any other, a card's effects are walked in the order
# they were made, and ending an effect can end others safely, JAK-235).
# `--windows`: also cross-compile ocgcore.dll for 64-bit Windows (brew install mingw-w64; tools/mingw-w64.ini) into
# unity/Assets/Plugins/Windows/x86_64, for ProjectSetup.BuildWindows.
# `--out <dir>`: build in <dir>/build-mac (and <dir>/build-win with --windows) and copy the libraries to <dir> only;
# nothing under unity/ or vendor/ygopro-core/build is touched. The patches still go into vendor/ygopro-core.
# `--core <dir>` (with --out): patch and build this copy of vendor/ygopro-core instead (its submodules included, e.g.
# rsync -a --exclude .git --exclude build vendor/ygopro-core/ <dir>/), so the shared one isn't touched at all.
# After the Mac build the library must not import operator new/delete (the arena's own replace them): checked with nm.
set -e
cd "$(dirname "$0")/.."
root=$(pwd)

windows=0
out=""
core=""
while [ $# -gt 0 ]; do
  case "$1" in
    --windows) windows=1 ;;
    --out)
      shift
      [ -n "$1" ] || { echo "--out needs a directory" >&2; exit 2; }
      case "$1" in -*) echo "--out needs a directory, not an option: $1" >&2; exit 2 ;; esac
      out="$1" ;;
    --core)
      shift
      [ -n "$1" ] && [ -f "$1/ocgapi.cpp" ] || { echo "--core needs a copy of vendor/ygopro-core" >&2; exit 2; }
      core=$(cd "$1" && pwd)
      if [ "$(cd "$1" && pwd -P)" = "$(cd vendor/ygopro-core && pwd -P)" ]; then
        echo "--core needs a copy: $1 is vendor/ygopro-core itself" >&2; exit 2
      fi ;;
    *) echo "unknown argument: $1 (use --windows, --out <dir>, --core <dir>)" >&2; exit 2 ;;
  esac
  shift
done
if [ -n "$core" ] && [ -z "$out" ]; then
  echo "--core needs --out <dir>" >&2
  exit 2
fi
if [ -n "$out" ]; then
  mkdir -p "$out"
  out=$(cd "$out" && pwd)
fi

if [ -n "$core" ]; then
  cd "$core"
  # In a folder of another repository, git apply would skip every path and call each patch applied.
  export GIT_CEILING_DIRECTORIES="$(dirname "$(pwd -P)")"
else
  cd vendor/ygopro-core
  git submodule update --init
fi
for p in "$root"/patches/ygopro-core/*.patch; do
  if git apply --reverse --check "$p" 2>/dev/null; then
    echo "already applied: $(basename "$p")"
  else
    git apply "$p" && echo "applied: $(basename "$p")" || {
      echo "does not apply: $p" >&2
      echo "(if another version of it is applied, undo that one first: git apply --reverse in $(pwd))" >&2
      exit 1
    }
  fi
done

if [ -n "$out" ]; then
  mac="$out/build-mac"
else
  mac=build
fi
[ -d "$mac" ] || meson setup "$mac" . --buildtype=release -Ddefault_library=shared
ninja -C "$mac"

# The arena patch defines every replaceable operator new/delete inside the library: none may be imported.
imported=$(nm -u "$mac/libocgcore.dylib" | c++filt | grep -E "operator (new|delete)" || true)
if [ -n "$imported" ]; then
  echo "libocgcore.dylib imports operator new/delete (the arena would miss those allocations):" >&2
  echo "$imported" >&2
  exit 1
fi
echo "nm check: libocgcore.dylib imports no operator new/delete"

if [ -n "$out" ]; then
  cp "$mac/libocgcore.dylib" "$out/libocgcore.dylib"
  echo "copied libocgcore.dylib to $out"
else
  cp build/libocgcore.dylib "$root/unity/Assets/Plugins/macOS/libocgcore.dylib"
  echo "copied libocgcore.dylib to unity/Assets/Plugins/macOS (restart the Unity editor if it's open)"
fi

if [ "$windows" = 1 ]; then
  # Built outside the submodule (build/ is ignored); the DLL links its C++ runtime statically, so it needs only Windows' own.
  if [ -n "$out" ]; then
    win="$out/build-win"
    dest="$out"
  else
    win="$root/build/core-win"
    dest="$root/unity/Assets/Plugins/Windows/x86_64"
  fi
  [ -d "$win" ] || meson setup "$win" . --cross-file "$root/tools/mingw-w64.ini" --buildtype=release -Ddefault_library=shared
  ninja -C "$win"
  mkdir -p "$dest"
  x86_64-w64-mingw32-strip -o "$dest/ocgcore.dll" "$win/libocgcore.dll"
  echo "copied ocgcore.dll to $dest"
fi
