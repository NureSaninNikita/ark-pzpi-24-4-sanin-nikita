@echo off
cd /d "%~dp0"
docker run --rm -v "%cd%:/export" gradle:8.9-jdk17 sh -c "mkdir /tmp/w && cd /tmp/w && touch settings.gradle && gradle wrapper --gradle-version 8.9 && cp -r gradle gradlew gradlew.bat /export/"
if errorlevel 1 (echo Gradle wrapper failed) else (echo Open Android folder in Android Studio)
pause
