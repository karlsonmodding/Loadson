# Loadson
![Lines of code](https://img.shields.io/tokei/lines/github/karlsonmodding/Loadson)
![GitHub repo size](https://img.shields.io/github/repo-size/karlsonmodding/loadson)
![GitHub](https://img.shields.io/github/license/karlsonmodding/loadson)
![GitHub all releases](https://img.shields.io/github/downloads/karlsonmodding/loadson/total)
<br>
[<img src="https://img.shields.io/badge/-Discord-333333?logo=discord">](https://discord.gg/5ZjzQk8)
[<img src="https://img.shields.io/badge/-Speedrun.com-333333?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAABMAAAARCAYAAAA/mJfHAAAB8klEQVQ4jZ2UzWsTURTFf3dINalYcKEYqKAgjQkISnETEnfdZLYaFbNw7cqACzeF0vqxEWNc+Bco4oi6Siq4EK2kgmAEP+JHsBAXUfyCgJ2plLkuJpO0cSZQDwzzznvnnjnv3ZkRgEo+6o7FhWzZNrpcAcWDdO+MxUV9ni3bMjODkf4UXY1tE8mWbYlU8lE3d3kagAXOuwCZUynfCEaT/XEsCaP71NMW3M5bZer6TQBdoOAaAPy4Bz/vNjPFIp12v/YfiMDyux7NzR2B9rWmzw0/thx4MSG7L3rcbshai96luo5L4oYh+x9PANJpq3jJ7AbaunQsPFI4tBY700tmWo5Ur7qw/OrWho0Ug827rlRPn8S0HC+ZaTlGe/E+Wp/sH5jdCHfxz+1DYfXblzim5QhAxF9/Oa+36/NvgrY62JEer07fYWvcsHxu+IOc5ZwwLccAZj8+08G6dWgtPgGRWdNaMQ6X7eP+vASq8V7k3LkUbEn1NbGkVs/Oib+tQYSa1Y6Ox37J998DGu2m3zgq+eiK1idV3xdUWxe0mo+uDNP/31NCEBm66iqs6YLqkE9tmFkRlrYn0iMPSjXgNQA7EumRIo+WSrAnqCawAUXQQ5lNOn7QYOfeqZ7ma/Ohfq678vzpH0oBtaFmBPzPunMCBJr9Bbg4tEXW9NKzAAAAAElFTkSuQmCC">](https://www.speedrun.com/karlson_itch_io)
[<img src="https://img.shields.io/badge/-Wiki home-333333?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAYAAAAf8/9hAAAAXElEQVQ4je2SwQoAIAhDt+j/f9lOgsgWHjvkqWybD5IRERBFkvXudEs1u8GZAYD5WCdOqFIjCTq+69mAbnDma8C0fsALATsPdfvcv6sNlQRKaNd7KnR0Y1RlBoADh7A0E8jZLOQAAAAASUVORK5CYII=">](https://github.com/karlsonmodding/Loadson/wiki)

Loadson is an external mod loader made for Karlson (itch.io version)<br>
Check the wiki for v2 changes

## v4 compatibility

Loadson v4 removes CrossModAPI. Mods that reference it need to migrate and rebuild before they can run on v4.

## Signing a mod

Use the [MDK guide](MDK/README.md) to build locally or on GitHub with ModBuilder v8. For a signed release, keep the four public files from your issuer together in a folder such as `certs`. These are `mod-ca.key`, `mod-ca.key.sig`, `developer-1.key` and `developer-1.key.sig`. Substitute your certificate serial and the path to your own encrypted RSA private key below. The certificate must match the assembly's exact name.

Run these commands from a terminal with OpenSSL on PATH. OpenSSL prompts for the passphrase. Distribute only the resulting signed KLM.

```powershell
.\ModBuilder.exe --sign MyMod.klm certs\developer-1.key "$env:USERPROFILE\keys\developer-private.pem" MyMod.signed.klm
.\ModBuilder.exe --verify MyMod.signed.klm
```

Verification also works without OpenSSL. It reports the certified developer ID and assembly name and exits with a nonzero status on failure. The launcher and runtime verify format `-2` offline using the embedded Loadson root and the packaged CA and developer certificates. Each certificate contains its RSA public key. Renew and sign again before either certificate expires.

The signature covers the developer certificate digest, mod DLL digest, dependency count, ordered dependency names, versions and DLL digests, and asset bundle digest. All digests use SHA-256. Display name, author, description and icon remain editable. The signer identifies the publisher of the packaged contents. Loadson processes signed packages first, in ordinal file path order. The first accepted signed package reserves its assembly name and the exact bytes of its bundled dependencies. Loadson skips later packages that conflict with those reservations and logs the reason. Keep game and loader DLLs out of signed packages because those names may already be in use.

## Loading mods

Choose **Configuration > Mods** in the launcher. Standard mode asks before installing or running unsigned mods and remembers the SHA-256 of each approved file. Changing a file requires approval again. Strict mode blocks unsigned mods and legacy shared DLLs. Permissive mode accepts unsigned packages automatically. Every mode rejects invalid signed packages.

Open **Info** in the launcher or **Details** in game to inspect the main DLL. The listed API references are static indicators. They can miss runtime behavior or include unused code.

When starting Loadson, enabled signed mods with an update URL can check for newer versions. You can turn off checks in the Mods settings. Loadson asks before downloading, then verifies the signature, publisher, assembly name and version before replacing the installed file. See [publishing updates](MDK/README.md#offer-automatic-updates).

### Revoking a mod certificate

Edit [ModRevocations.cs](signing/ModRevocations.cs) and publish a signed Loadson update. To revoke developer certificate 51 issued by CA 42, add `(42, 51),` to `Developers`. To revoke every certificate from CA 42, add `42,` to `Issuers`. Use the serial on line 2 of each certificate. Keep prior revocations and issue replacements with fresh serials.

The launcher and runtime enforce the list in the installed release, including offline. Redistribute the rebuilt ModBuilder to update standalone verification. Older builds retain their previous list. Revocation applies to signed packages. Players can still run unsigned mods.

# Building Solution (and running off-grid)
- Run the `DevKit.exe` found in the root of the solution.
- Open the `Loadson.sln` solution in Visual Studio 2022 (earlier version should also work)
- Build Solution and the output is found in the `build` folder in solution root
- Copy the files you modified from the `build` folder to the `%appdata%/Loadson` folder
- If you modified the kernel copy `_Loadson.dll` directly to your game directory
- Run Karlson with the `-debug` flag: `Karlson.exe -debug` to bypass the UpdateChecker

# Used dependencies
- UnityDoorstop: https://github.com/NeighTools/UnityDoorstop
- Harmony: https://github.com/pardeike/Harmony
