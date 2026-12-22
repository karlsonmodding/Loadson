# Building and signing a Loadson mod

## Build locally

Extract **LoadsonMDK.zip** on Windows. Install Git for Windows, the .NET SDK and the .NET Framework 4.7.2 Developer Pack. From the extracted folder in PowerShell, choose a unique assembly name and run

```powershell
.\ModBuilder.exe --init MyMod
dotnet build LoadsonMod.sln -c Release
```

Setup clones KarlsonFiles and installs the bundled API references. Edit `Mod.cs`, `metadata.txt` and `icon.png`, then repeat the build command. Copy `MyMod.klm` to `%APPDATA%\Loadson\Mods`. Closed-source projects can build and sign entirely on your PC.

## Build on GitHub

Commit the initialized folder, including `LoadsonMod.csproj`, `ModBuilder.exe`, `api/`, and the hidden `.github` folder. Push to `main` or open a pull request. Under **Actions → Build mod**, download **unsigned-mod**. Run `.\ModBuilder.exe --init` after cloning an existing project locally.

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

Save the returned `mod-ca.key`, `mod-ca.key.sig`, `developer-1.key` and `developer-1.key.sig` in `certs/`. Substitute your actual serial for `1`. These four public files can be committed. Keep one developer certificate in this folder.

## Sign locally

From the project in Git Bash, run

```bash
./ModBuilder.exe --sign MyMod.klm certs/developer-1.key "$HOME/MyMod-keys/developer-private.pem" MyMod.signed.klm
./ModBuilder.exe --verify MyMod.signed.klm
```

Check the reported assembly and signer. Distribute only the signed KLM. Renew before expiration and contact the maintainer immediately if the key leaks.

## Offer automatic updates

Add this assembly attribute in `Properties/AssemblyInfo.cs` with a stable direct HTTPS link to your signed package. Use a URL without redirects, a query string or a fragment.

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

Choose **Actions → Build mod → Run workflow**, select `main` and enable signing. Review the commit before approving. Download **signed-mod**. The signing job checks the bundled ModBuilder hash and verifies the result. Update the workflow and ModBuilder together when upgrading the MDK.
