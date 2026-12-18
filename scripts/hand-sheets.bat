@echo off
rem Hand sheets: films the hero's 3D model in every key of the moves you name and puts one picture per move, each key with
rem its hands' form and wrist angles, in pose-shots\hands, then opens that folder. Edit the hand_r / hand_l rows in
rem game\data\poses.csv (the "hand" column and the angles; the forms are in game\data\hands.csv), then run this again.
rem   scripts\hand-sheets.bat                          every move and state
rem   scripts\hand-sheets.bat fengxue luohan_quan_1    just these moves (a technique id, a category such as waigong, or states)
setlocal
cd /d "%~dp0.."
if "%GODOT%"=="" set GODOT=godot
set KEYS=
for /f "delims=" %%k in ('python -I scripts\hand_sheets.py --keys %*') do set "KEYS=%%k"
if "%KEYS%"=="" goto :fail
dotnet build game\Shaolin36.csproj -v quiet -nologo || goto :fail
if exist "%CD%\pose-shots\model" rmdir /s /q "%CD%\pose-shots\model"
"%GODOT%" --path game -- --pose-shots "%CD%\pose-shots\model" %KEYS% --model
python -I scripts\hand_sheets.py "%CD%\pose-shots\model" "%CD%\pose-shots\hands" %* || goto :fail
start "" "%CD%\pose-shots\hands"
goto :eof
:fail
echo Something went wrong: see the lines above.
pause
exit /b 1
