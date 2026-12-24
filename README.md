<p align="center">
  <img src="./Loadson.png" width="160" alt="Loadson logo">
</p>

<h1 align="center">Loadson</h1>

<p align="center">
  A mod loader for the <a href="https://danidev.itch.io/karlson">itch.io version of Karlson</a>.<br>
  Install mods, manage your loadout and change game settings from one launcher.
</p>

<p align="center">
  <strong><a href="https://github.com/karlsonmodding/Loadson/releases/latest">Download Loadson</a></strong> &middot;
  <a href="https://github.com/karlsonmodding/Loadson/wiki">Wiki</a> &middot;
  <a href="https://discord.gg/5ZjzQk8">Discord</a> &middot;
  <a href="https://www.speedrun.com/karlson_itch_io">Speedrun.com</a>
</p>

## Install Loadson

1. Close Karlson and open the [latest release](https://github.com/karlsonmodding/Loadson/releases/latest).
2. Under **Assets**, download the ZIP for your copy of the game. Choose the Windows build that matches the game executable. `LoadsonMDK.zip` is for making mods.
3. Extract the contents directly into the game folder, alongside the game executable. Make sure `_Loadson.dll` is next to it.
4. Start the game using the instructions below. If Loadson updates its kernel, close the game and start it again when prompted.

| Platform | Download | How to start |
| --- | --- | --- |
| Windows | `Win64.zip` or `Win32.zip` | Run `Karlson.exe` as usual. |
| Linux | `Linux.zip` | Open a terminal in the game folder. Run `chmod +x run.sh` once, then launch with `./run.sh`. |
| macOS | `MacOS.zip` | Untested. Check the release notes for known limitations. |

> **Upgrading to v4?** The features below describe v4. If you're still on v3, some controls will look different. Mods that use `CrossModAPI` need an updated build from their author.

## Play without Loadson

Close Karlson first. You can leave Loadson and your mods installed.

- **Windows** — Open PowerShell in the game folder and run `.\Karlson.exe -vanilla`. You can also add ` -vanilla` after the closing quote in a shortcut's **Target** field.
- **Linux** — Run the game executable directly with `./Karlson_linux.x86_64`. Skip `run.sh` for this launch.

To play with Loadson again, launch `Karlson.exe` without the flag on Windows or use `./run.sh` on Linux.

## Install and play mods

1. Download a `.klm` file from a developer you trust.
2. In the launcher, choose **Install Mod** and select the file. The launcher also accepts older `.klmi` installers.
3. Check the box next to each mod you want to enable, then choose **Start Loadson**.

You can also use **Open Folder** to copy `.klm` files into your Mods folder and **Refresh** to rescan it. Uncheck a mod to disable it without deleting it.

Only one copy of a mod can be enabled at a time. Loadson checks the assembly name inside the file, so renaming it won't create a separate mod. To switch versions, disable the current copy first. If a file with the same name already exists in the destination folder, Loadson keeps both and adds a number to the file it moves.

Open **Configuration** to change resolution, monitor, graphics quality, windowed mode or keybinds. To play multiplayer, choose **Install KarlsonMP** or **Open KarlsonMP**. The launcher needs an internet connection to verify KarlsonMP each time you open it.

### Deciding which mods to trust

Legacy mods still work if they declare zero required mods. Loadson skips legacy packages that require other mods. Modern KLM formats (`-1` and `-2`) can bundle dependency DLLs.

Open **Info** in the launcher or **Details** in game to see a mod's version, signer, dependencies and update source. The details window also lists API references found in the main DLL. Those hints can include unused code or miss behavior that only appears at runtime.

A valid signature identifies the signer and confirms the signed contents haven't changed. Mods run with your user permissions, so only run code from sources you trust. Check the **signer** field separately from the displayed author name.

| Badge | Meaning |
| --- | --- |
| <img src="Launcher/Assets/BadgeUnsigned.png" width="22" alt="Orange exclamation mark"> | **Unsigned.** You haven't approved this file locally. |
| <img src="Launcher/Assets/BadgeLocal.png" width="22" alt="Orange check"> | **Unsigned, locally approved.** You've approved this exact file for Standard mode. Strict mode still blocks it. |
| <img src="Launcher/Assets/BadgeSigned.png" width="22" alt="Teal check"> | **Signed.** Loadson verified the developer certificate and mod signature. |
| <img src="Launcher/Assets/BadgeInvalid.png" width="22" alt="Red X"> | **Invalid signature.** Loadson blocks this file. Open **Info** to see why. |
| <img src="Launcher/Assets/BadgeApproved.png" width="22" alt="Blue double check"> | **Loadson verified.** A maintainer signed this build with the verification key. |
| <img src="Launcher/Assets/BadgeSpeedrun.png" width="22" alt="Blue stopwatch"> | **Speedrun approved.** This exact file matches a SHA-256 hash in your Loadson release. Check your category's current rules before submitting a run. |

Each package carries one signature. The stopwatch applies only to that mod build. It can't establish which other mods ran or whether the game files were modified.

Choose a policy under **Configuration → Mods**.

| Mode | How Loadson handles unsigned mods |
| --- | --- |
| **Standard** (default) | Asks before installing or running an unsigned mod. Remembers your approval until the file changes. |
| **Strict** | Only loads valid signed mods and speedrun-approved builds. Blocks legacy shared DLLs too. |
| **Permissive** | Allows unsigned mods without asking. |

Speedrun approval works offline in every mode and survives certificate expiry. All other builds with invalid signatures are blocked. A yellow **[UNSIGNED]** means at least one unsigned mod without speedrun approval is running. A green **[APPROVED]** appears when at least one mod is loaded, every loaded mod is speedrun-approved and UnityExplorer is absent.

### Updates and troubleshooting

- **Loadson updates** install as a complete release. You can cancel a check or download until file replacement begins. Checks time out after 60 seconds and downloads after 3 minutes. Choose **Retry** to check again or **Use installed files** to continue offline.
- **Integrity warnings** list files that differ from the last verified installation. Loadson saves the signed manifest in `Internal/installed.manifest` and checks it offline. If you did not expect a change, retry the update before launching.
- **Launcher errors** show the exception. Choose **Copy** to include it in a bug report, **Retry** to start the launcher again, or **Exit Game**.
- **Mod updates** are available for enabled signed or speedrun-approved mods with an update URL. Loadson asks before downloading and checks the mod ID and version. Signed updates must retain the signer. Speedrun-approved mods can only update to another approved build. You can skip the check for one launch or turn it off under **Configuration → Mods**.
- **Discord download stuck?** Choose **Continue without Discord**. You can play without Rich Presence.
- **Game won't start?** Try [starting Karlson without Loadson](#play-without-loadson). If the launcher opens, try disabling the last mod you added.
- **Still stuck?** Ask in [Discord](https://discord.gg/5ZjzQk8) or [report an issue](https://github.com/karlsonmodding/Loadson/issues/new). Include your platform, Loadson version and steps to reproduce the problem.

## For mod developers

Start with the [Mod Development Kit guide](MDK/README.md) to create a project, build locally or on GitHub Actions, and request a developer certificate. Use `ModBuilder.exe --add AnotherMod` to [build several mods in one solution](MDK/README.md#multiple-mods-in-one-solution). You can [offer automatic updates](MDK/README.md#offer-automatic-updates) by publishing a signed mod and its version file.

### Signing and verifying a mod

For a signed release, keep the four public files from your issuer together in a folder such as `certs`. These are `mod-ca.key`, `mod-ca.key.sig`, `developer-1.key` and `developer-1.key.sig`. Substitute your certificate serial and the path to your own encrypted RSA private key below. The certificate must match the assembly's exact name.

Run these commands from a terminal with OpenSSL on PATH. OpenSSL prompts for the passphrase. Distribute only the resulting signed KLM.

```powershell
.\ModBuilder.exe --sign MyMod.klm certs\developer-1.key "$env:USERPROFILE\keys\developer-private.pem" MyMod.signed.klm
.\ModBuilder.exe --verify MyMod.signed.klm
```

Verification also works without OpenSSL. It reports the certified developer ID and assembly name and exits with a nonzero status on failure. The launcher and runtime verify format `-2` offline using the embedded Loadson root and the packaged CA and developer certificates. Each certificate contains its RSA public key. Renew and sign again before either certificate expires.

The signature covers the developer certificate digest, mod DLL digest, dependency count, ordered dependency names, versions and DLL digests, and asset bundle digest. All digests use SHA-256. Display name, author, description and icon remain editable.

Loadson processes signed packages first, in ordinal file path order. The first accepted signed package reserves its assembly name and the exact bytes of its bundled dependencies. Loadson skips later packages that conflict with those reservations and logs the reason. Keep game and loader DLLs out of signed packages because those names may already be in use.

### Verifying a mod or approving it for speedruns (maintainers)

The [review guide](signing/REVIEWS.md) covers maintainer signing and speedrun approval. Use `bash signing/review.sh speedrun MyMod.klm` to print the entry for [SpeedrunApprovals.cs](signing/SpeedrunApprovals.cs). Publish a signed Loadson update to add or withdraw approval.

### Revoking a mod certificate (maintainers)

Edit [ModRevocations.cs](signing/ModRevocations.cs) and publish a signed Loadson update. To revoke developer certificate 51 issued by CA 42, add `(42, 51),` to `Developers`. To revoke every certificate from CA 42, add `42,` to `Issuers`. Use the serial on line 2 of each certificate. Keep prior revocations and issue replacements with fresh serials.

The launcher and runtime enforce the list in the installed release, including offline. Redistribute the rebuilt ModBuilder to update standalone verification. Older builds retain their previous list. Revocation applies to signed packages. Players can still run unsigned mods.

## Building and running Loadson locally

These steps are for contributors working on Loadson itself. For regular play, use the [published release](https://github.com/karlsonmodding/Loadson/releases). To make a mod, follow the [MDK guide](MDK/README.md).

### Build on Windows

Install Git, the .NET SDK, the .NET Framework 4.7.2 Developer Pack and the NuGet CLI (`nuget.exe`). From the repository root in PowerShell, run the same reference setup used by CI. Skip the clone if you already have the game assemblies in `lib`.

```powershell
git clone https://github.com/karlsonmodding/KarlsonFiles.git lib
nuget restore Loadson.sln
dotnet build Loadson.sln -c Release
```

You can build without a local Karlson installation or signing keys. Each project writes to its own `bin\Release` directory. Build the whole solution when changing the updater or GGMPatcher so the kernel embeds the new DLLs.

### Run a development build

Use a test copy of Karlson with Unity Doorstop installed. **All copies of Karlson under the same Windows account share `%APPDATA%\Loadson`.** Use a separate Windows account for isolation, or back up that folder first. The commands below replace three runtime DLLs in the current account.

Close Karlson, set `$game` to your test directory and run from the repository root after a successful build.

```powershell
$game = 'C:\Games\Karlson-Test'
$root = Join-Path $env:APPDATA 'Loadson'
$kernel = (Resolve-Path '.\Kernel\bin\Release\_Loadson.dll').Path
foreach ($folder in 'Internal\Loadson deps', 'Internal\Common deps', 'Mods\Disabled') {
    New-Item -ItemType Directory -Force -Path (Join-Path $root $folder) | Out-Null
}
Copy-Item '.\Launcher\bin\Release\Launcher.dll' "$root\Internal"
Copy-Item '.\Loadson\bin\Release\Loadson.dll' "$root\Internal"
Copy-Item '.\Loadson\bin\Release\0Harmony.dll' "$root\Internal\Loadson deps"
Push-Location $game
try {
    & '.\Karlson.exe' --doorstop-target-assembly $kernel -debug
} finally {
    Pop-Location
}
```

Doorstop uses the locally built kernel for this launch only. `-debug` skips the Loadson updater, including its release verification. Mod signature checks and mod update settings still apply. The copied DLLs stay in place after you exit. If you used your regular account, restore your backup before playing normally.

## Dependencies

- [Unity Doorstop](https://github.com/NeighTools/UnityDoorstop) loads the kernel when Karlson starts.
- [Harmony](https://github.com/pardeike/Harmony) patches game methods.
- [MonoMod](https://github.com/MonoMod/MonoMod) provides the native hooks used by GGMPatcher.
- [Mono.Cecil](https://github.com/jbevain/cecil) reads mod assembly metadata.
- [KarlsonFiles](https://github.com/karlsonmodding/KarlsonFiles) supplies game references at build time.
