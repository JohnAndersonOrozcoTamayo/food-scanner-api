# Script para instalar Fly.io CLI
Write-Host "Instalando Fly.io CLI..."
Invoke-WebRequest -Uri https://fly.io/install.ps1 -UseBasicParsing | Invoke-Expression
Write-Host "Instalación completada. Reinicia tu terminal para usar el comando 'fly'."

