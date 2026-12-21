@echo off
chcp 65001 >nul
echo Đang build WidePeek (single-file, self-contained win-x64)...
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
if %ERRORLEVEL% NEQ 0 (
    echo [LỖI] Build thất bại!
    pause
    exit /b %ERRORLEVEL%
)
echo.
echo Hoàn tất! File chạy nằm tại: publish\WidePeek.exe
pause
