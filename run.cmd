@echo off
setlocal
cd /d "%~dp0"

rem StillDeep Pet Store: builds the desktop register and runs it against the hosted demo
rem (grpc-petstore.stilldeeppos.com, demo\demo-identity.enc). The .NET SDK of global.json is enough.
echo ====== Building the register ======
dotnet build PetStore\Store\StillDeep.Examples.PetStore.Store.csproj -c Debug -v q --nologo
if errorlevel 1 goto :failed
set "STORE=%~dp0PetStore\Store\bin\Debug\net11.0-windows"
start "Store register" /D "%STORE%" "%STORE%\StillDeep.Examples.PetStore.Store.exe"
goto :eof

:failed
echo.
echo BUILD FAILED - not started.
pause
exit /b 1
