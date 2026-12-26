@echo off
rem Dramatic zoom studio: the camera angles of the big moments (perfect dodge, perfect parry, perfect clash, stun break, the
rem enemy beaten, you beaten). It plays a moment over and over from the angle you pick, or from a random one as the game would,
rem at 1x, 1/2, 1/4 or 0.1x speed. Drag on the picture or move a slider and it stops in the angle so you can shape it.
rem Save writes every angle into game\data\shots.csv. In the game, F12 steps through the cameras (these angles are off at first).
rem Controls are listed under the picture.
rem   scripts\camera-studio.bat
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
"%GODOT%" --path game -- --camera-studio %*
goto :eof
:fail
echo Build failed. Run scripts\test.bat to see the errors.
pause
exit /b 1
