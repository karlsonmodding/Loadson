# Building and signing Loadson mods

## Build locally

Extract **LoadsonMDK.zip** on Windows. Install Git for Windows, the .NET SDK and the .NET Framework 4.7.2 Developer Pack. From the extracted folder in PowerShell, choose a unique assembly name and run

```powershell
.\ModBuilder.exe --init MyMod
dotnet build LoadsonMod.sln -c Release
```

The MDK supports Release builds only. Setup clones KarlsonFiles once for the solution and installs the bundled API references. Edit `MyMod/Mod.cs`, `MyMod/metadata.txt` and `MyMod/icon.png`. Place an optional `assetbundle` beside them. Build again and copy `MyMod.klm` from the solution root to `%APPDATA%\Loadson\Mods`. Closed-source projects can build and sign entirely on your PC.

ModBuilder packages the project's top-level Copy Local DLLs. Add managed dependencies as project or NuGet references. Loose DLLs placed in `bin/Release` are ignored. The game, Loadson and Harmony are already available at runtime, and the publicizer runs only during the build.

When upgrading an existing project, update `ModBuilder.exe` and the CI workflow together. Generate a fresh project with `--add` and copy its two default `PackageReference` entries and `PackageMod` target into your existing project, replacing the old ones. Keep your own references.

## Multiple mods in one solution

Run these commands from the same folder to add more mods and build them together.

```powershell
.\ModBuilder.exe --add TimerFix
.\ModBuilder.exe --add NoCameraShake
dotnet build LoadsonMod.sln -c Release
```

Each project gets its own source, assembly version, metadata, icon, bundle and DLL dependencies. The solution shares `lib/` and `ModBuilder.exe`. To build just one mod, run `dotnet build TimerFix/TimerFix.csproj -c Release`. Customize `template/` to reuse your author name, icon or boilerplate in future projects.

For speedrun categories, distribute each mod separately so runners can choose their combination. Unsigned builds are eligible for review. The build prints each package's SHA-256. Submit the exact files you intend to distribute for approval. Rebuilding or signing can change their hashes.

## Build on GitHub

Commit the solution, project folders, `ModBuilder.exe`, `api/`, `template/` and the hidden `.github` folder. Push to `main` or open a pull request. Under **Actions → Build mod**, download **unsigned-mod** for all KLMs and `SHA256SUMS`. Run `.\ModBuilder.exe --init` after cloning an existing solution locally to restore references.

## Request a developer certificate

In Git Bash, create a fresh key outside the repo. Use a unique passphrase and back up the encrypted private key separately from it. Choose a new directory for each new key.

```bash
(
  set -euo pipefail
  umask 077
  mkdir "$HOME/MyMod-keys"
  cd "$HOME/MyMod-keys"
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -aes-256-cbc -out developer-private.pem
  openssl pkey -in developer-private.pem -pubout -out developer-public.pem
  openssl pkey -pubin -in developer-public.pem -outform DER | openssl dgst -sha256
)
```

Send the Loadson maintainer **developer-public.pem**, your developer ID and the exact assembly name (`MyMod`). Confirm the printed fingerprint through a trusted channel. Keep the private PEM and passphrase to yourself.

Save the returned `mod-ca.key`, `mod-ca.key.sig`, `developer-1.key` and `developer-1.key.sig` in `certs/`. Substitute your actual serial for `1`. These public files can be committed. Keep one current developer certificate per assembly. The included CI workflow uses one signing key, so request a separate certificate for each assembly using that public key.

## Sign locally

Local signing looks for `openssl.exe` on PATH and then in the default Git for Windows installation. If you installed Git elsewhere, use Git Bash. From the project in Git Bash, run

```bash
./ModBuilder.exe --sign MyMod.klm certs/developer-1.key "$HOME/MyMod-keys/developer-private.pem" MyMod.signed.klm
./ModBuilder.exe --verify MyMod.signed.klm
```

Check the reported assembly and signer. Distribute only the signed KLM. Renew before expiration and contact the maintainer immediately if the key leaks.

## Offer automatic updates

Add this assembly attribute in your mod's `Properties/AssemblyInfo.cs` with a stable direct HTTPS link to your signed package. Use a URL without redirects, a query string or a fragment.

```csharp
[assembly: System.Reflection.AssemblyMetadata("Loadson.UpdateUrl", "https://example.org/mods/MyMod.klm")]
```

Increase `AssemblyVersion` for each release before compiling. Signing writes a companion `.klm.version` file. Publish the signed KLM first, then its version file at the same URL with `.version` appended. Use the same published filename for both, even if your local output is called `MyMod.signed.klm`.

Loadson checks enabled signed mods when starting. Players choose whether to download each update. The package must be at most 128 MiB and match the advertised newer version, developer ID and assembly name. Players can turn checks off under **Configuration > Mods**.

## Sign on GitHub (optional)

Protect `main` and require review of workflow and ModBuilder changes. Create the [GitHub environment](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments) **mod-signing**, restrict it to the `main` branch and enable required reviewers where available. If your plan lacks environment protection, sign locally.

With GitHub CLI authenticated, replace `OWNER/REPO` and run in Git Bash. This uploads the unencrypted signing key as an environment secret. Anyone who controls the signing workflow could use it.

```bash
(
  set +x
  set -eo pipefail
  key=$(openssl pkcs8 -topk8 -nocrypt -outform DER -in "$HOME/MyMod-keys/developer-private.pem" | openssl base64 -A)
  printf '%s' "$key" | gh secret set MOD_SIGNING_KEY --repo OWNER/REPO --env mod-signing
)
```

Choose **Actions → Build mod → Run workflow**, select `main` and enable signing. Enter one assembly name or leave it blank to sign every mod. Review the commit before approving. Download **signed-mod** for the selected KLMs, version files and their package hashes. The signing job checks the bundled ModBuilder hash and verifies each result. Update the workflow and ModBuilder together when upgrading the MDK.
