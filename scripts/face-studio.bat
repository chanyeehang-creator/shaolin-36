@echo off
rem Face studio: basic edits to the hero's face shape (head width, crown, back of the head, forehead, cheekbones, cheeks,
rem jaw, chin) by mouse, keys or gamepad, on the 3D model in the stance. The eyes, brows, nose, mouth and ears stay as
rem drawn. Save writes the values into game\data\face.csv; the game shapes the head by them whenever it loads the model.
rem B shows the head as the model was made, to compare. Controls are listed on the panel.
rem   scripts\face-studio.bat
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
"%GODOT%" --path game -- --face-studio %*
goto :eof
:fail
echo Build failed. Run scripts\test.bat to see the errors.
pause
exit /b 1
