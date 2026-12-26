# Audio/art folder sync between this Windows PC and a NAS (plan: docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 7).
# Same behaviour as tools/audio-sync.sh.
#
#   tools\audio-sync.ps1 <pull|push|status> <audio|art> [-DryRun] [-Write]
#   tools\audio-sync.ps1 selftest
#
# pull = NAS to this computer, push = this computer to the NAS. Nothing is ever deleted on either side. A file that
# would be overwritten (only by a newer one) is first kept in .sync-backup\<UTC stamp>\ on the receiving side.
# Files under masters\ are never overwritten. All addresses and paths come from tools\audio-sync.local (git-ignored;
# see tools\audio-sync.local.example). Environment overrides, used by the self-test: AUDIO_SYNC_SETTINGS (settings
# file), AUDIO_SYNC_REPO (repository root, where build\*-inbox lives).
#
# NOT RUN: written on a Mac without PowerShell. Run `tools\audio-sync.ps1 selftest` on Windows before trusting it.
param(
    [Parameter(Position = 0)][string]$Action = '',
    [Parameter(Position = 1)][string]$Kind = '',
    [switch]$DryRun,
    [switch]$Write
)
$ErrorActionPreference = 'Stop'

$SelfPath = $PSCommandPath
$SelfDir = Split-Path -Parent $SelfPath
$Repo = if ($env:AUDIO_SYNC_REPO) { $env:AUDIO_SYNC_REPO } else { Split-Path -Parent $SelfDir }
$SettingsPath = if ($env:AUDIO_SYNC_SETTINGS) { $env:AUDIO_SYNC_SETTINGS } else { Join-Path $SelfDir 'audio-sync.local' }
$Stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
$Utf8NoBom = New-Object System.Text.UTF8Encoding $false

function Die([string]$msg) {
    [Console]::Error.WriteLine("audio-sync: $msg")
    exit 1
}

function Usage {
    [Console]::Error.WriteLine('usage: audio-sync.ps1 <pull|push|status> <audio|art> [-DryRun] [-Write]')
    [Console]::Error.WriteLine('       audio-sync.ps1 selftest')
    exit 2
}

# ---------------------------------------------------------------- settings
$script:S = @{}

