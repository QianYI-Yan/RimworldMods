@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0"
echo ============================================
echo   MoonLightQoL - Build ^& Deploy
echo ============================================
echo.

dotnet build Source\MoonLightQoL\MoonLightQoL.csproj -c Release
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Build failed.
    popd
    if /I not "%MLQ_NO_PAUSE%"=="1" pause
    exit /b 1
)

echo.
echo Build succeeded. Deploying to RimWorld Mods...
if not defined TARGET set "TARGET=D:\app\game\steam\steamapps\common\RimWorld\Mods\MoonLightQoL"

if not exist "%TARGET%\Assemblies" mkdir "%TARGET%\Assemblies"
if not exist "%TARGET%\About" mkdir "%TARGET%\About"
if not exist "%TARGET%\Languages" mkdir "%TARGET%\Languages"
if not exist "%TARGET%\Textures" mkdir "%TARGET%\Textures"

if not exist "Defs" goto :defs_done
if not exist "%TARGET%\Defs" mkdir "%TARGET%\Defs"
robocopy "Defs" "%TARGET%\Defs" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
:defs_done

xcopy /Y /Q "Assemblies\MoonLightQoL.dll" "%TARGET%\Assemblies\"
if errorlevel 1 goto :deploy_failed
if not exist "%TARGET%\Assemblies\MoonLightQoL.dll" goto :deploy_failed

rem robocopy exit codes 0-7 are success; >= 8 indicates failure.
robocopy "About" "%TARGET%\About" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
robocopy "Languages" "%TARGET%\Languages" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
robocopy "Textures" "%TARGET%\Textures" /MIR /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed
robocopy "Source" "%TARGET%\Source" /MIR /XD bin obj /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed

echo Deployed to %TARGET%
popd
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 0

:deploy_failed
echo.
echo Deploy failed: a file copy returned an error (target files may be locked by the game).
popd
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 1
