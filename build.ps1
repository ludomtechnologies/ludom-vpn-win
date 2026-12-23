$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$resources=@(Get-ChildItem -File assets | ForEach-Object {"/resource:assets/$($_.Name),$($_.Name)"})
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /win32manifest:app.manifest /win32icon:Ludom.ico @resources /out:LudomVPN.exe /r:System.ServiceProcess.dll /r:System.Security.dll /r:System.Web.Extensions.dll Account.cs Ludom.cs Updates.cs Screens.cs
if ($LASTEXITCODE) { throw "Compilation failed" }
