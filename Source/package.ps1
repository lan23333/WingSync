param([ValidatePattern('^\d+\.\d+\.\d+(?:-preview)?$')][string]$Version)
$ErrorActionPreference = 'Stop'
$versionDeclaration = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Mods.cs') -Raw
$versionMatch = [regex]::Match($versionDeclaration, 'WingVersion\s*=\s*"([^"]+)"')
if (!$versionMatch.Success) { throw 'Wing Sync version missing in Mods.cs.' }
$buildVersion = $versionMatch.Groups[1].Value
if ($Version -and $Version -cne $buildVersion) { throw "Package version must match the helper build ($buildVersion)." }
$Version = $buildVersion
$repo = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.cmd')
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dist = Join-Path $repo 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$target = Join-Path $dist "WingSync-v$Version-win-x64.zip"
$files = @('ModSync/Install.cmd','ModSync/Play.cmd','ModSync/Uninstall.cmd',
    'ModSync/NDIV-ModSync.exe','ModSync/LiveMods.gd','ModSync/WingSync.gd','ModSync/KeepUI.gd','README.md','README.zh-CN.md','docs/native-asset-support.md','docs/lobby-switch.md','docs/lobby-switch.zh-CN.md','docs/compat-0713.md')
# Never zip a deployed folder. Keep this allowlist narrow even for a local build.
$outFile = [IO.File]::Open($target,[IO.FileMode]::CreateNew)
try {
    $zip = [IO.Compression.ZipArchive]::new($outFile,[IO.Compression.ZipArchiveMode]::Create,$true)
    try {
        foreach ($file in $files) {
            $source = Get-Item -LiteralPath (Join-Path $repo $file)
            if ($source.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link at $file" }
            $entry = if ($file.StartsWith('docs/')) { 'ModSync/' + $file } else { 'ModSync/' + $source.Name }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$source.FullName,$entry)
        }
    } finally { $zip.Dispose() }
} finally { $outFile.Dispose() }
$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$target.sha256","$hash  $([IO.Path]::GetFileName($target))"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output $target
Write-Output $hash
