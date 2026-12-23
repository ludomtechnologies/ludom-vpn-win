# Ludom VPN for Windows

**Author** PotatoRui

Ludom VPN for Windows x64 includes WireGuard. Select a server manually or choose the lowest median ping.

## Run the preview

1. Download the unsigned LudomVPN.exe from [Releases](https://github.com/ludomtechnologies/ludom-vpn-win/releases) and run it as administrator.
2. Sign in with an active Ludom VPN client account. Servers come from the superadmin dashboard.
3. Select a server and choose Connect, or choose Best ping to test and connect automatically. Test ping measures only.

The EXE includes the [WireGuard Windows tunnel engine](https://git.zx2c4.com/wireguard-windows/) and the signed x64 [WireGuardNT](https://download.wireguard.com/wireguard-nt/) library. The first connection extracts them and their license notices under %ProgramFiles%\Ludom VPN\Profiles\Engine-7. The helper manages only the WireGuardTunnel$LudomVPN service. Windows requires administrator access to install the driver and manage this service. You can leave the separate WireGuard desktop app installed if you use it for other tunnels.

Disconnect before switching. Closing the window leaves the tunnel service running and it can restart at boot. Reserve the tunnel name LudomVPN for this app. The app stores the active tunnel configuration including its private key in %ProgramFiles%\Ludom VPN\Profiles with access limited to administrators and SYSTEM. Never commit profiles.

The app creates a local WireGuard device key for each account and sends only its public key to enroll on the selected server. Windows Data Protection encrypts the session token for the current Windows user. Closing and reopening restores your session. Sign out from Settings to remove it. The session expires after 30 days of API inactivity or earlier if revoked. Old imported profiles are ignored. Verify the handshake separately from ping.

## Connection and servers

Search by name or country, star favorites and sort by ping. Refresh the server list from Select location or Settings. The connection ring starts or stops the VPN. Live speeds and totals use only the LudomVPN adapter. Speeds use decimal bytes per second and totals reset when the adapter restarts. Disconnect before signing out.

Connected indicates the local tunnel is enabled. The timer measures tunnel time. Verify the remote handshake separately. Country flags are from flag-icons under the license in FLAG-LICENSE.txt.

## Updates

The app checks this repository's main branch for a signed update.txt on launch. Use Check for updates to retry. A newer build prompts before downloading the matching GitHub release asset. The app verifies the notice signature and the file's SHA-256 digest. Offline checks never block VPN startup. Versions before 0.2 require one manual upgrade.

After installation, reopen the application. The previous executable remains beside it as a uniquely named .bak file. Existing VPN profiles stay in place. The update signature is separate from Windows Authenticode. The preview EXE is not Authenticode-signed.

## Build and test

Run in Windows PowerShell with .NET Framework 4.8 and tar.exe available. The build downloads the pinned Go toolchain, Go modules and WireGuardNT archive, verifies the archive checksums and driver DLL signature, then embeds the helper and library. No Go installation is needed on the client.

```powershell
.\build.ps1
$resources=@(Get-ChildItem -File assets | ForEach-Object {"/resource:assets/$($_.Name),$($_.Name)"})
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /main:Test /out:Test.exe /r:System.ServiceProcess.dll /r:System.Security.dll /r:System.Web.Extensions.dll Account.cs @resources Ludom.cs Updates.cs Screens.cs Test.cs
.\Test.exe
```

Tests cover endpoint parsing, rejection of configuration hooks, latency selection, and loopback ping. With --release, the test also extracts the signed-update payload into a temporary folder, loads the DLL, exercises key generation and checks valid and invalid profiles without creating a service.


## Publishing updates

1. Increment Updates.Code, Updates.Version and the assembly version in Updates.cs. Build the executable.
2. On the signing workstation, run `./sign-update.ps1 -Code 8 -Tag v0.6.0-preview.2` with the actual build number and tag. This requires the original DPAPI-protected update signing key. Keep it outside Git.
3. Run the tests above with `--release` appended to the test invocation to verify the exact signed asset. Locally rebuilt binaries can differ.
4. Upload LudomVPN.exe to the corresponding GitHub release. Verify availability before publishing the signed update.txt on main. Run the tests with `--live` to check the published feed.
