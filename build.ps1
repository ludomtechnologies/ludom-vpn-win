$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /win32manifest:app.manifest /out:LudomVPN.exe /r:System.ServiceProcess.dll Ludom.cs Updates.cs
if ($LASTEXITCODE) { throw "Compilation failed" }
