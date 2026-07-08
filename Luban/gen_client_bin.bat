@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "PROJECT_ROOT=%%~fI"

set "LUBAN_DLL=%SCRIPT_DIR%Tools\Luban\Luban.dll"
set "CONF_ROOT=%SCRIPT_DIR%Config"

set "OUTPUT_CODE_PATH=addons\game_framework\generated\config"
set "OUTPUT_DATA_PATH=addons\game_framework\generated\config\bin"
set "OUTPUT_CODE_RES_PATH=res://addons/game_framework/generated/config/"
set "OUTPUT_DATA_RES_PATH=res://addons/game_framework/generated/config/bin/"
set "OUTPUT_CODE_DIR=%PROJECT_ROOT%\%OUTPUT_CODE_PATH%"
set "OUTPUT_DATA_DIR=%PROJECT_ROOT%\%OUTPUT_DATA_PATH%"

if "%~1"=="--dry-run" goto print_paths
if "%~1"=="--print-paths" goto print_paths

if not exist "%LUBAN_DLL%" (
    echo Luban tool missing: %LUBAN_DLL% 1>&2
    exit /b 1
)

if not exist "%OUTPUT_CODE_DIR%" mkdir "%OUTPUT_CODE_DIR%"
if not exist "%OUTPUT_DATA_DIR%" mkdir "%OUTPUT_DATA_DIR%"

dotnet "%LUBAN_DLL%" ^
    --conf "%CONF_ROOT%\luban.conf" ^
    -t client ^
    -c cs-bin ^
    -d bin ^
    -x outputDataDir="%OUTPUT_DATA_DIR%" ^
    -x outputCodeDir="%OUTPUT_CODE_DIR%" ^
    -x pathValidator.rootDir="%PROJECT_ROOT%" ^
    -x l10n.provider=default ^
    -x l10n.textFile.path="%CONF_ROOT%\Datas\l10n\Localization.xlsx" ^
    -x l10n.textFile.keyFieldName=key
exit /b %ERRORLEVEL%

:print_paths
echo outputCodePath=%OUTPUT_CODE_PATH%
echo outputDataPath=%OUTPUT_DATA_PATH%
echo outputCodeResPath=%OUTPUT_CODE_RES_PATH%
echo outputDataResPath=%OUTPUT_DATA_RES_PATH%
exit /b 0
