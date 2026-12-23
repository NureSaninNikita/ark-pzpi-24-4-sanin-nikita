@echo off
cd /d "%~dp0"
docker info >nul 2>&1 || (echo Start Docker Desktop first. & pause & exit /b 1)
if not exist .env (
  powershell.exe -NoProfile -Command "@(('DB_PASSWORD='+[guid]::NewGuid().ToString('N')), ('ADMIN_PASSWORD='+[guid]::NewGuid().ToString('N').Substring(0,16))) | Set-Content -Encoding ascii .env"
)
docker compose up -d --build || (pause & exit /b 1)
powershell.exe -NoProfile -Command "foreach($i in 1..60){try{if((Invoke-RestMethod http://127.0.0.1:5085/health -TimeoutSec 2).status -eq 'ready'){exit 0}}catch{}; Start-Sleep 2};exit 1"
if errorlevel 1 (
 docker compose logs --tail 25 api
 pause
 exit /b 1
)
start "" http://127.0.0.1:5085/shift.html
echo Ready. Login: admin. Open .env in Notepad for ADMIN_PASSWORD.
pause
