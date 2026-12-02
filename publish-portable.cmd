@echo off
cd /d "%~dp0"
set VER=2.3.0-rc2
set OUT=%~dp0dist\Ermis-%VER%-portable
echo Publishing... > publish-log.txt
if exist "%OUT%" rmdir /s /q "%OUT%"
dotnet publish StudentCards.csproj -c Release -r win-x64 -p:Portable=true -o "%OUT%" -nologo >> publish-log.txt 2>&1
if errorlevel 1 goto end
copy /y README.md "%OUT%\README.md" >nul
copy /y CHANGELOG.md "%OUT%\CHANGELOG.md" >nul
copy /y MANUAL.md "%OUT%\MANUAL.md" >nul
if exist "%~dp0dist\Ermis-%VER%-portable.zip" del "%~dp0dist\Ermis-%VER%-portable.zip"
powershell -NoProfile -Command "Compress-Archive -Path \"%OUT%\*\" -DestinationPath \"%~dp0dist\Ermis-%VER%-portable.zip\"" >> publish-log.txt 2>&1
:end
echo EXITCODE=%ERRORLEVEL% >> publish-log.txt
