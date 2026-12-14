param(
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version = '1.6.3'
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = Join-Path $projectRoot 'artifacts'
$packageName = "CupheadTrainingApp-$Version-win-x64"
$publishDirectory = Join-Path $artifactRoot $packageName

if (Test-Path -LiteralPath $publishDirectory) {
    throw "Output already exists: $publishDirectory. Use a clean checkout or a new version."
}

dotnet publish (Join-Path $projectRoot 'CupheadTrainingApp.csproj') `
    --configuration Release --runtime win-x64 --self-contained true `
    --output $publishDirectory "-p:Version=$Version" `
    -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

foreach ($required in @('CupheadTrainingApp.exe', 'design.json', 'translations.json', 'Web/app-shell.html', 'Assets/fonts/cuphead-vogue-bold.ttf', 'Assets/sfx/category_select.wav', 'e_sqlite3.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory $required))) {
        throw "Published package is missing $required"
    }
}

if (Get-ChildItem -LiteralPath $publishDirectory -Filter '*WebView2*' -File) {
    throw 'The native package must not contain a WebView2 runtime dependency.'
}

Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $publishDirectory
Copy-Item -LiteralPath (Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md') -Destination $publishDirectory
$archive = Join-Path $artifactRoot "$packageName.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$compression = [IO.Compression.CompressionLevel]::Optimal
if ([Enum]::IsDefined([IO.Compression.CompressionLevel], 'SmallestSize')) {
    $compression = [IO.Compression.CompressionLevel]::SmallestSize
}
[IO.Compression.ZipFile]::CreateFromDirectory($publishDirectory, $archive, $compression, $true)
# Test the self-contained executable after archiving so diagnostic screenshots stay out of the ZIP.
& (Join-Path $PSScriptRoot 'Verify.ps1') -ApplicationDirectory $publishDirectory
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $packageName.zip" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
Write-Host "Package: $archive"
$archiveBytes = (Get-Item -LiteralPath $archive).Length
$installedBytes = (Get-ChildItem -LiteralPath $publishDirectory -Recurse -File |
    Where-Object { -not $_.FullName.StartsWith((Join-Path $publishDirectory 'screenshots') + [IO.Path]::DirectorySeparatorChar) } |
    Measure-Object -Property Length -Sum).Sum
Write-Host ("Download: {0:N2} MB; installed: {1:N2} MB" -f ($archiveBytes / 1MB), ($installedBytes / 1MB))

