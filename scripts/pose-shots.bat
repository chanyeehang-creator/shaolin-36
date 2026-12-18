@echo off
rem Pose pictures: renders the stick figure's poses (game\data\poses.csv) into the pose-shots folder, then opens it.
rem Each picture shows one pose three ways: as you see an opponent, from its right, from its left.
rem   scripts\pose-shots.bat                                      every pose
rem   scripts\pose-shots.bat luohan_quan_1.windup luohan_quan_1.strike   just these
rem   scripts\pose-shots.bat huxing_quan_1                        the string in motion, one picture per frame
rem   scripts\pose-shots.bat huxing_quan_1:1                      ...stopping after the first hit
rem   scripts\pose-shots.bat tiesha_zhang/front                   a strip as you see an opponent (/left: from its left)
rem   scripts\pose-shots.bat qinggong_dash+left/front             a dash going left (forward, back, right, backleft, forwardright...)
rem   scripts\pose-shots.bat roll+back roll+forward/front         rolling up from a knockdown that way, one picture per frame
rem   scripts\pose-shots.bat stance huxing_quan_1 --model         the hero's 3D model instead of the stick figure
rem   scripts\pose-shots.bat lock --model                         the guard hand locking on to the opponent's head as you walk
rem   scripts\pose-shots.bat tells --model                        the wind-up colours on the hero, one row per colour
rem   (to check hands, scripts\hand-sheets.bat makes one labelled sheet per move from the model)
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
"%GODOT%" --path game -- --pose-shots "%CD%\pose-shots" %*
start "" "%CD%\pose-shots"
goto :eof
:fail
echo Build failed. Run scripts\test.bat to see the errors.
pause
exit /b 1
