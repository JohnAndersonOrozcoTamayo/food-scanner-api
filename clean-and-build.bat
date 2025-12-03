@echo off
echo Limpiando proyecto...
dotnet clean
echo.
echo Eliminando carpetas obj y bin...
if exist "obj" rmdir /s /q "obj"
if exist "bin" rmdir /s /q "bin"
echo.
echo Restaurando paquetes...
dotnet restore
echo.
echo Compilando proyecto...
dotnet build
echo.
echo Listo! Ahora puedes ejecutar: dotnet run
pause

