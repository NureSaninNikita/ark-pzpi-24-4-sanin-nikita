param([Parameter(Mandatory=$true)][string]$File,[string]$User='root')
$ErrorActionPreference='Stop'
$path=(Resolve-Path -LiteralPath $File).Path
if (!(Test-Path -LiteralPath $path -PathType Leaf) -or $path -notmatch '\.sql$') { throw 'Select a trusted SQL dump.' }
$db='sheltercare_restore_'+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')
& mysql.exe -h 127.0.0.1 -P 3306 -u $User -p -e "CREATE DATABASE $db CHARACTER SET utf8mb4"
if ($LASTEXITCODE -ne 0) { throw 'Cannot create the new database.' }
$path=$path.Replace('\','/')
& mysql.exe -h 127.0.0.1 -P 3306 -u $User -p --default-character-set=utf8mb4 $db -e "source $path"
if ($LASTEXITCODE -ne 0) { throw "Restore failed. Check $db." }
Write-Output "Restored to $db"
