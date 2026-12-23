$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
New-Item build -ItemType Directory -Force | Out-Null
function Get-PinnedArchive([string]$url,[string]$file,[string]$hash) {
    if(!(Test-Path $file)){Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $file}
    if((Get-FileHash $file).Hash -ne $hash){throw "Checksum mismatch for $file"}
    tar.exe -xf $file -C build
    if($LASTEXITCODE){throw "Cannot unpack $file"}
}
Get-PinnedArchive 'https://download.wireguard.com/wireguard-nt/wireguard-nt-1.1.zip' 'build/wgnt.zip' 'DCEB30A9BC4BE48CCE0F74160FC88A585A2C2627366E8F846FC6658F9038DACE'
$dll='build/wireguard-nt/bin/amd64/wireguard.dll'
$signature=Get-AuthenticodeSignature $dll
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=WireGuard LLC,'){throw 'Invalid WireGuardNT signature'}
Copy-Item $dll build/wireguard.dll -Force
if(!(Test-Path build/go/bin/go.exe)){
    Get-PinnedArchive 'https://dl.google.com/go/go1.27.5.windows-amd64.zip' 'build/gotools.zip' 'd32fac0b088b92c35df5c230fd5e8a71f3b68c5196c5c53dd349cbcb989e1847'
}
$go=(Resolve-Path 'build/go/bin/go.exe').Path
$env:GOARCH='amd64'
$env:CGO_ENABLED='0'
$env:GOWORK='off'
$env:GOTOOLCHAIN='local'
& $go -C engine build -mod=readonly -trimpath -ldflags="-s -w" -o ../build/LudomTunnel.exe .
if($LASTEXITCODE){throw 'Tunnel build failed'}
& $go -C engine mod verify
if($LASTEXITCODE){throw 'Module verification failed'}
$notices=@('WireGuardNT', (Get-Content -Raw build/wireguard-nt/LICENSE.txt),'Go',(Get-Content -Raw build/go/LICENSE))
foreach($module in 'golang.zx2c4.com/wireguard/windows','golang.org/x/crypto','golang.org/x/sys','golang.org/x/text'){
    $dir=& $go -C engine list -m -f '{{.Dir}}' $module
    if($LASTEXITCODE -or !$dir){throw "Missing $module"}
    $license=if(Test-Path "$dir/COPYING"){"$dir/COPYING"}else{"$dir/LICENSE"}
    $notices+=$module
    $notices+=Get-Content -LiteralPath $license -Raw -Encoding UTF8
}
$notices | Set-Content build/Tunnel-Licenses.txt -Encoding utf8
