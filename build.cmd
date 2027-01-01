@echo off
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /target:winexe /out:StayGone.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll Monitor.cs Window.cs Theme.cs Infrastructure.cs Protection.cs Rules.cs || exit /b 1
"%CSC%" /out:Tests.exe Rules.cs Tests.cs || exit /b 1
Tests.exe
