# Script para detener la aplicación FoodScannerAPI
Get-Process | Where-Object {$_.ProcessName -like "*FoodScannerAPI*"} | Stop-Process -Force
Write-Host "Aplicación detenida. Ahora puedes ejecutar las migraciones."

