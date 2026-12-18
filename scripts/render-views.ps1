[CmdletBinding()]
param(
    [string]$PackagePath,
    [string]$AssetEditorRoot = $env:AssetEditorRoot,
    [switch]$NoBuild,
    [switch]$Showcase,
    [switch]$Batch1,
    [switch]$Batch2,
    [switch]$Batch3A,
    [switch]$Batch3B,
    [ValidateRange(15, 600)]
    [int]$TimeoutSeconds = 150,
    [ValidatePattern('^[A-Za-z0-9_.-]+$')]
    [string]$Case
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$repoPrefix = $repoRoot.TrimEnd('\') + '\'
$renderer = Join-Path $repoRoot 'Test.BetterUI.Renderer'
$project = Join-Path $renderer 'Test.BetterUI.Renderer.csproj'
$plugin = Join-Path $repoRoot 'BetterUI'
$projectXml = [xml](Get-Content -LiteralPath (Join-Path $plugin 'BetterUI.csproj') -Raw)
$version = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version').InnerText

function Confirm-RepositoryPath([string]$Path) {
    $fullPath = [IO.Path]::GetFullPath($Path)
    if (!$fullPath.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Use a path inside the BetterUI repository: $fullPath"
    }
    for ($dir = [IO.DirectoryInfo]::new($fullPath); $dir -and $dir.FullName -ne $repoRoot; $dir = $dir.Parent) {
        if ($dir.Exists -and ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "The path passes through a reparse point: $($dir.FullName)"
        }
    }
    $fullPath
}

if (!$AssetEditorRoot) { $AssetEditorRoot = Join-Path $repoRoot 'TheAssetEditor' }
if (!$PackagePath) { $PackagePath = Join-Path $repoRoot "package/better-ui-$version.zip" }
$hostRoot = Confirm-RepositoryPath (Resolve-Path -LiteralPath $AssetEditorRoot).Path
$hostBin = Join-Path $hostRoot 'AssetEditor/bin/Release/net10.0-windows'
$suite = if ($Batch3B) { 'batch3b-v' + $version } elseif ($Batch3A) { 'batch3a-v' + $version } elseif ($Batch2) { 'batch2-v' + $version } elseif ($Batch1) { 'batch1' } elseif ($Showcase) { 'showcase' } else { 'all-views' }
$qa = Confirm-RepositoryPath (Join-Path $repoRoot ".local/appearance-qa/$suite")
$run = Join-Path $qa ([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff') + '-' + $PID)
$reports = Join-Path $run 'views'
$pluginBin = Join-Path $run 'better-ui'
[IO.Directory]::CreateDirectory($pluginBin) | Out-Null
[IO.Directory]::CreateDirectory($reports) | Out-Null

if (!$NoBuild) {
    Confirm-RepositoryPath (Join-Path $renderer 'bin') | Out-Null
    Confirm-RepositoryPath (Join-Path $renderer 'obj') | Out-Null
    & dotnet build $project -c Release "-p:AssetEditorDir=$hostRoot/"
    if ($LASTEXITCODE -ne 0) { throw "Renderer build failed with exit code $LASTEXITCODE." }
}
$runner = Join-Path $renderer 'bin/Release/net10.0-windows/Test.BetterUI.Renderer.exe'
$releaseDll = Join-Path $plugin 'bin/Release/net10.0-windows/BetterUI.dll'
$package = (Resolve-Path -LiteralPath $PackagePath).Path
$archiveHash = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected = @('BetterUI.dll', 'BetterUI.deps.json', 'BetterUI.pdb', 'plugin.json')
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    if ($zip.Entries.Count -ne $expected.Count) { throw 'Unexpected package entry count.' }
    foreach ($name in $expected) {
        $entry = $zip.GetEntry($name)
        if ($null -eq $entry -or $entry.Length -eq 0) { throw "Missing package file: $name" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $pluginBin $name))
    }
} finally {
    $zip.Dispose()
}
$manifest = Get-Content -LiteralPath (Join-Path $pluginBin 'plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$buildManifest = Get-Content -LiteralPath (Join-Path $plugin 'bin/Release/net10.0-windows/plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$hostVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $hostBin 'AssetEditor.dll')).Version.ToString(3)
if ($manifest.id -cne 'better-ui' -or $manifest.version -cne $version -or $manifest.entryAssembly -cne $expected[0] -or
    !$manifest.assetEditorVersion -or $manifest.assetEditorVersion -cne $buildManifest.assetEditorVersion) {
    throw "Package manifest does not match the local BetterUI $version build."
}
if ($manifest.assetEditorVersion -cne $hostVersion) {
    Write-Warning "Testing a plugin built for AssetEditor $($manifest.assetEditorVersion) on AssetEditor $hostVersion."
}
$dllHash = (Get-FileHash -LiteralPath (Join-Path $pluginBin $expected[0]) -Algorithm SHA256).Hash.ToLowerInvariant()
if ($dllHash -cne (Get-FileHash -LiteralPath $releaseDll -Algorithm SHA256).Hash.ToLowerInvariant()) {
    throw 'The packaged DLL and local Release DLL differ. Rebuild the package before capturing.'
}

$stdout = Join-Path $reports 'renderer.stdout.log'
$stderr = Join-Path $reports 'renderer.stderr.log'
$launch = @($hostBin, $pluginBin, $reports) | ForEach-Object { '"{0}"' -f $_ }
if ($Batch3B) { $launch += '--batch3b' } elseif ($Batch3A) { $launch += '--batch3a' } elseif ($Batch2) { $launch += '--batch2' } elseif ($Batch1) { $launch += '--batch1' } elseif ($Showcase) { $launch += '--showcase' }
if ($Case) { $launch += $Case }
$process = Start-Process -FilePath $runner -ArgumentList $launch -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr
try {
    # Retain the process handle so Windows PowerShell can read the exit code after it exits.
    $null = $process.Handle
    if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
        if (!$process.HasExited) { Stop-Process -Id $process.Id }
        $last = Get-Content -LiteralPath $stdout -Tail 6 -Encoding UTF8
        throw "Renderer timed out. Last output: $($last -join [Environment]::NewLine)"
    }
    $status = $process.ExitCode
    if ($null -eq $status) { throw 'Windows did not return the renderer exit code.' }
} finally {
    $process.Dispose()
}

$reportPath = Join-Path $reports 'report.json'
if (!(Test-Path -LiteralPath $reportPath)) {
    Get-Content -LiteralPath $stderr -Encoding UTF8
    throw "Renderer exited with $status before writing a report in $reports."
}
$report = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($report.PluginSha256 -cne $dllHash) { throw 'The DLL loaded for rendering differs from the package.' }
[pscustomobject]@{ Package = $package; ZipSha256 = $archiveHash; LoadedDllSha256 = $dllHash; RendererExitCode = $status } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reports 'package.json') -Encoding UTF8
Get-ChildItem -LiteralPath $reports -Recurse -File -Filter '*.png' | Sort-Object FullName | ForEach-Object {
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $relative = $_.FullName.Substring($reports.Length + 1).Replace('\', '/')
    "$hash  $relative"
} | Set-Content -LiteralPath (Join-Path $reports 'images.sha256') -Encoding ASCII
Write-Output "Report: $reportPath"
Write-Output "ZIP SHA-256: $archiveHash"
Write-Output "Loaded DLL SHA-256: $dllHash"
if ($status -ne 0) { throw "The render suite reported issues. See $reportPath." }
