@echo off
rem Check a generated character: measurements, silhouette vs concept, hands, ink preview, review sheets.
rem Usage (from the repo root):  scripts\model-gates.bat art-source\20261207_char_zhizhu_1.glb
rem Results go to art-source\checks\<model name>\ (sheet_compare.png, sheet_look.png, sheet_checks.png).
setlocal
if "%~1"=="" (
  echo Usage: scripts\model-gates.bat ^<model.glb or .fbx^> [concept prefix]
  exit /b 1
)
set "CONCEPT=%~2"
if "%CONCEPT%"=="" set "CONCEPT=art-source\concept\20261207_concept_zhizhu"
set "OUT=art-source\checks\%~n1"
call D:\Tools\Blender\blender.cmd -b -P scripts\model_gates.py -- "%~1" "%OUT%" --concept "%CONCEPT%"
if errorlevel 1 exit /b 1
python -I scripts\model_sheet.py "%OUT%" "%CONCEPT%"
echo Sheets are in %OUT%
