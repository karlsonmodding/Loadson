$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path $PSScriptRoot
$builder = Join-Path $PSScriptRoot 'bin\Release\ModBuilder.exe'
$hash = (Get-FileHash $builder).Hash

# Only ship template files and outputs from this build.
$files = @{}
foreach ($name in '.gitattributes', '.gitignore', 'LoadsonMod.sln', 'metadata.txt', 'Mod.cs', 'icon.png', 'Properties/AssemblyInfo.cs', 'exportBundle.cs', 'README.md') {
    $files[$name] = Join-Path $root "MDK/$name"
}
$files['ModBuilder.exe'] = $builder
foreach ($extension in 'dll','xml') {
    $files["api/LoadsonAPI.$extension"] = Join-Path $root "Loadson/bin/LoadsonAPI/Loadson.$extension"
    $files["api/Loadson.Net.$extension"] = Join-Path $root "Loadson.Net/bin/LoadsonAPI/Loadson.Net.$extension"
}
$template = Get-Content -Raw (Join-Path $root 'MDK/.github/workflows/build.yml')
$workflow = Join-Path $PSScriptRoot 'obj/build.yml'
[IO.File]::WriteAllText($workflow, $template.Replace('__BUILDER_SHA256__', $hash))
$files['.github/workflows/build.yml'] = $workflow
$temp = Join-Path $PSScriptRoot ('obj/' + [guid]::NewGuid().ToString() + '.zip')
$zip = [IO.Compression.ZipFile]::Open($temp, 'Create')
try {
    foreach ($entry in $files.GetEnumerator()) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key) | Out-Null
    }
} finally {
    $zip.Dispose()
}
Move-Item -LiteralPath $temp -Destination (Join-Path $root 'LoadsonMDK.zip') -Force
