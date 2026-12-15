@echo off
setlocal
pushd "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "cc=%fx%\csc.exe"
for /d %%Y in ("%ProgramFiles(x86)%\Microsoft Visual Studio\*" "%ProgramFiles%\Microsoft Visual Studio\*") do for /d %%D in ("%%~fY\*") do if exist "%%~fD\MSBuild\Current\Bin\Roslyn\csc.exe" set "cc=%%~fD\MSBuild\Current\Bin\Roslyn\csc.exe"
echo C# %cc%
if not exist bin mkdir bin
set "opts=/nologo /noconfig /nostdlib+ /platform:x64 /optimize+ /codepage:65001 /warn:4 /lib:%fx% /r:mscorlib.dll,System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xml.dll,System.Data.dll,System.Web.Extensions.dll,System.Runtime.Serialization.dll"
set "core=src\Hid.cs src\Capture.cs src\Storage.cs src\Measure.cs src\Correction.cs"
if /i "%~1"=="compare" goto compare
if /i "%~1"=="trial" goto trial
if /i "%~1"=="flash" goto flash
if /i "%~1"=="confirm" goto confirm
if /i "%~1"=="guide" goto guide
if /i "%~1"=="snapshot" goto snapshot
"%cc%" %opts% /out:bin\Recorder.exe src\Hid.cs src\Capture.cs src\Recorder.cs
if errorlevel 1 goto failed
if /i "%~1"=="recorder" goto done
:snapshot
"%cc%" %opts% /out:bin\Snapshot.exe src\Hid.cs src\Snapshot.cs
if errorlevel 1 goto failed
if /i "%~1"=="snapshot" goto done
:guide
"%cc%" %opts% /target:winexe /out:bin\Parcours.exe src\Hid.cs src\Capture.cs src\Protocol.cs src\Canvas.cs src\Guide.cs
if errorlevel 1 goto failed
if /i "%~1"=="guide" goto done
:confirm
"%cc%" %opts% /target:winexe /out:bin\Controle.exe src\Hid.cs src\Capture.cs src\Protocol.cs src\Canvas.cs src\Confirm.cs
if errorlevel 1 goto failed
if /i "%~1"=="confirm" goto done
:compare
"%cc%" %opts% /out:bin\Compare.exe %core% src\Compare.cs
if errorlevel 1 goto failed
goto done
:trial
"%cc%" %opts% /out:bin\CenterTrial.exe /main:DriftLab.CenterTrial src\Hid.cs src\Snapshot.cs src\TrialLogic.cs src\CenterTrial.cs
if errorlevel 1 goto failed
goto done
:flash
"%cc%" %opts% /out:bin\selftest\FlashTest.exe src\FlashLogic.cs tests\FlashTest.cs
if errorlevel 1 goto failed
bin\selftest\FlashTest.exe
if errorlevel 1 goto failed
"%cc%" %opts% /out:bin\FlashCenter.exe /main:DriftLab.FlashCenter src\Hid.cs src\Snapshot.cs src\TrialLogic.cs src\FlashLogic.cs src\FlashCenter.cs
if errorlevel 1 goto failed
:done
popd
exit /b 0
:failed
popd
exit /b 1
