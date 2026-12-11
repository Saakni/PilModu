@echo off
rem PilModu - 60 Hz eklentisini kaldırır (yönetici izni ister, sonra yeniden başlatma gerekir)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp060Hz-Kaldir.ps1"
echo.
pause
