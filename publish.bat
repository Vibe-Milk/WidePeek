@echo off
chcp 65001 >nul
echo Publishing WidePeek (single-file, self-contained win-x64)...
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Build failed!
    pause
    exit /b %ERRORLEVEL%
)
echo.
echo Done! Executable location: publish\WidePeek.exe
pause
