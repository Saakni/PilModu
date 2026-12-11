@echo off
rem PilModu - dahili ekrana 60 Hz modu ekler (yönetici izni ister, sonra yeniden başlatma gerekir)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp060Hz-Ekle.ps1"
echo.
pause
