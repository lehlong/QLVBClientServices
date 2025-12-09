@echo off
SETLOCAL

:: --- Config ---
set CERT_PATH=%~dp0Root_CA.crt

:: --- Import Root CA vào store Trusted Root CA ---
echo Importing Root CA certificate...
powershell -Command "Import-Certificate -FilePath '%CERT_PATH%' -CertStoreLocation 'Cert:\LocalMachine\Root'"

echo.
echo Da hoan thanh cai dat chung chi (cert MPSsign).
echo Cua so se tu dong dong sau 3 giay...

:: --- Đợi 3 giây rồi tự động thoát ---
timeout /t 3 >nul
exit