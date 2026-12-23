# Restores the clean Runes of Magic databases into SQL Server (Express by default).
# Safe by default: a database that already exists is SKIPPED, never overwritten. Use -Overwrite to replace.
param([string]$Instance = '', [string]$Prefix = '', [switch]$Overwrite)
$ErrorActionPreference = 'Stop'
# No instance given: use whatever SQL Server instance is installed (SQLEXPRESS first, then the default one).
if (-not $Instance) {
    $names = @((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL' -ErrorAction SilentlyContinue).PSObject.Properties | Where-Object Name -notmatch '^PS' | ForEach-Object Name)
    $pick = if ($names -contains 'SQLEXPRESS') { 'SQLEXPRESS' } elseif ($names -contains 'MSSQLSERVER') { 'MSSQLSERVER' } elseif ($names) { $names[0] } else { 'SQLEXPRESS' }
    $Instance = if ($pick -eq 'MSSQLSERVER') { '.' } else { ".\$pick" }
    Write-Host "SQL Server instance: $Instance"
}
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$sqlcmd = (Get-Command sqlcmd -ErrorAction SilentlyContinue).Source
if (-not $sqlcmd) { Write-Host 'sqlcmd not found. Install SQL Server Express (and its command-line tools) first.' -ForegroundColor Red; exit 1 }
function Q($q) { & $sqlcmd -S $Instance -E -b -h -1 -W -Q "SET NOCOUNT ON; $q" 2>&1 }
$map = [ordered]@{ 'ROM_Account.bak' = 'ROM_Account'; 'ROM_World.bak' = 'ROM_World'; 'ROM_Global.bak' = 'ROM_GlobalDB'
                   'ROM_Import.bak' = 'ROM_ImportDB'; 'ROM_WorldLog.bak' = 'ROM_WorldLog'; 'ObjectEdit.bak' = 'ObjectData' }
$dataDir = (Q "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(260))" | Select-Object -First 1).Trim()
if (-not (Test-Path $dataDir)) { Write-Host "Cannot reach SQL Server instance $Instance. Is the service running?" -ForegroundColor Red; exit 1 }
foreach ($bak in $map.Keys) {
    $file = Join-Path $here "databases\$bak"; if (-not (Test-Path $file)) { continue }
    $db = $Prefix + $map[$bak]
    $exists = (Q "SELECT COUNT(*) FROM sys.databases WHERE name = N'$db'" | Select-Object -First 1).Trim() -ne '0'
    if ($exists -and -not $Overwrite) { Write-Host "SKIP  $db already exists (use -Overwrite to replace it)" -ForegroundColor Yellow; continue }
    $moves = @(); $i = 0
    $list = & $sqlcmd -S $Instance -E -b -s '|' -W -h -1 -Q "SET NOCOUNT ON; RESTORE FILELISTONLY FROM DISK = N'$file'" 2>&1
    foreach ($line in $list) { $p = $line -split '\|'; if ($p.Count -lt 3) { continue }
        $ext = if ($p[2] -eq 'L') { 'ldf' } else { 'mdf' }; $i++
        $moves += "MOVE N'$($p[0])' TO N'$dataDir$db`_$i.$ext'" }
    Write-Host "Restoring $db from $bak ..." -NoNewline
    $with = ($moves -join ', ') + $(if ($Overwrite) { ', REPLACE' } else { '' })
    $out = & $sqlcmd -S $Instance -E -b -Q "RESTORE DATABASE [$db] FROM DISK = N'$file' WITH $with" 2>&1
    if ($LASTEXITCODE -ne 0) { Write-Host ' FAILED' -ForegroundColor Red; $out | Select-Object -Last 3; } else { Write-Host ' ok' -ForegroundColor Green }
}
Write-Host "`nDone. The SQL login the server uses (romuser) is created as in Mupu's server guide." 
