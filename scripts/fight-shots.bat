@echo off
rem The visual update's pictures (docs\visual-update-plan.md): the real arena played by a script, held still at set moments
rem and filmed at 1920 x 1080, HUD and all, then checked against the brand by scripts\frame_check.py.
rem   scripts\fight-shots.bat docs\visual-update\phase-0                      every scene
rem   scripts\fight-shots.bat docs\visual-update\phase-0 fight_hit pause      just these scenes
rem   scripts\fight-shots.bat docs\visual-update\phase-3 --res 1280x720       at another size
rem The check renders (masks and so on) go into the folder's _check subfolder; the report is <folder>\frame-check.md.
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
if "%~1"=="" (
  echo Give a folder, for example: scripts\fight-shots.bat docs\visual-update\phase-0
  exit /b 1
)
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
"%GODOT%" --path game --fixed-fps 60 --audio-driver Dummy -- --fight-shots "%CD%\%~1" %2 %3 %4 %5 %6 %7 %8 %9 || goto :fail
python scripts\frame_check.py "%~1"
goto :eof
:fail
echo Something failed. See above.
exit /b 1