function Load-Settings {
    if (-not (Test-Path -LiteralPath $SettingsPath -PathType Leaf)) {
        Die "settings file not found: $SettingsPath (copy tools\audio-sync.local.example)"
    }
    $full = (Resolve-Path -LiteralPath $SettingsPath).Path
    $dir = Split-Path -Parent $full
    $base = Split-Path -Leaf $full
    & git -C $dir check-ignore -q -- $base 2>$null
    if ($LASTEXITCODE -ne 0) { Die "settings file is not git-ignored (git check-ignore failed): $full" }
    $script:S = @{}
    foreach ($raw in [IO.File]::ReadAllLines($full)) {
        $line = $raw.Trim()
        if ($line -eq '' -or $line.StartsWith('#') -or -not $line.Contains('=')) { continue }
        $i = $line.IndexOf('=')
        $script:S[$line.Substring(0, $i).Trim()] = $line.Substring($i + 1).Trim()
    }
    foreach ($k in 'win_remote', 'win_local_root', 'audio_folder', 'art_folder') {
        if (-not $script:S.ContainsKey($k) -or [string]::IsNullOrWhiteSpace($script:S[$k])) {
            Die "settings key missing or empty: $k (in $full)"
        }
    }
    if (-not $script:S.ContainsKey('computer_label') -or [string]::IsNullOrWhiteSpace($script:S['computer_label'])) {
        $script:S['computer_label'] = 'this computer'
    }
    $script:S['win_remote'] = $script:S['win_remote'].TrimEnd('\')
    $script:S['win_local_root'] = $script:S['win_local_root'].TrimEnd('\')
}

function Check-Remote {
    if (-not (Test-Path -LiteralPath $script:S['win_remote'] -PathType Container)) {
        Die 'the NAS folder is not reachable: is the share available? (win_remote in the settings file)'
    }
}

# ---------------------------------------------------------------- hashing
function Get-Tree([string]$dir) {
    # relative paths (with /) of the files to hash: not SHA256SUMS, not .sync-backup\, not work\
    $root = (Resolve-Path -LiteralPath $dir).Path.TrimEnd('\')
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($f in Get-ChildItem -LiteralPath $root -Recurse -File -Force) {
        $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/')
        $parts = $rel.Split('/')
        if ($parts[0] -eq 'SHA256SUMS' -and $parts.Count -eq 1) { continue }
        $skip = $false
        for ($n = 0; $n -lt $parts.Count - 1; $n++) { if ($parts[$n] -eq '.sync-backup' -or $parts[$n] -eq 'work') { $skip = $true } }
        if (-not $skip) { $out.Add($rel) }
    }
    $arr = $out.ToArray()
    [Array]::Sort($arr, [StringComparer]::Ordinal)
    return , $arr
}

function Get-Sums([string]$dir) {
    $root = (Resolve-Path -LiteralPath $dir).Path.TrimEnd('\')
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($rel in (Get-Tree $dir)) {
        $h = (Get-FileHash -LiteralPath (Join-Path $root ($rel.Replace('/', '\'))) -Algorithm SHA256).Hash.ToLowerInvariant()
        $lines.Add("$h  $rel")
    }
    return , $lines.ToArray()
}

function Write-Sums([string]$dir) {
    $label = $script:S['computer_label']
    $head = '# ' + $label + ' ' + (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
    $body = @($head) + (Get-Sums $dir)
    $path = Join-Path (Resolve-Path -LiteralPath $dir).Path 'SHA256SUMS'
    if (Test-Path -LiteralPath $path -PathType Leaf) {
        $bd = Join-Path (Join-Path (Split-Path -Parent $path) '.sync-backup') $Stamp
        New-Item -ItemType Directory -Force -Path $bd | Out-Null
        Copy-Item -LiteralPath $path -Destination (Join-Path $bd 'SHA256SUMS') -Force
    }
    [IO.File]::WriteAllText($path, (($body -join "`n") + "`n"), $Utf8NoBom)
}

# ---------------------------------------------------------------- robocopy
function Run-Robocopy([string[]]$rcArgs) {
    $o = & robocopy @rcArgs
    $code = $LASTEXITCODE
    if ($code -ge 8) { Die "robocopy failed with code $code" }
    return $o
}

function Copy-Pair([string]$from, [string]$to) {
    if (-not (Test-Path -LiteralPath $to -PathType Container)) {
        if ($DryRun) { Write-Host "would create $to and copy everything"; return }
        New-Item -ItemType Directory -Force -Path $to | Out-Null
    }
    $mastersFrom = Join-Path $from 'masters'
    $mastersTo = Join-Path $to 'masters'
    $xd = @('.sync-backup', 'work', $mastersFrom)
    # One switch list for the listing pass and the copy pass, so both decide "newer" the same way (/FFT included).
    $common = @('/E', '/XO', '/FFT', '/XD') + $xd + @('/XF', 'SHA256SUMS')

    # Listing pass: which files would be overwritten? Keep the old copy first (never in a dry run).
    $listing = Run-Robocopy (@($from, $to) + $common + @('/L', '/NJH', '/NJS', '/NDL', '/NC', '/NS', '/FP'))
    $fromRoot = $from.TrimEnd('\') + '\'
    foreach ($ln in $listing) {
        $p = "$ln".Trim()
        if (-not $p.StartsWith($fromRoot, [StringComparison]::OrdinalIgnoreCase)) { continue }
        $rel = $p.Substring($fromRoot.Length)
        $dest = Join-Path $to $rel
        if (Test-Path -LiteralPath $dest -PathType Leaf) {
            if ($DryRun) { Write-Host "would overwrite (old copy kept): $rel"; continue }
            $bak = Join-Path (Join-Path (Join-Path $to '.sync-backup') $Stamp) $rel
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $bak) | Out-Null
            Copy-Item -LiteralPath $dest -Destination $bak -Force
        } elseif ($DryRun) { Write-Host "would copy new: $rel" }
    }
    if (-not $DryRun) {
        Run-Robocopy (@($from, $to) + $common + @('/R:2', '/W:5', '/NP', '/NJH', '/NJS', '/NDL')) | Out-Null
    }

    # masters\: new files only, never overwritten
    if (Test-Path -LiteralPath $mastersFrom -PathType Container) {
        $m = @($mastersFrom, $mastersTo, '/E', '/XC', '/XN', '/XO', '/R:2', '/W:5', '/FFT', '/NP', '/NJH', '/NJS', '/NDL', '/XD', '.sync-backup')
        if ($DryRun) { $m += '/L' }
        $o = Run-Robocopy $m
        if ($DryRun) { $o | Where-Object { "$_".Trim() } | ForEach-Object { Write-Host "masters: $_" } }
    }
}

function Push-Sums([string]$localDir, [string]$remoteDir) {
    Write-Sums $localDir
    $nasSums = Join-Path $remoteDir 'SHA256SUMS'
    if (Test-Path -LiteralPath $nasSums -PathType Leaf) {
        $bd = Join-Path (Join-Path $remoteDir '.sync-backup') $Stamp
        New-Item -ItemType Directory -Force -Path $bd | Out-Null
        Copy-Item -LiteralPath $nasSums -Destination (Join-Path $bd 'SHA256SUMS') -Force
    }
    Copy-Item -LiteralPath (Join-Path $localDir 'SHA256SUMS') -Destination $nasSums -Force
}

function Status-Pair([string]$localDir, [string]$remoteDir) {
    $here = @{}
    if (Test-Path -LiteralPath $localDir -PathType Container) {
        foreach ($l in (Get-Sums $localDir)) { $here[$l.Substring(66)] = $l.Substring(0, 64) }
    }
    $nas = @{}
    $nasFile = Join-Path $remoteDir 'SHA256SUMS'
    if (Test-Path -LiteralPath $nasFile -PathType Leaf) {
        $rows = [IO.File]::ReadAllLines($nasFile)
        if ($rows.Count -gt 0 -and $rows[0].StartsWith('# ')) { Write-Host ('  NAS list written by: ' + $rows[0].Substring(2)) }
        foreach ($l in $rows) { if ($l.Length -gt 66 -and -not $l.StartsWith('#')) { $nas[$l.Substring(66)] = $l.Substring(0, 64) } }
    } else { Write-Host ('  (the NAS has no SHA256SUMS for ' + (Split-Path -Leaf $remoteDir) + '; run push first)') }
    $report = New-Object System.Collections.Generic.List[string]
    foreach ($p in $nas.Keys) {
        if (-not $here.ContainsKey($p)) { $report.Add("  only on the NAS: $p") }
        elseif ($here[$p] -ne $nas[$p]) { $report.Add("  differ: $p") }
    }
    foreach ($p in $here.Keys) { if (-not $nas.ContainsKey($p)) { $report.Add("  only here: $p") } }
    $arr = $report.ToArray(); [Array]::Sort($arr, [StringComparer]::Ordinal)
    $arr | ForEach-Object { Write-Host $_ }
    if ($Write -and (Test-Path -LiteralPath $localDir -PathType Container)) { Write-Sums $localDir; Write-Host "  wrote $localDir\SHA256SUMS" }
}

function One-Pair([string]$act, [string]$l, [string]$r) {
    Write-Host "== ${act}: $l  <->  $r"
    switch ($act) {
        'push' {
            if (-not (Test-Path -LiteralPath $l -PathType Container)) { Die "nothing to push, local folder missing: $l" }
            Copy-Pair $l $r
            if (-not $DryRun) { Push-Sums $l $r }
        }
        'pull' {
            if (-not (Test-Path -LiteralPath $r -PathType Container)) { Die "nothing to pull, the NAS folder is missing: $r" }
            Copy-Pair $r $l
        }
        'status' { Status-Pair $l $r }
    }
}

function Run-Pairs([string]$act, [string]$kind) {
    if ($kind -eq 'audio') {
        One-Pair $act (Join-Path $script:S['win_local_root'] $script:S['audio_folder']) (Join-Path $script:S['win_remote'] $script:S['audio_folder'])
        return
    }
    $names = @()
    if ($act -eq 'pull') {
        $base = Join-Path $script:S['win_remote'] $script:S['art_folder']
        if (Test-Path -LiteralPath $base -PathType Container) {
            $names = @(Get-ChildItem -LiteralPath $base -Directory -Filter '*-inbox' | ForEach-Object { $_.Name })
        }
    } else {
        $b = Join-Path $Repo 'build'
        if (Test-Path -LiteralPath $b -PathType Container) {
            $names = @(Get-ChildItem -LiteralPath $b -Directory -Filter '*-inbox' | ForEach-Object { $_.Name })
        }
    }
    if ($names.Count -eq 0) { Write-Host "no art inbox folders to $act"; return }
    foreach ($n in $names) {
        One-Pair $act (Join-Path (Join-Path $Repo 'build') $n) (Join-Path (Join-Path $script:S['win_remote'] $script:S['art_folder']) $n)
    }
}

# ---------------------------------------------------------------- self-test (temp folder, no network, no real NAS)
function Invoke-Selftest {
    $T = Join-Path ([IO.Path]::GetTempPath()) ('audio-sync-selftest-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory -Force -Path $T | Out-Null
    $script:pass = 0; $script:fail = 0
    try {
        Write-Host "audio-sync selftest in $T"
        $L = Join-Path $T 'local'; $N = Join-Path $T 'nas'; $R = Join-Path $T 'repo'; $A = 'audio-audition'
        $la = Join-Path $L $A; $na = Join-Path $N $A
        New-Item -ItemType Directory -Force -Path (Join-Path $la 'masters'), $N, (Join-Path $R 'build\test-inbox') | Out-Null
        & git -C $R init -q
        [IO.File]::WriteAllText((Join-Path $R '.gitignore'), "audio-sync.local*`n", $Utf8NoBom)
        $S1 = Join-Path $R 'audio-sync.local'
        $set = "# selftest settings`n   # indented comment with = and #`nwin_remote=$N`nwin_local_root=$L`naudio_folder=$A`nart_folder=art-drafts`n  computer_label=selftest box #1`n"
        [IO.File]::WriteAllText($S1, $set, $Utf8NoBom)
        $env:AUDIO_SYNC_SETTINGS = $S1; $env:AUDIO_SYNC_REPO = $R
        $exe = (Get-Process -Id $PID).Path

        function Check([string]$name, [bool]$cond) {
            if ($cond) { Write-Host "PASS  $name"; $script:pass++ } else { Write-Host "FAIL  $name"; $script:fail++ }
        }
        function RunSync([string[]]$a) { & $exe -NoProfile -File $SelfPath @a | Out-Null; return $LASTEXITCODE }
        function Put([string]$p, [string]$text) {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $p) | Out-Null
            [IO.File]::WriteAllText($p, $text, $Utf8NoBom)
        }
        function Get-Text([string]$p) { if (Test-Path -LiteralPath $p) { return [IO.File]::ReadAllText($p) } else { return '' } }
        function Age([string]$p) { (Get-Item -LiteralPath $p).LastWriteTime = [datetime]'2020-01-01' }
        function Snap {
            $items = Get-ChildItem -LiteralPath $T -Recurse -Force | Where-Object { $_.FullName -notlike (Join-Path $R '*') } | Sort-Object FullName
            ($items | ForEach-Object {
                    if ($_.PSIsContainer) { $_.FullName } else { $_.FullName + ' ' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
                }) -join "`n"
        }
        function Has-Text([string]$dir, [string]$text) {
            if (-not (Test-Path -LiteralPath $dir)) { return $false }
            foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Force) { if ((Get-Text $f.FullName).Contains($text)) { return $true } }
            return $false
        }

        # 1 push copies a new file
        Put "$la\new.wav" 'new local'
        RunSync @('push', 'audio') | Out-Null
        Check 'push copies a new file' ((Get-Text "$na\new.wav") -eq 'new local')

        # 2 a file only on the NAS survives push
        Put "$na\nasonly.wav" 'nas only'
        RunSync @('push', 'audio') | Out-Null
        Check 'push never deletes: NAS-only file survives' (Test-Path "$na\nasonly.wav")

        # 3 newer local overwrites, old copy kept
        Put "$na\song.wav" 'old nas version'; Age "$na\song.wav"
        Put "$la\song.wav" 'new local version'
        RunSync @('push', 'audio') | Out-Null
        Check 'push: newer local file overwrites the NAS copy' ((Get-Text "$na\song.wav") -eq 'new local version')
        Check 'push: the overwritten NAS copy is under .sync-backup\' (Has-Text "$na\.sync-backup" 'old nas version')

        # 4 masters never overwritten
        Put "$na\masters\m.wav" 'master v1'; Age "$na\masters\m.wav"
        Put "$la\masters\m.wav" 'master v2 (changed, newer)'
        Put "$la\masters\m2.wav" 'master new file'
        RunSync @('push', 'audio') | Out-Null
        Check 'push: a changed file under masters\ is NOT overwritten' ((Get-Text "$na\masters\m.wav") -eq 'master v1')
        Check 'push: a new file under masters\ is copied' (Test-Path "$na\masters\m2.wav")

        # 5 SHA256SUMS (same byte format as shasum: verified here by recomputing; also run `shasum -a 256 -c` where available)
        $sumLines = [IO.File]::ReadAllLines("$la\SHA256SUMS")
        $okSums = $sumLines.Count -gt 1
        foreach ($l in $sumLines | Select-Object -Skip 1) {
            if ($l -notmatch '^[0-9a-f]{64}  [^\\]+$') { $okSums = $false; continue }
            $rel = $l.Substring(66).Replace('/', '\')
            if ((Get-FileHash -LiteralPath (Join-Path $la $rel) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $l.Substring(0, 64)) { $okSums = $false }
        }
        Check 'SHA256SUMS lines match the files (format: 64 hex, two spaces, relative path with /)' $okSums
        Check 'SHA256SUMS copy on the NAS is the same file' ((Get-FileHash "$la\SHA256SUMS").Hash -eq (Get-FileHash "$na\SHA256SUMS").Hash)
        Check "SHA256SUMS first line is '# <label> <UTC time>' (label keeps its # after the first =; an indented # line is skipped)" ($sumLines[0] -match '^# selftest box #1 \d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$')
        Check 'SHA256SUMS lists no .sync-backup\ or SHA256SUMS entries' (-not ($sumLines -match 'sync-backup|SHA256SUMS'))
        Check 'SHA256SUMS has no CR bytes (LF only)' (-not ([IO.File]::ReadAllText("$la\SHA256SUMS")).Contains("`r"))

        Check 'SHA256SUMS: the previous one is kept under .sync-backup\ (local)' ((@(Get-ChildItem -LiteralPath "$la\.sync-backup" -Recurse -Filter SHA256SUMS -ErrorAction SilentlyContinue)).Count -gt 0)
        Check 'SHA256SUMS: the previous one is kept under .sync-backup\ (NAS)' ((@(Get-ChildItem -LiteralPath "$na\.sync-backup" -Recurse -Filter SHA256SUMS -ErrorAction SilentlyContinue)).Count -gt 0)

        # 6 pull
        Put "$la\localonly.wav" 'only here'
        Put "$na\fromnas.wav" 'from nas'
        Put "$na\song.wav" 'nas newer'; Put "$la\song.wav" 'local older'; Age "$la\song.wav"
        Put "$la\masters\m.wav" 'master local'; Age "$la\masters\m.wav"; Put "$na\masters\m.wav" 'master nas newer'
        RunSync @('pull', 'audio') | Out-Null
        Check 'pull copies a NAS file here' (Test-Path "$la\fromnas.wav")
        Check 'pull never deletes: local-only file survives' (Test-Path "$la\localonly.wav")
        Check 'pull: newer NAS file overwrites, old copy under .sync-backup\' (((Get-Text "$la\song.wav") -eq 'nas newer') -and (Has-Text "$la\.sync-backup" 'local older'))
        Check 'pull: a changed file under masters\ is NOT overwritten' ((Get-Text "$la\masters\m.wav") -eq 'master local')

        # 7 settings errors
        $nokey = Join-Path $R 'audio-sync.local-nokey'
        [IO.File]::WriteAllText($nokey, (($set -split "`n" | Where-Object { $_ -notmatch '^art_folder=' }) -join "`n"), $Utf8NoBom)
        $env:AUDIO_SYNC_SETTINGS = $nokey
        Check 'missing settings key exits 1' ((RunSync @('push', 'audio')) -eq 1)
        $plain = Join-Path $R 'plain.conf'; [IO.File]::WriteAllText($plain, $set, $Utf8NoBom)
        $env:AUDIO_SYNC_SETTINGS = $plain
        Check 'settings file that is not git-ignored exits 1' ((RunSync @('push', 'audio')) -eq 1)
        New-Item -ItemType Directory -Force -Path (Join-Path $T 'norepo') | Out-Null
        $outside = Join-Path $T 'norepo\audio-sync.local'; [IO.File]::WriteAllText($outside, $set, $Utf8NoBom)
        $env:AUDIO_SYNC_SETTINGS = $outside
        Check 'settings file outside any git repository exits 1' ((RunSync @('push', 'audio')) -eq 1)
        $env:AUDIO_SYNC_SETTINGS = Join-Path $T 'nothing.local'
        Check 'missing settings file exits 1' ((RunSync @('push', 'audio')) -eq 1)
        $env:AUDIO_SYNC_SETTINGS = $S1

        # 8 dry run changes nothing
        Put "$la\dry-new.wav" 'dry new'
        Put "$na\song.wav" 'dry old nas'; Age "$na\song.wav"; Put "$la\song.wav" 'dry newer local'
        $before = Snap
        RunSync @('push', 'audio', '-DryRun') | Out-Null; RunSync @('pull', 'audio', '-DryRun') | Out-Null
        $after = Snap
        Check '-DryRun changes nothing (hash of both trees before and after)' ($before -eq $after)

        # 9 status
        $before = Snap
        $st = (& $exe -NoProfile -File $SelfPath status audio) -join "`n"
        $after = Snap
        Check 'status copies nothing' ($before -eq $after)
        Check 'status reports a file only here' ($st.Contains('only here: dry-new.wav'))

        # 10 art
        Put "$R\build\test-inbox\d.png" 'draft'
        RunSync @('push', 'art') | Out-Null
        Check 'art push: build\*-inbox goes to <nas>\art-drafts\<inbox name>\' (Test-Path "$N\art-drafts\test-inbox\d.png")
        Check 'art push: SHA256SUMS written' (Test-Path "$N\art-drafts\test-inbox\SHA256SUMS")

        # 11 no destructive robocopy switch in this script (pattern built from pieces so this line does not match itself)
        $bad = '/' + 'MIR|/' + 'PURGE|/' + 'MOV\b|/' + 'MOVE\b'
        $code = [IO.File]::ReadAllLines($SelfPath) | Where-Object { $_.TrimStart() -notmatch '^#' -and $_ -notmatch 'bad = ' }
        Check 'script contains no mirror, purge or move switches' (-not ($code -match $bad))

        Write-Host "selftest: $($script:pass) passed, $($script:fail) failed"
    } finally {
        Remove-Item -LiteralPath $T -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item Env:AUDIO_SYNC_SETTINGS -ErrorAction SilentlyContinue
        Remove-Item Env:AUDIO_SYNC_REPO -ErrorAction SilentlyContinue
    }
    if ($script:fail -ne 0) { exit 1 }
    exit 0
}

# ---------------------------------------------------------------- main
if ($Action -eq 'selftest') { Invoke-Selftest }
if ($Action -notin 'pull', 'push', 'status') { Usage }
if ($Kind -notin 'audio', 'art') { Usage }
Load-Settings
Check-Remote
Run-Pairs $Action $Kind
exit 0
