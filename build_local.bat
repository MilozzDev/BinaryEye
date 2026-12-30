@echo off
setlocal EnableExtensions
title Binary Eye Wallpaper v17.2 - Lokalne budowanie

set "ROOT=%~dp0"
set "OUT_DIR=%ROOT%dist"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

echo ============================================================
echo   Binary Eye Wallpaper v17.2 - Kompilacja lokalna x64
echo ============================================================
echo.

set "CS_DIR="
if exist "%ROOT%Program.cs" set "CS_DIR=%ROOT:~0,-1%"
if not defined CS_DIR if exist "%ROOT%src\BinaryEye.App\Program.cs" set "CS_DIR=%ROOT%src\BinaryEye.App"
if not defined CS_DIR if exist "%ROOT%Program.cs.txt" goto :ERR_CS_TXT
if not defined CS_DIR goto :ERR_NO_CS

set "CPP_SRC="
if exist "%ROOT%TaskbarTap.cpp" set "CPP_SRC=%ROOT%TaskbarTap.cpp"
if not defined CPP_SRC if exist "%ROOT%src\BinaryEye.TaskbarTap\TaskbarTap.cpp" set "CPP_SRC=%ROOT%src\BinaryEye.TaskbarTap\TaskbarTap.cpp"
if not defined CPP_SRC if exist "%ROOT%TaskbarTap.cpp.txt" (
    echo [UWAGA] Znalazlem "TaskbarTap.cpp.txt" zamiast "TaskbarTap.cpp" - zmien jego nazwe!
)

set "DEF_SRC=%ROOT%TaskbarTap.def"
(
echo LIBRARY BinaryEye.TaskbarTap
echo EXPORTS
echo     DllGetClassObject PRIVATE
echo     DllCanUnloadNow   PRIVATE
) > "%DEF_SRC%"

taskkill /IM BinaryEyeWallpaper.exe /F >nul 2>&1
del /q "%OUT_DIR%\BinaryEyeWallpaper.exe" >nul 2>&1
del /q "%OUT_DIR%\BinaryEye.TaskbarTap.old_*.dll" >nul 2>&1

set "ICON_PATH="
if exist "%ROOT%logo.ico" set "ICON_PATH=%ROOT%logo.ico"
if not defined ICON_PATH if exist "%ROOT%app.ico" set "ICON_PATH=%ROOT%app.ico"
if not defined ICON_PATH if exist "%ROOT%assets\logo.ico" set "ICON_PATH=%ROOT%assets\logo.ico"

if not defined ICON_PATH (
    set "LOGO_SRC="
    if exist "%ROOT%logo.png" set "LOGO_SRC=%ROOT%logo.png"
    if not defined LOGO_SRC if exist "%ROOT%logo.jpg" set "LOGO_SRC=%ROOT%logo.jpg"
    if not defined LOGO_SRC if exist "%ROOT%assets\logo.png" set "LOGO_SRC=%ROOT%assets\logo.png"
    if not defined LOGO_SRC if exist "%ROOT%assets\logo.jpg" set "LOGO_SRC=%ROOT%assets\logo.jpg"
    if defined LOGO_SRC (
        set "ICON_OUT=%ROOT%logo.ico"
        echo [INFO] Generowanie wielorozmiarowego logo.ico z pliku zrodlowego...
        powershell -NoProfile -ExecutionPolicy Bypass -Command "Add-Type -AssemblyName System.Drawing; $src=[System.Drawing.Image]::FromFile($env:LOGO_SRC); $sizes=@(16,32,48,64,256); $frames=@(); foreach($sz in $sizes){ $bmp=New-Object System.Drawing.Bitmap($sz,$sz,[System.Drawing.Imaging.PixelFormat]::Format32bppArgb); $g=[System.Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode='HighQuality'; $g.InterpolationMode='HighQualityBicubic'; $g.PixelOffsetMode='HighQuality'; $g.CompositingQuality='HighQuality'; $g.Clear([System.Drawing.Color]::Transparent); $g.DrawImage($src,0,0,$sz,$sz); $g.Dispose(); $ms=New-Object System.IO.MemoryStream; $bmp.Save($ms,[System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $frames+=,$ms.ToArray(); $ms.Dispose() }; $src.Dispose(); $fs=[System.IO.File]::Create($env:ICON_OUT); $bw=New-Object System.IO.BinaryWriter($fs); $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count); $offset=6+16*$sizes.Count; for($i=0;$i -lt $sizes.Count;$i++){ $s=$sizes[$i]; $b=0; if($s -lt 256){$b=[byte]$s}; $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$frames[$i].Length); $bw.Write([uint32]$offset); $offset+=$frames[$i].Length }; for($i=0;$i -lt $sizes.Count;$i++){ $bw.Write($frames[$i]) }; $bw.Flush(); $bw.Dispose(); $fs.Dispose()"
        if exist "%ROOT%logo.ico" set "ICON_PATH=%ROOT%logo.ico"
    )
)

set "CSC_ICON_ARG="
if defined ICON_PATH (
    set CSC_ICON_ARG=/win32icon:"%ICON_PATH%"
    copy /y "%ICON_PATH%" "%OUT_DIR%\logo.ico" >nul 2>&1
    echo [INFO] Ikona aplikacji: %ICON_PATH%
)

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto :ERR_NO_CSC
set "WPF_DIR=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF"

