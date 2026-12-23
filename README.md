# Ludom VPN for Windows

A Windows x64 WireGuard profile manager with manual selection and automatic server selection by median ping.

## Run the preview

1. Install [WireGuard for Windows](https://www.wireguard.com/install/) in its default location.
2. Download the unsigned LudomVPN.exe from [Releases](https://github.com/ludomtechnologies/ludom-vpn-win/releases) and run it as administrator.
3. Import trusted client .conf files with one interface and one peer per file. Give each server a distinct filename.
4. Select a server and choose Connect, or choose Best ping to test and connect automatically. Test ping measures only.

Disconnect before switching. Closing the window leaves the tunnel service running and it can restart at boot. Reserve the tunnel name LudomVPN for this app. The app stores profile copies including private keys in %ProgramFiles%\Ludom VPN\Profiles with access limited to administrators and SYSTEM. Never commit profiles.

This preview uses file imports. Website login and automatic account enrollment are separate. Ping measures the VPN endpoint. Verify the actual handshake in WireGuard.

## Build and test

Run in Windows PowerShell with .NET Framework 4.8 installed.

```powershell
.\build.ps1
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /main:Test /out:Test.exe /r:System.ServiceProcess.dll Ludom.cs Test.cs
.\Test.exe
```

Tests cover endpoint parsing, rejection of configuration hooks, latency selection, and loopback ping. The application uses the [WireGuard tunnel service commands](https://github.com/WireGuard/wireguard-windows/blob/master/docs/enterprise.md).
