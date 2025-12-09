@echo off
:: Kiểm tra nếu không chạy với quyền quản trị viên
openfiles >nul 2>&1 || (
    echo Please run this script as an administrator.
    exit /b 1
)

set CERT_PATH=%~dp0rootCA_VBDH.cer

:: Kiểm tra nếu tệp tin tồn tại
if not exist "%CERT_PATH%" (
    echo File %CERT_PATH% does not exist.
    exit /b 1
)

:: Import rootCA.pem vào Trusted Root Certification Authorities
echo Importing %CERT_PATH% into Trusted Root Certification Authorities...
certutil -addstore "Root" "%CERT_PATH%"

if %errorlevel% equ 0 (
    echo Da them thanh cong chung thu vao Trusted Root Certification Authorities.
) else (
    echo Loi khi import certificate. Kiem tra %CERT_PATH% file dung khong va thu lai.
)

pause
