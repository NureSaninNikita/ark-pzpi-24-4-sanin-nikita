@echo off
cd /d "%~dp0"
echo Adds test records to the Lab5 database.
docker compose --profile test run --rm checks
if errorlevel 1 (echo CHECK FAILED) else (echo CHECK PASSED)
pause
