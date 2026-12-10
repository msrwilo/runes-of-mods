# Puts back the files saved by install.ps1 and removes the ones the patch added.
param([string]$GameFolder)
$ErrorActionPreference = 'Stop'
if (-not $GameFolder) {
    Add-Type -AssemblyName System.Windows.Forms
    $dlg = New-Object System.Windows.Forms.FolderBrowserDialog; $dlg.Description = 'Select your Runes of Magic folder'
    if ($dlg.ShowDialog() -ne 'OK') { exit 1 }; $GameFolder = $dlg.SelectedPath
}
$GameFolder = $GameFolder.TrimEnd('\')
$last = Get-ChildItem "$GameFolder\_patch-backup" -Directory -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -Last 1
if (-not $last) { Write-Host 'No backup found: nothing to undo.' -ForegroundColor Yellow; exit 1 }
$b = $last.FullName
Get-ChildItem $b -Recurse -File | Where-Object Name -ne '_added.txt' | ForEach-Object {
    $rel = $_.FullName.Substring($b.Length + 1); Copy-Item $_.FullName (Join-Path $GameFolder $rel) -Force
}
if (Test-Path "$b\_added.txt") { Get-Content "$b\_added.txt" | Where-Object { $_ } | ForEach-Object { $f = Join-Path $GameFolder $_; if (Test-Path $f) { Remove-Item $f -Force } } }
Write-Host "Restored from $b" -ForegroundColor Green
