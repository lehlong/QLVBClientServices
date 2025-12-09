@echo off
SETLOCAL

openfiles >nul 2>&1 || (
    echo Please run this script as an administrator.
    exit /b 1
)

set CERT_PATH1=%~dp0rootCA_VBDH.cer
set CERT_PATH2=%~dp0Root_CA.crt

if not exist "%CERT_PATH1%" (
    echo File %CERT_PATH1% does not exist.
    exit /b 1
)

if not exist "%CERT_PATH2%" (
    echo File %CERT_PATH2% does not exist.
    exit /b 1
)

echo Importing %CERT_PATH1% into Trusted Root Certification Authorities...
certutil -addstore "Root" "%CERT_PATH1%"
if %errorlevel% equ 0 (
    echo Da them thanh cong chung thu vao Trusted Root Certification Authorities.
) else (
    echo Loi khi import certificate. Kiem tra %CERT_PATH1% file dung khong va thu lai.
)

echo.
echo Importing Root CA certificate...
powershell -Command "Import-Certificate -FilePath '%CERT_PATH2%' -CertStoreLocation 'Cert:\LocalMachine\Root'"

echo.
echo Da hoan thanh cai dat chung chi (cert MPSsign).
echo Cua so se tu dong dong sau 3 giay...
timeout /t 3 >nul
exit