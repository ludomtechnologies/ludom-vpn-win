param(
    [Parameter(Mandatory)][ValidateRange(1,2147483647)][int]$Code,
    [Parameter(Mandatory)][ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+(-preview\.[0-9]+)?$')][string]$Tag,
    [string]$KeyFile="$env:LOCALAPPDATA\LudomVPN-Signing\updates.dpapi"
)
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Security
$hash=(Get-FileHash -Algorithm SHA256 -LiteralPath "$PSScriptRoot\LudomVPN.exe").Hash.ToLowerInvariant()
$message="ludom-win $Code $Tag $hash"
$rsa=New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.PersistKeyInCsp=$false
try {
    $rsa.ImportCspBlob([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($KeyFile),$null,'CurrentUser'))
    $modulus=[Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
    if (!(Get-Content -Raw "$PSScriptRoot\Updates.cs").Contains($modulus)) { throw "Signing key does not match client" }
    $signature=$rsa.SignData([Text.Encoding]::ASCII.GetBytes($message),"SHA256")
    $message+" "+[Convert]::ToBase64String($signature) | Set-Content -Encoding ascii -LiteralPath "$PSScriptRoot\update.txt"
} finally { $rsa.Dispose() }
