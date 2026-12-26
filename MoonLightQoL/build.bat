@echo off
chcp 65001 >nul
echo ============================================
echo   MoonLightQoL - Build ^& Deploy
echo ============================================
echo.

dotnet build Source\MoonLightQoL\MoonLightQoL.csproj -c Release
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Build failed.
    if /I not "%MLQ_NO_PAUSE%"=="1" pause
    exit /b 1
)

echo.
echo Build succeeded. Deploying to RimWorld Mods...
set TARGET=D:\app\game\steam\steamapps\common\RimWorld\Mods\MoonLightQoL

if not exist "%TARGET%\Assemblies" mkdir "%TARGET%\Assemblies"
if not exist "%TARGET%\About" mkdir "%TARGET%\About"
if not exist "%TARGET%\Languages" mkdir "%TARGET%\Languages"
if not exist "%TARGET%\Textures" mkdir "%TARGET%\Textures"

if not exist "Defs" goto :defs_done
if not exist "%TARGET%\Defs" mkdir "%TARGET%\Defs"
xcopy /E /Y /Q /I "Defs\*" "%TARGET%\Defs\"
if errorlevel 1 goto :deploy_failed
:defs_done

xcopy /Y /Q "Assemblies\MoonLightQoL.dll" "%TARGET%\Assemblies\"
if errorlevel 1 goto :deploy_failed
if not exist "%TARGET%\Assemblies\MoonLightQoL.dll" goto :deploy_failed

xcopy /E /Y /Q /I "About\*" "%TARGET%\About\"
if errorlevel 1 goto :deploy_failed
xcopy /E /Y /Q /I "Languages\*" "%TARGET%\Languages\"
if errorlevel 1 goto :deploy_failed
xcopy /E /Y /Q /I "Textures\*" "%TARGET%\Textures\"
if errorlevel 1 goto :deploy_failed

rem robocopy exit codes 0-7 are success; >= 8 indicates failure.
robocopy "Source" "%TARGET%\Source" /MIR /XD bin obj /NFL /NDL /NJH /NJS /NP >nul
if errorlevel 8 goto :deploy_failed

echo Deployed to %TARGET%
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 0

:deploy_failed
echo.
echo Deploy failed: a file copy returned an error (target files may be locked by the game).
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 1
