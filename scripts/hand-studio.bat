@echo off
rem Hand studio: the hero's 3D model frozen in a key of a move, so you can shape each hand (fist, palm, sword fingers, claw
rem or every finger joint) and turn the wrist with the mouse, keys or a gamepad. The panel shows the numbers; Save writes
rem them into game\data\poses.csv (and hands.csv for a new shape). Controls are listed at the bottom of the panel.
rem Replay (the bar top left, or Space): the whole move on the model as the game plays it, with your unsaved edits, at
rem 1x, 1/2, 1/4 or 0.1x speed, paused and stepped frame by frame (, and .), with the opponent as a stick figure (O).
rem Look (the two buttons beside the title, or G): 新 Game, the model as the game draws him now, or 旧 Old, the shaded look
rem from before the visual update. It only changes what you see, never what is saved.
rem A, B and C beside them are the hero's three trial looks (docs\visual-update\hero-rework).
rem   scripts\hand-studio.bat                          starts at the stance
rem   scripts\hand-studio.bat luohan_quan_1.strike     starts at that key
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
"%GODOT%" --path game -- --hand-studio %*
goto :eof
:fail
echo Build failed. Run scripts\test.bat to see the errors.
pause
exit /b 1
