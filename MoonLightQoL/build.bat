@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"
echo ============================================
echo   MoonLightQoL - Build ^& Deploy
echo ============================================
echo.

set "BUILD_ARGS=-c Release"
if exist "Source\MoonLightQoL\obj\project.assets.json" set "BUILD_ARGS=-c Release --no-restore"
dotnet build Source\MoonLightQoL\MoonLightQoL.csproj %BUILD_ARGS%
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Build failed.
    popd
    if /I not "%MLQ_NO_PAUSE%"=="1" pause
    exit /b 1
)

echo.
echo Build succeeded. Deploying to RimWorld Mods...
set "DEPLOY_TARGET=%MLQ_DEPLOY_TARGET%"
if not defined DEPLOY_TARGET set "DEPLOY_TARGET=D:\app\game\steam\steamapps\common\RimWorld\Mods\MoonLightQoL"
if "%DEPLOY_TARGET%"=="" goto :invalid_target
if /I "%DEPLOY_TARGET%"=="%CD%" goto :invalid_target
if /I "%DEPLOY_TARGET:~-5%"=="\Mods" goto :invalid_target
if /I "%DEPLOY_TARGET:~-6%"=="\Mods\" goto :invalid_target

if not exist "%DEPLOY_TARGET%\Assemblies" mkdir "%DEPLOY_TARGET%\Assemblies"
if not exist "%DEPLOY_TARGET%\About" mkdir "%DEPLOY_TARGET%\About"
if not exist "%DEPLOY_TARGET%\Languages" mkdir "%DEPLOY_TARGET%\Languages"
if not exist "%DEPLOY_TARGET%\Textures" mkdir "%DEPLOY_TARGET%\Textures"

if exist "Defs" (
    if not exist "%DEPLOY_TARGET%\Defs" mkdir "%DEPLOY_TARGET%\Defs"
    robocopy "Defs" "%DEPLOY_TARGET%\Defs" /MIR /NFL /NDL /NJH /NJS /NP >nul
    if errorlevel 8 goto :deploy_failed
) else (
    if exist "%DEPLOY_TARGET%\Defs" rmdir /S /Q "%DEPLOY_TARGET%\Defs"
)

rem robocopy exit codes 0-7 are success; >= 8 indicates failure.
robocopy "Assemblies" "%DEPLOY_TARGET%\Assemblies" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
if not exist "%DEPLOY_TARGET%\Assemblies\MoonLightQoL.dll" goto :deploy_failed

rem Sync PublishedFileId.txt from repo when present; preserve target-only file when absent locally.
if exist "About\PublishedFileId.txt" (
    robocopy "About" "%DEPLOY_TARGET%\About" /MIR /NFL /NDL /NJH /NJS /NP >nul
) else (
    robocopy "About" "%DEPLOY_TARGET%\About" /MIR /XF PublishedFileId.txt /NFL /NDL /NJH /NJS /NP >nul
)
if errorlevel 8 goto :deploy_failed
robocopy "Languages" "%DEPLOY_TARGET%\Languages" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
robocopy "Textures" "%DEPLOY_TARGET%\Textures" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
robocopy "Source" "%DEPLOY_TARGET%\Source" /MIR /XD bin obj .vs /XF *.user *.suo /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed

echo Deployed to %DEPLOY_TARGET%
popd
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 0

:invalid_target
echo.
echo Deploy aborted: invalid MLQ_DEPLOY_TARGET ("%DEPLOY_TARGET%").
popd
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 1

:deploy_failed
echo.
echo Deploy failed: a file copy returned an error (target files may be locked by the game).
popd
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 1
