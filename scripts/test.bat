@echo off
rem Runs every check Claude Code runs: data check, the core rule tests and the brand check.
setlocal
cd /d "%~dp0.."
dotnet run --project tools\DataCheck -- game\data || goto :fail
dotnet test Shaolin36.sln -nologo || goto :fail
python scripts\brand_check.py || goto :fail
echo.
echo All checks passed.
pause
exit /b 0
:fail
echo.
echo A check failed. See above.
pause
exit /b 1
