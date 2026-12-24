# One-click installer for the Runes of Magic patch packages (client or server).
# Copies this package's Resource\ and Server\ folders over your game folder, after backing up what it replaces.
param([string]$GameFolder)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
function Say($t, $c = 'White') { Write-Host $t -ForegroundColor $c }

if (-not $GameFolder) {
    # No drive or folder is assumed. If the package was unzipped inside the game folder, offer that; otherwise the user chooses.
    $guess = @((Split-Path -Parent $here), (Split-Path -Parent (Split-Path -Parent $here))) | Where-Object { $_ -and (Test-Path "$_\Resource\Client.exe") } | Select-Object -First 1
    Add-Type -AssemblyName System.Windows.Forms
    $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
    $dlg.Description = 'Where is your Runes of Magic installed? Select the folder that contains the Resource folder.'
    if ($guess) { $dlg.SelectedPath = $guess }
    if ($dlg.ShowDialog() -ne 'OK') { Say 'Cancelled.' Yellow; exit 1 }
    $GameFolder = $dlg.SelectedPath
}
$GameFolder = $GameFolder.TrimEnd('\')
if (-not (Test-Path "$GameFolder\Resource")) { Say "This is not a Runes of Magic folder (no Resource folder in $GameFolder)." Red; exit 1 }

$sources = @('Resource', 'Server') | Where-Object { Test-Path "$here\$_" }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = "$GameFolder\_patch-backup\$stamp"
$added = New-Object System.Collections.Generic.List[string]
$count = 0
# Keep the language your client already had: RuneDev.ini is replaced below.
$dev = "$GameFolder\Resource\RuneDev.ini"
$lang = if (Test-Path $dev) { ((Get-Content $dev) -match '^\s*Language\s*=' | Select-Object -First 1) -replace '^[^=]*=\s*', '' }
foreach ($top in $sources) {
    if ($top -eq 'Server' -and -not (Test-Path "$GameFolder\Server")) { New-Item -ItemType Directory "$GameFolder\Server" | Out-Null }
    Get-ChildItem "$here\$top" -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($here.Length + 1)
        $dest = Join-Path $GameFolder $rel
        if (Test-Path $dest) {
            $b = Join-Path $backup $rel; New-Item -ItemType Directory -Force (Split-Path $b) | Out-Null
            Copy-Item $dest $b -Force
        } else { $added.Add($rel) }
        New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
        Copy-Item $_.FullName $dest -Force; $count++
    }
}
New-Item -ItemType Directory -Force $backup | Out-Null
$added | Set-Content "$backup\_added.txt" -Encoding UTF8

# The server process list ships with a placeholder; fill in where YOUR game folder is.
$xml = "$GameFolder\Server\Controller\RAServerController.xml"
if (Test-Path $xml) { (Get-Content $xml -Raw) -replace [regex]::Escape('{GAME_FOLDER}'), $GameFolder | Set-Content $xml -NoNewline -Encoding UTF8 }

if ($lang -and $lang.Trim() -and (Test-Path "$here\Resource\RuneDev.ini")) {
    (Get-Content $dev -Raw) -replace '(?m)^(\s*Language\s*=)[^\r\n]*', ('${1}' + $lang.Trim()) | Set-Content $dev -NoNewline -Encoding ASCII
}

# Graphics: DLAA needs an NVIDIA RTX card. Without one, switch it off so the game starts normally.
$cfg = "$GameFolder\Resource\client.config.ini"
if ((Test-Path "$here\Resource\nvngx_dlss.dll") -and (Test-Path $cfg)) {
    $gpu = (Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name) -join ', '
    if ($gpu -notmatch 'RTX') {
        (Get-Content $cfg -Raw) -replace 'dlss=1', 'dlss=0' | Set-Content $cfg -NoNewline
        Say "No NVIDIA RTX card found ($gpu): DLAA switched off (dlss=0). Everything else works." Yellow
    }
}
Say "Done: $count files installed in $GameFolder" Green
Say "Backup of replaced files: $backup  (run UNINSTALL.bat to go back)" Green
