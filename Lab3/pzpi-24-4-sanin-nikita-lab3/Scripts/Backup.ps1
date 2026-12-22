param([string]$User='root')
$ErrorActionPreference='Stop'
$folder=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'ShelterCareBackups'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$file=Join-Path $folder ("sheltercare_lab3_"+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')+".sql")
& mysqldump.exe -h 127.0.0.1 -P 3306 -u $User -p --single-transaction --no-tablespaces --set-gtid-purged=OFF --default-character-set=utf8mb4 "--result-file=$file" sheltercare_lab3
if ($LASTEXITCODE -ne 0) { throw 'Backup failed. Do not use the incomplete dump.' }
Write-Output $file