echo [1/2] Kompilowanie BinaryEyeWallpaper.exe - C# x64 + WPF...
"%CSC%" /nologo /platform:x64 /target:winexe /optimize+ /debug- /unsafe /codepage:65001 /nowarn:0420,0414 %CSC_ICON_ARG% ^
    /out:"%OUT_DIR%\BinaryEyeWallpaper.exe" ^
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xaml.dll ^
    /r:"%WPF_DIR%\PresentationCore.dll" /r:"%WPF_DIR%\PresentationFramework.dll" /r:"%WPF_DIR%\WindowsBase.dll" /r:"%WPF_DIR%\WindowsFormsIntegration.dll" ^
    "%CS_DIR%\*.cs"

if errorlevel 1 goto :ERR_CSC_FAIL
if not exist "%OUT_DIR%\BinaryEyeWallpaper.exe" goto :ERR_CSC_FAIL
del /q "%OUT_DIR%\*.pdb" >nul 2>&1
echo       OK: dist\BinaryEyeWallpaper.exe
echo.

if not defined CPP_SRC (
    echo [2/2] Pominieto TaskbarTap.dll - brak pliku TaskbarTap.cpp w folderze.
    goto :LAUNCH_APP
)

set "OUT_DLL=%OUT_DIR%\BinaryEye.TaskbarTap.dll"
set "NEED_CPP=1"
if exist "%OUT_DLL%" (
    powershell -NoProfile -Command "if ((Get-Item -LiteralPath $env:OUT_DLL).LastWriteTimeUtc -ge (Get-Item -LiteralPath $env:CPP_SRC).LastWriteTimeUtc) { exit 0 } else { exit 1 }" >nul 2>&1
    if not errorlevel 1 set "NEED_CPP=0"
)

if "%NEED_CPP%"=="0" (
    echo [2/2] BinaryEye.TaskbarTap.dll jest juz aktualne - pomijam kompilacje C++.
    echo.
    goto :LAUNCH_APP
)

set "VCVARS="
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%VSWHERE%" (
    for /f "usebackq delims=" %%I in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do (
        if exist "%%I\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%%I\VC\Auxiliary\Build\vcvars64.bat"
    )
)

if not defined VCVARS if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%ProgramFiles%\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%ProgramFiles%\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%ProgramFiles%\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat"

if not defined VCVARS goto :NO_MSVC

echo [2/2] Kompilowanie BinaryEye.TaskbarTap.dll - C++ XAML TAP x64...
call "%VCVARS%" >nul 2>&1

del /q "%OUT_DLL%" >nul 2>&1
if exist "%OUT_DLL%" (
    echo       [INFO] Poprzednia DLL jest zajeta przez explorer.exe - odsuwam ja na bok...
    ren "%OUT_DLL%" "BinaryEye.TaskbarTap.old_%RANDOM%.dll" >nul 2>&1
)

cl /nologo /LD /O2 /MT /DNDEBUG /EHsc /std:c++17 /W3 /DUNICODE /D_UNICODE ^
    "%CPP_SRC%" ^
    /Fo:"%OUT_DIR%\TaskbarTap.obj" ^
    /Fe:"%OUT_DLL%" ^
    /link /DEF:"%DEF_SRC%" ^
    ole32.lib oleaut32.lib user32.lib kernel32.lib runtimeobject.lib

if errorlevel 1 goto :ERR_CPP_FAIL

del /q "%OUT_DIR%\*.obj" "%OUT_DIR%\*.exp" "%OUT_DIR%\*.lib" "%OUT_DIR%\*.pdb" >nul 2>&1
echo       OK: dist\BinaryEye.TaskbarTap.dll
echo.
goto :LAUNCH_APP

:NO_MSVC
echo [2/2] Nie wykryto narzedzi C++ Visual Studio Build Tools do zbudowania TaskbarTap.dll.
echo.
echo   [T] Zainstaluj teraz oficjalne darmowe Microsoft Visual Studio Build Tools przez winget
echo   [N] Pomin na razie i uruchom od razu BinaryEyeWallpaper.exe - tryb zapasowy paska
echo.
choice /c TN /n /m "Wybierz T lub N: "
if errorlevel 2 goto :LAUNCH_APP

echo.
echo Instalowanie Microsoft Visual Studio Build Tools C++ i Windows SDK...
echo To potrwa kilka minut - po zakonczeniu kliknij build_local.bat drugi raz.
winget install --id Microsoft.VisualStudio.2022.BuildTools -e --override "--quiet --wait --norestart --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
echo.
echo Instalacja zakonczona. Uruchom teraz ponownie build_local.bat!
pause
exit /b 0

:LAUNCH_APP
echo Uruchamianie BinaryEyeWallpaper.exe z folderu dist...
start "" /D "%OUT_DIR%" "%OUT_DIR%\BinaryEyeWallpaper.exe"
echo Gotowe! Ikona oka powinna pojawic sie przy zegarze.
timeout /t 3 >nul
exit /b 0

:ERR_CS_TXT
echo [BLAD] Znalazlem plik "Program.cs.txt" zamiast "Program.cs"!
echo        Zapisz go ponownie w Notatniku z opcja "Zapisz jako typ: Wszystkie pliki".
echo.
pause
exit /b 1

:ERR_NO_CS
echo [BLAD] Nie znaleziono pliku Program.cs w folderze:
echo        %ROOT%
echo.
pause
exit /b 1

:ERR_NO_CSC
echo [BLAD] Brak kompilatora C# w systemie: %CSC%
echo.
pause
exit /b 1

:ERR_CSC_FAIL
echo.
echo [BLAD] Kompilacja Program.cs nie powiodla sie. Sprawdz komunikat powyzej.
echo.
pause
exit /b 1

:ERR_CPP_FAIL
echo.
echo [UWAGA] Kompilacja C++ nie powiodla sie. Sprawdz komunikat powyzej.
echo.
pause
exit /b 1
