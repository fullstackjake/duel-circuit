#!/usr/bin/env bash
# Audio/art folder sync between this Mac and a NAS (plan: docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 7).
#
#   tools/audio-sync.sh <pull|push|status> <audio|art> [--dry-run] [--write]
#   tools/audio-sync.sh selftest
#
# pull = NAS to this computer, push = this computer to the NAS. Nothing is ever deleted on either side. A file that
# would be overwritten (only by a newer one) is first kept in .sync-backup/<UTC stamp>/ on the receiving side.
# Files under masters/ are never overwritten. All addresses and paths come from tools/audio-sync.local (git-ignored;
# see tools/audio-sync.local.example). Environment overrides, used by the self-test: AUDIO_SYNC_SETTINGS (settings
# file), AUDIO_SYNC_REPO (repository root, where build/*-inbox lives).
set -euo pipefail

SELF="${BASH_SOURCE[0]}"
SELF_DIR="$(cd "$(dirname "$SELF")" && pwd)"
REPO="${AUDIO_SYNC_REPO:-$(cd "$SELF_DIR/.." && pwd)}"
SETTINGS="${AUDIO_SYNC_SETTINGS:-$SELF_DIR/audio-sync.local}"

die() { echo "audio-sync: $*" >&2; exit 1; }

usage() {
  echo "usage: audio-sync.sh <pull|push|status> <audio|art> [--dry-run] [--write]" >&2
  echo "       audio-sync.sh selftest" >&2
  exit 2
}

# ---------------------------------------------------------------- settings
mac_remote=""; mac_local_root=""; audio_folder=""; art_folder=""; computer_label="this computer"

load_settings() {
  [[ -f "$SETTINGS" ]] || die "settings file not found: $SETTINGS (copy tools/audio-sync.local.example)"
  local dir base
  dir="$(cd "$(dirname "$SETTINGS")" && pwd)"; base="$(basename "$SETTINGS")"
  git -C "$dir" check-ignore -q -- "$base" 2>/dev/null \
    || die "settings file is not git-ignored (git check-ignore failed): $SETTINGS"
  local line key val
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    line="${line#"${line%%[![:space:]]*}"}"; line="${line%"${line##*[![:space:]]}"}"
    case "$line" in ''|'#'*) continue ;; esac
    [[ "$line" == *=* ]] || continue
    key="${line%%=*}"; val="${line#*=}"
    key="${key//[[:space:]]/}"
    val="${val#"${val%%[![:space:]]*}"}"; val="${val%"${val##*[![:space:]]}"}"
    case "$key" in
      mac_remote) mac_remote="$val" ;;
      mac_local_root) mac_local_root="$val" ;;
      audio_folder) audio_folder="$val" ;;
      art_folder) art_folder="$val" ;;
      computer_label) [[ -n "$val" ]] && computer_label="$val" ;;
    esac
  done < "$SETTINGS"
  local k
  for k in mac_remote mac_local_root audio_folder art_folder; do
    [[ -n "${!k}" ]] || die "settings key missing or empty: $k (in $SETTINGS)"
  done
  mac_remote="${mac_remote%/}"; mac_local_root="${mac_local_root%/}"
  if is_ssh "$mac_remote" && [[ "$mac_remote$audio_folder$art_folder" == *[[:space:]]* ]]; then
    die "an ssh remote path (mac_remote, audio_folder, art_folder) must not contain spaces: rsync to host:path cannot be quoted portably. Mount the share and use a volume path instead."
  fi
}

