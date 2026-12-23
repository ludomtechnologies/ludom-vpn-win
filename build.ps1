$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
& "$PSScriptRoot/build-engine.ps1"
$resources=@(Get-ChildItem -File assets | ForEach-Object {"/resource:assets/$($_.Name),$($_.Name)"})
$resources+=@('/resource:build/LudomTunnel.exe,LudomTunnel.exe','/resource:build/wireguard.dll,wireguard.dll','/resource:build/Tunnel-Licenses.txt,Tunnel-Licenses.txt')
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /win32manifest:app.manifest /win32icon:Ludom.ico @resources /out:LudomVPN.exe /r:System.ServiceProcess.dll /r:System.Security.dll /r:System.Web.Extensions.dll Account.cs Ludom.cs Updates.cs Screens.cs
if ($LASTEXITCODE) { throw "Compilation failed" }
