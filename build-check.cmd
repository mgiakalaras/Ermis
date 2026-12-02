@echo off
cd /d "%~dp0"
echo Building... > build-log.txt
dotnet --version >> build-log.txt 2>&1
dotnet build StudentCards.csproj -c Release -o "%~dp0v2.3.0-rc2-build" -nologo >> build-log.txt 2>&1
echo EXITCODE=%ERRORLEVEL% >> build-log.txt
