# Ludom VPN for Windows

**Author** PotatoRui

A Windows x64 WireGuard profile manager with manual selection and automatic server selection by median ping.

## Run the preview

1. Install [WireGuard for Windows](https://www.wireguard.com/install/) in its default location.
2. Download the unsigned LudomVPN.exe from [Releases](https://github.com/ludomtechnologies/ludom-vpn-win/releases) and run it as administrator.
3. Import trusted client .conf files with one interface and one peer per file. Give each server a distinct filename.
4. Select a server and choose Connect, or choose Best ping to test and connect automatically. Test ping measures only.

Disconnect before switching. Closing the window leaves the tunnel service running and it can restart at boot. Reserve the tunnel name LudomVPN for this app. The app stores profile copies including private keys in %ProgramFiles%\Ludom VPN\Profiles with access limited to administrators and SYSTEM. Never commit profiles.

This preview uses file imports. Website login and automatic account enrollment are separate. Ping measures the VPN endpoint. Verify the actual handshake in WireGuard.

## Connection and servers

Open Servers to import profiles, search by name or country, and star favorites. Use an uppercase two-letter country prefix, for example PH - Manila.conf, to display a flag. Tap the sort control to cycle through country, favorites and ping. The lightning button tests all imported endpoints and connects to the best responder. Customize contains profile management and update checks.

Connected indicates the local tunnel is enabled. The timer measures tunnel time. Verify the remote handshake separately. Country flags are from flag-icons under the license in FLAG-LICENSE.txt.

## Updates

The app checks this repository's main branch for a signed update.txt on launch. Use Check for updates to retry. A newer build prompts before downloading the matching GitHub release asset. The app verifies the notice signature and the file's SHA-256 digest. Offline checks never block VPN startup. Versions before 0.2 require one manual upgrade.

After installation, reopen the application. The previous executable remains beside it as a uniquely named .bak file. Existing VPN profiles stay in place. The update signature is separate from Windows Authenticode. The preview EXE is not Authenticode-signed.

## Build and test

Run in Windows PowerShell with .NET Framework 4.8 installed.

```powershell
.\build.ps1
$resources=@(Get-ChildItem -File assets | ForEach-Object {"/resource:assets/$($_.Name),$($_.Name)"})
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /main:Test /out:Test.exe /r:System.ServiceProcess.dll @resources Ludom.cs Updates.cs Screens.cs Test.cs
.\Test.exe
```

Tests cover endpoint parsing, rejection of configuration hooks, latency selection, and loopback ping. The application uses the [WireGuard tunnel service commands](https://github.com/WireGuard/wireguard-windows/blob/master/docs/enterprise.md).


## Publishing updates

1. Increment Updates.Code, Updates.Version and the assembly version in Updates.cs. Build the executable.
2. On the signing workstation, run `./sign-update.ps1 -Code 4 -Tag v0.3.0-preview.2` with the actual build number and tag. This requires the original DPAPI-protected update signing key. Keep it outside Git.
3. Run the tests above with `--release` appended to the test invocation to verify the exact signed asset. Locally rebuilt binaries can differ.
4. Upload LudomVPN.exe to the corresponding GitHub release. Verify availability before publishing the signed update.txt on main. Run the tests with `--live` to check the published feed.
