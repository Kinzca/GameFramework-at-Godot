@echo off
setlocal

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "PROJECT_ROOT=%%~fI"

set "LUBAN_DLL=%PROJECT_ROOT%\.godot\gfg_tools\luban\Luban.dll"
set "CONF_ROOT=%SCRIPT_DIR%Config"

set "OUTPUT_CODE_PATH=addons\game_framework\generated\config"
set "OUTPUT_DATA_PATH=addons\game_framework\generated\config\bin"
set "OUTPUT_CODE_RES_PATH=res://addons/game_framework/generated/config/"
set "OUTPUT_DATA_RES_PATH=res://addons/game_framework/generated/config/bin/"
set "OUTPUT_CODE_DIR=%PROJECT_ROOT%\%OUTPUT_CODE_PATH%"
set "OUTPUT_DATA_DIR=%PROJECT_ROOT%\%OUTPUT_DATA_PATH%"
set "PROJECT_DEFAULT_CODE_PATH=packages\project_default\payload\generated\config"
set "PROJECT_DEFAULT_DATA_PATH=packages\project_default\payload\generated\config\bin"
set "PROJECT_DEFAULT_CODE_RES_PATH=res://packages/project_default/payload/generated/config/"
set "PROJECT_DEFAULT_DATA_RES_PATH=res://packages/project_default/payload/generated/config/bin/"
set "PROJECT_DEFAULT_CODE_DIR=%PROJECT_ROOT%\%PROJECT_DEFAULT_CODE_PATH%"
set "PROJECT_DEFAULT_DATA_DIR=%PROJECT_ROOT%\%PROJECT_DEFAULT_DATA_PATH%"
set "UID_BACKUP_DIR=%TEMP%\gf-luban-uids-%RANDOM%%RANDOM%"

if "%~1"=="--dry-run" goto print_paths
if "%~1"=="--print-paths" goto print_paths

if not exist "%LUBAN_DLL%" (
    echo Luban tool missing: %LUBAN_DLL% 1>&2
    exit /b 1
)

if not exist "%OUTPUT_CODE_DIR%" mkdir "%OUTPUT_CODE_DIR%"
if not exist "%OUTPUT_DATA_DIR%" mkdir "%OUTPUT_DATA_DIR%"
if not exist "%PROJECT_DEFAULT_CODE_DIR%" mkdir "%PROJECT_DEFAULT_CODE_DIR%"
if not exist "%PROJECT_DEFAULT_DATA_DIR%" mkdir "%PROJECT_DEFAULT_DATA_DIR%"

call :backup_uid_files "%OUTPUT_CODE_DIR%" "%UID_BACKUP_DIR%\core"
call :backup_uid_files "%PROJECT_DEFAULT_CODE_DIR%" "%UID_BACKUP_DIR%\project-default"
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
set "GEN_EXIT_CODE=%ERRORLEVEL%"
call :restore_uid_files "%UID_BACKUP_DIR%\core" "%OUTPUT_CODE_DIR%"
if not "%GEN_EXIT_CODE%"=="0" exit /b %GEN_EXIT_CODE%
call :move_project_default_outputs
if errorlevel 1 exit /b %ERRORLEVEL%
call :restore_uid_files "%UID_BACKUP_DIR%\project-default" "%PROJECT_DEFAULT_CODE_DIR%"
call :normalize_generated_code "%OUTPUT_CODE_DIR%"
if errorlevel 1 exit /b %ERRORLEVEL%
call :normalize_generated_code "%PROJECT_DEFAULT_CODE_DIR%"
if exist "%UID_BACKUP_DIR%" rmdir /s /q "%UID_BACKUP_DIR%"
exit /b %ERRORLEVEL%

:print_paths
echo outputCodePath=%OUTPUT_CODE_PATH%
echo outputDataPath=%OUTPUT_DATA_PATH%
echo outputCodeResPath=%OUTPUT_CODE_RES_PATH%
echo outputDataResPath=%OUTPUT_DATA_RES_PATH%
echo projectDefaultCodePath=%PROJECT_DEFAULT_CODE_PATH%
echo projectDefaultDataPath=%PROJECT_DEFAULT_DATA_PATH%
echo projectDefaultCodeResPath=%PROJECT_DEFAULT_CODE_RES_PATH%
echo projectDefaultDataResPath=%PROJECT_DEFAULT_DATA_RES_PATH%
exit /b 0

:backup_uid_files
set "GF_UID_SOURCE=%~1"
set "GF_UID_BACKUP=%~2"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$source=$env:GF_UID_SOURCE; $backup=$env:GF_UID_BACKUP; if (Test-Path -LiteralPath $source) { Get-ChildItem -LiteralPath $source -Recurse -Filter '*.uid' -File | ForEach-Object { $relative=$_.FullName.Substring($source.Length).TrimStart('\'); $target=Join-Path $backup $relative; New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null; Copy-Item -LiteralPath $_.FullName -Destination $target -Force } }"
exit /b %ERRORLEVEL%

:restore_uid_files
set "GF_UID_BACKUP=%~1"
set "GF_UID_TARGET=%~2"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$backup=$env:GF_UID_BACKUP; $targetRoot=$env:GF_UID_TARGET; if (Test-Path -LiteralPath $backup) { Get-ChildItem -LiteralPath $backup -Recurse -Filter '*.uid' -File | ForEach-Object { $relative=$_.FullName.Substring($backup.Length).TrimStart('\'); $target=Join-Path $targetRoot $relative; New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null; Copy-Item -LiteralPath $_.FullName -Destination $target -Force } }"
exit /b %ERRORLEVEL%

:normalize_generated_code
set "GF_NORMALIZE_SOURCE=%~1"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$source=$env:GF_NORMALIZE_SOURCE; if (Test-Path -LiteralPath $source) { Get-ChildItem -LiteralPath $source -Recurse -Filter '*.cs' -File | ForEach-Object { $text=[IO.File]::ReadAllText($_.FullName); $text=[regex]::Replace($text, '[ \t]+(\r?\n)', '$1'); $text=[regex]::Replace($text, '(\r?\n){2,}$', [Environment]::NewLine); [IO.File]::WriteAllText($_.FullName, $text, [Text.UTF8Encoding]::new($false)) } }"
exit /b %ERRORLEVEL%

:move_project_default_outputs
powershell -NoProfile -ExecutionPolicy Bypass -Command "$coreCode=$env:OUTPUT_CODE_DIR; $coreData=$env:OUTPUT_DATA_DIR; $packageCode=$env:PROJECT_DEFAULT_CODE_DIR; $packageData=$env:PROJECT_DEFAULT_DATA_DIR; foreach ($name in @('ProjectDefault','L10N')) { $source=Join-Path $coreCode $name; $target=Join-Path $packageCode $name; if (-not (Test-Path -LiteralPath $source)) { throw ('Missing generated package directory: ' + $source) }; if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }; Move-Item -LiteralPath $source -Destination $target }; Get-ChildItem -LiteralPath $packageData -File | Where-Object { $_.Name -like 'projectdefault_*.bytes' -or $_.Name -like 'l10n_*.bytes' } | Remove-Item -Force; Get-ChildItem -LiteralPath $coreData -File | Where-Object { $_.Name -like 'projectdefault_*.bytes' -or $_.Name -like 'l10n_*.bytes' } | Move-Item -Destination $packageData -Force"
exit /b %ERRORLEVEL%
