@echo off
chcp 65001 >nul
echo Đang đóng tiến trình Login_Weigh_Chemical (nếu đang mở)...
taskkill /F /IM Login_Weigh_Chemical.exe >nul 2>&1
taskkill /F /IM Weigh_Chemical.exe >nul 2>&1

echo Đang tiến hành build bản Debug...
"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" "d:\W_JZS_SRC\chemical\Weigh_Chemical_LVL.csproj" /t:Build /p:Configuration=Debug /p:ReferencePath="D:\W_JZS\Debug_v27.1.1.26" /p:GenerateResourceMSBuildArchitecture=CurrentArchitecture /v:minimal

if %ERRORLEVEL% EQU 0 (
    echo.
    echo [THÀNH CÔNG] Bản build mới đã được lưu tại:
    echo d:\W_JZS_SRC\chemical\bin\Debug\Login_Weigh_Chemical.exe
) else (
    echo.
    echo [LỖI] Build thất bại, vui lòng kiểm tra thông báo lỗi phía trên.
)
pause