# ---------------------------------------------------------------- remote helpers
is_ssh() { [[ "$1" == *:* && "$1" != /* ]]; }

check_remote() {
  if is_ssh "$mac_remote"; then
    ssh -o BatchMode=yes -o ConnectTimeout=10 "${mac_remote%%:*}" true >/dev/null 2>&1 \
      || die "the NAS is not reachable over ssh (check mac_remote in the settings file)"
  else
    [[ -d "$mac_remote" ]] || die "the NAS folder is not reachable: is the share mounted? (mac_remote in the settings file)"
  fi
}

# Quote a path for the remote shell (ssh re-splits its command on the far side).
rq() { printf '%q' "$1"; }

ensure_dir() {  # local path or user@host:/path
  if is_ssh "$1"; then ssh -o BatchMode=yes "${1%%:*}" "mkdir -p -- $(rq "${1#*:}")"; else mkdir -p -- "$1"; fi
}

dir_exists() {
  if is_ssh "$1"; then ssh -o BatchMode=yes "${1%%:*}" "test -d $(rq "${1#*:}")"; else [[ -d "$1" ]]; fi
}

list_remote_inboxes() {  # names of *-inbox folders under the NAS art folder
  local base="$mac_remote/$art_folder"
  if is_ssh "$base"; then
    ssh -o BatchMode=yes "${base%%:*}" "ls -1 -- $(rq "${base#*:}")" 2>/dev/null | grep -- '-inbox$' || true
  elif [[ -d "$base" ]]; then
    ls -1 "$base" | grep -- '-inbox$' || true
  fi
}

# ---------------------------------------------------------------- hashing
hash_tree() {  # prints "<hash>  <relative path>" sorted by path, without SHA256SUMS, .sync-backup/, work/
  local dir="$1"
  ( cd "$dir" && LC_ALL=C find . \( -name .sync-backup -o -name work \) -type d -prune -o \
      -type f ! -path ./SHA256SUMS -print0 | LC_ALL=C sort -z | { xargs -0 shasum -a 256 2>/dev/null || true; } \
      | sed 's|^\([0-9a-f]\{64\}\)  \./|\1  |' )
}

write_sums() {  # write SHA256SUMS into dir
  local dir="$1" tmp
  tmp="$(mktemp "${TMPDIR:-/tmp}/audio-sync-sums.XXXXXX")"
  { echo "# $computer_label $(date -u +%Y-%m-%dT%H:%M:%SZ)"; hash_tree "$dir"; } > "$tmp"
  if [[ -f "$dir/SHA256SUMS" ]]; then
    mkdir -p "$dir/.sync-backup/$STAMP"; cp -p "$dir/SHA256SUMS" "$dir/.sync-backup/$STAMP/SHA256SUMS"
  fi
  mv "$tmp" "$dir/SHA256SUMS"
}

# ---------------------------------------------------------------- sync of one folder pair
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
DRY=0; WRITE=0

# $1 from, $2 to  (each: a local path or user@host:/path, no trailing slash)
copy_pair() {
  local from="$1" to="$2"
  local -a flags=( -rt -u -b "--backup-dir=.sync-backup/$STAMP" --exclude=.sync-backup/ --exclude=SHA256SUMS
                   --exclude=work/ --exclude=/masters/ )
  local -a mflags=( -rt --ignore-existing --exclude=.sync-backup/ )
  if (( DRY )); then flags+=( -n --itemize-changes ); mflags+=( -n --itemize-changes ); fi
  if ! dir_exists "$to"; then
    if (( DRY )); then echo "would create $to and copy everything"; return 0; fi
    ensure_dir "$to"
  fi
  rsync "${flags[@]}" "$from/" "$to/"
  if dir_exists "$from/masters"; then
    if ! dir_exists "$to/masters"; then
      if (( DRY )); then echo "would create $to/masters and copy the masters"; return 0; fi
      ensure_dir "$to/masters"
    fi
    rsync "${mflags[@]}" "$from/masters/" "$to/masters/"
  fi
}

push_sums() {  # after a real push: write SHA256SUMS locally and copy it to the NAS
  local local_dir="$1" remote_dir="$2"
  write_sums "$local_dir"
  rsync -t -b "--backup-dir=.sync-backup/$STAMP" "$local_dir/SHA256SUMS" "$remote_dir/"
}

status_pair() {
  local local_dir="$1" remote_dir="$2" tmp
  tmp="$(mktemp -d "${TMPDIR:-/tmp}/audio-sync-status.XXXXXX")"
  hash_tree "$local_dir" > "$tmp/here" 2>/dev/null || : > "$tmp/here"
  if is_ssh "$remote_dir"; then
    ssh -o BatchMode=yes "${remote_dir%%:*}" "cat -- $(rq "${remote_dir#*:}/SHA256SUMS")" 2>/dev/null > "$tmp/nas.raw" || : > "$tmp/nas.raw"
  elif [[ -f "$remote_dir/SHA256SUMS" ]]; then cp "$remote_dir/SHA256SUMS" "$tmp/nas.raw"
  else : > "$tmp/nas.raw"; fi
  if [[ ! -s "$tmp/nas.raw" ]]; then echo "  (the NAS has no SHA256SUMS for $(basename "$remote_dir"); run push first)"; fi
  grep -v '^#' "$tmp/nas.raw" > "$tmp/nas" || : > "$tmp/nas"
  [[ -f "$tmp/nas.raw" ]] && head -n1 "$tmp/nas.raw" | grep '^#' | sed 's/^# /  NAS list written by: /' || true
  awk -F'  ' 'NR==FNR { here[$2]=$1; next }
               { nas[$2]=$1; if (!($2 in here)) print "  only on the NAS: " $2; else if (here[$2]!=$1) print "  differ: " $2 }
               END { for (p in here) if (!(p in nas)) print "  only here: " p }' "$tmp/here" "$tmp/nas" | LC_ALL=C sort
  rm -rf "$tmp"
  (( WRITE )) && { [[ -d "$local_dir" ]] && write_sums "$local_dir" && echo "  wrote $local_dir/SHA256SUMS"; }
  return 0
}

run_pairs() {  # $1 action, $2 kind
  local action="$1" kind="$2" name d
  if [[ "$kind" == audio ]]; then
    local l="$mac_local_root/$audio_folder" r="$mac_remote/$audio_folder"
    one_pair "$action" "$l" "$r"
  else
    local -a names=()
    if [[ "$action" == pull ]]; then
      while IFS= read -r name; do [[ -n "$name" ]] && names+=( "$name" ); done < <(list_remote_inboxes)
    else
      for d in "$REPO"/build/*-inbox; do [[ -d "$d" ]] && names+=( "$(basename "$d")" ); done
    fi
    if (( ${#names[@]} == 0 )); then echo "no art inbox folders to $action"; return 0; fi
    for name in "${names[@]}"; do one_pair "$action" "$REPO/build/$name" "$mac_remote/$art_folder/$name"; done
  fi
}

one_pair() {
  local action="$1" l="$2" r="$3"
  echo "== $action: $l  <->  $r"
  case "$action" in
    push)
      [[ -d "$l" ]] || die "nothing to push, local folder missing: $l"
      copy_pair "$l" "$r"
      (( DRY )) || push_sums "$l" "$r" ;;
    pull)
      dir_exists "$r" || die "nothing to pull, the NAS folder is missing: $r"
      copy_pair "$r" "$l" ;;
    status) status_pair "$l" "$r" ;;
  esac
}

main() {
  local action="${1:-}" kind="${2:-}"; shift $(( $# > 1 ? 2 : $# )) || true
  local a
  for a in "$@"; do
    case "$a" in --dry-run) DRY=1 ;; --write) WRITE=1 ;; *) usage ;; esac
  done
  case "$action" in pull|push|status) ;; *) usage ;; esac
  case "$kind" in audio|art) ;; *) usage ;; esac
  load_settings
  check_remote
  run_pairs "$action" "$kind"
}

# ---------------------------------------------------------------- self-test (temp folder, no network, no real NAS)
selftest() {
  local pass=0 fail=0
  T=""
  T="$(mktemp -d "${TMPDIR:-/tmp}/audio-sync-selftest.XXXXXX")"
  trap '[[ -n "${T:-}" ]] && rm -rf "$T"' EXIT
  echo "audio-sync selftest in $T (rsync: $(command -v rsync))"
  check() { # name, then a command that must succeed
    local name="$1"; shift
    if ( "$@" ) >/dev/null 2>&1; then echo "PASS  $name"; pass=$((pass+1)); else echo "FAIL  $name"; fail=$((fail+1)); fi
  }
  local L="$T/local" N="$T/nas" R="$T/repo" A=audio-audition
  mkdir -p "$L/$A/masters" "$N" "$R/build/test-inbox"
  git -C "$R" init -q
  printf 'audio-sync.local*\n' > "$R/.gitignore"
  local S="$R/audio-sync.local"
  printf '# selftest settings\n   # indented comment with = and #\nmac_remote=%s\nmac_local_root=%s\naudio_folder=%s\nart_folder=art-drafts\n  computer_label=selftest box #1\n' \
    "$N" "$L" "$A" > "$S"
  export AUDIO_SYNC_SETTINGS="$S" AUDIO_SYNC_REPO="$R"
  local me="$SELF_DIR/$(basename "$SELF")"
  run() { bash "$me" "$@"; }                       # run the script under test
  rc() { local c=0; "$@" >/dev/null 2>&1 || c=$?; echo "$c"; }
  old() { touch -t 202001010000 "$@"; }
  local la="$L/$A" na="$N/$A"

  # 1 push copies a new file
  echo "new local" > "$la/new.wav"
  check "push copies a new file" bash -c "'$me' push audio >/dev/null && cmp -s '$la/new.wav' '$na/new.wav'"

  # 2 a file only on the NAS survives push
  echo "nas only" > "$na/nasonly.wav"
  run push audio >/dev/null
  check "push never deletes: NAS-only file survives" test -f "$na/nasonly.wav"

  # 3 a newer local file overwrites the NAS copy, old copy kept in .sync-backup
  echo "old nas version" > "$na/song.wav"; old "$na/song.wav"
  echo "new local version" > "$la/song.wav"
  run push audio >/dev/null
  check "push: newer local file overwrites the NAS copy" grep -q "new local version" "$na/song.wav"
  check "push: the overwritten NAS copy is under .sync-backup/" bash -c "grep -rq 'old nas version' '$na/.sync-backup'"

  # 4 masters/ never overwritten
  echo "master v1" > "$na/masters/m.wav" 2>/dev/null || { mkdir -p "$na/masters"; echo "master v1" > "$na/masters/m.wav"; }
  old "$na/masters/m.wav"
  echo "master v2 (changed, newer)" > "$la/masters/m.wav"
  echo "master new file" > "$la/masters/m2.wav"
  run push audio >/dev/null
  check "push: a changed file under masters/ is NOT overwritten" grep -q "master v1" "$na/masters/m.wav"
  check "push: a new file under masters/ is copied" test -f "$na/masters/m2.wav"

  # 5 SHA256SUMS
  check "SHA256SUMS passes shasum -a 256 -c (local)" bash -c "cd '$la' && shasum -a 256 -c SHA256SUMS"
  check "SHA256SUMS copy on the NAS is the same file" cmp -s "$la/SHA256SUMS" "$na/SHA256SUMS"
  check "SHA256SUMS first line is '# <label> <UTC time>' (label keeps its # after the first =; an indented # line is skipped)" bash -c "head -n1 '$la/SHA256SUMS' | grep -Eq '^# selftest box #1 [0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9:]{8}Z$'"
  check "SHA256SUMS lists no .sync-backup/ or SHA256SUMS entries" bash -c "! grep -Eq 'sync-backup|SHA256SUMS' '$la/SHA256SUMS'"

  check "SHA256SUMS: the previous one is kept under .sync-backup/ (local)" bash -c "ls '$la'/.sync-backup/*/SHA256SUMS"
  check "SHA256SUMS: the previous one is kept under .sync-backup/ (NAS)" bash -c "ls '$na'/.sync-backup/*/SHA256SUMS"

  # 6 pull: arrives, never deletes, backs up, masters kept
  echo "only here" > "$la/localonly.wav"
  echo "from nas" > "$na/fromnas.wav"
  echo "nas newer" > "$na/song.wav"; echo "local older" > "$la/song.wav"; old "$la/song.wav"
  echo "master local" > "$la/masters/m.wav"; old "$la/masters/m.wav"; echo "master nas newer" > "$na/masters/m.wav"
  run pull audio >/dev/null
  check "pull copies a NAS file here" test -f "$la/fromnas.wav"
  check "pull never deletes: local-only file survives" test -f "$la/localonly.wav"
  check "pull: newer NAS file overwrites, old copy under .sync-backup/" bash -c "grep -q 'nas newer' '$la/song.wav' && grep -rq 'local older' '$la/.sync-backup'"
  check "pull: a changed file under masters/ is NOT overwritten" grep -q "master local" "$la/masters/m.wav"

  # 7 settings errors
  check "missing settings key exits 1" bash -c "
    grep -v '^art_folder=' '$S' > '$R/audio-sync.local-nokey'
    c=0; AUDIO_SYNC_SETTINGS='$R/audio-sync.local-nokey' '$me' push audio >/dev/null 2>&1 || c=\$?; [ \$c -eq 1 ]"
  cp "$S" "$R/plain.conf"
  check "settings file that is not git-ignored exits 1" bash -c "
    c=0; AUDIO_SYNC_SETTINGS='$R/plain.conf' '$me' push audio >/dev/null 2>&1 || c=\$?; [ \$c -eq 1 ]"
  check "settings file outside any git repository exits 1" bash -c "
    mkdir -p '$T/norepo'; cp '$S' '$T/norepo/audio-sync.local'
    c=0; AUDIO_SYNC_SETTINGS='$T/norepo/audio-sync.local' '$me' push audio >/dev/null 2>&1 || c=\$?; [ \$c -eq 1 ]"
  check "missing settings file exits 1" bash -c "
    c=0; AUDIO_SYNC_SETTINGS='$T/nothing.local' '$me' push audio >/dev/null 2>&1 || c=\$?; [ \$c -eq 1 ]"

  check "remote quoting: a path with spaces and a quote is escaped for the remote shell" \
    bash -c "src=\$(sed -n '/^rq() /p' '$me'); eval \"\$src\"; out=\$(rq \"/a b/it's\"); [ \"\$(bash -c \"printf %s \$out\")\" = \"/a b/it's\" ]"
  check "ssh remote with a space in the path is refused (exit 1, before any ssh)" bash -c "
    sed 's|^mac_remote=.*|mac_remote=someone@host:/a b|' '$S' > '$R/audio-sync.local-space'
    c=0; e=\$(AUDIO_SYNC_SETTINGS='$R/audio-sync.local-space' '$me' push audio 2>&1 >/dev/null) || c=\$?; [ \$c -eq 1 ] && grep -q 'must not contain spaces' <<< \"\$e\""

  # 8 dry run changes nothing
  echo "dry new" > "$la/dry-new.wav"
  echo "dry old nas" > "$na/song.wav"; old "$na/song.wav"; echo "dry newer local" > "$la/song.wav"
  snap() { ( cd "$T" && LC_ALL=C find local nas -print | LC_ALL=C sort; find local nas -type f -print0 | LC_ALL=C sort -z | xargs -0 shasum -a 256 ) | shasum -a 256; }
  local before after
  before="$(snap)"; run push audio --dry-run >/dev/null; run pull audio --dry-run >/dev/null; after="$(snap)"
  check "--dry-run changes nothing (hash of both trees before and after)" test "$before" = "$after"

  # 9 status copies nothing and reports
  before="$(snap)"; local st; st="$(run status audio)"; after="$(snap)"
  check "status copies nothing" test "$before" = "$after"
  check "status reports a file only here" bash -c "grep -q 'only here: dry-new.wav' <<< \"\$1\"" _ "$st"

  # 10 art
  echo "draft" > "$R/build/test-inbox/d.png"
  run push art >/dev/null
  check "art push: build/*-inbox goes to <nas>/art-drafts/<inbox name>/" test -f "$N/art-drafts/test-inbox/d.png"
  check "art push: SHA256SUMS passes" bash -c "cd '$N/art-drafts/test-inbox' && shasum -a 256 -c SHA256SUMS"

  # 11 no destructive flag in the script
  check "script contains no delete or move flags" bash -c "! grep -E -- '--delete|--remove-source|--remove-sent|--del( |\$)' <(grep -v '^ *#' '$me' | grep -v 'grep -E')"

  echo "selftest: $pass passed, $fail failed"
  (( fail == 0 ))
}

if [[ "${1:-}" == selftest ]]; then selftest; else main "$@"; fi
