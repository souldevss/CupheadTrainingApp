param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$SkipBuild,
    [string]$ApplicationDirectory
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'NativeUI'), (Join-Path $projectRoot 'Services') -Filter '*.cs' -File
$source = ($sourceFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
$design = Get-Content -LiteralPath (Join-Path $projectRoot 'NativeUI/design.json') -Raw | ConvertFrom-Json
$translations = Get-Content -LiteralPath (Join-Path $projectRoot 'NativeUI/translations.json') -Raw | ConvertFrom-Json
$keys = [regex]::Matches($source, '"((?:autolog|nav|ui|training|personal|info|header|result|host|backup|fun|table)\.[a-z0-9.-]+)"') |
    ForEach-Object { $_.Groups[1].Value } | Where-Object { $_ -notmatch '\.(png|jpg|json|txt|db)$' } | Sort-Object -Unique
foreach ($key in $keys) {
    foreach ($language in @('en', 'pt-BR')) {
        if ($null -eq $translations.$language.PSObject.Properties[$key]) {
            throw "Missing $language translation: $key"
        }
    }
    $english = [regex]::Matches($translations.en.$key, '\{[^}]+\}').Value | Sort-Object -Unique
    $portuguese = [regex]::Matches($translations.'pt-BR'.$key, '\{[^}]+\}').Value | Sort-Object -Unique
    if (($english -join ',') -ne ($portuguese -join ',')) {
        throw "Translation placeholders differ: $key"
    }
}

$assetRoot = Join-Path $projectRoot 'Assets'
$portraits = @($design.cards.PSObject.Properties | ForEach-Object { [Uri]::UnescapeDataString($_.Value.src) })
foreach ($portrait in $portraits) {
    if (-not (Test-Path -LiteralPath (Join-Path $projectRoot $portrait) -PathType Leaf)) {
        throw "Missing boss portrait: $portrait"
    }
}
foreach ($asset in Get-ChildItem -LiteralPath $assetRoot -File -Recurse) {
    $relative = $asset.FullName.Substring($projectRoot.Length + 1).Replace('\', '/')
    if ($relative -notin $portraits -and -not $source.Contains($asset.Name)) {
        throw "Asset has no native reference: $relative"
    }
}

$documents = @(Join-Path $projectRoot 'README.md'; Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md') +
    @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'NativeUI'), (Join-Path $projectRoot 'release-notes') -Filter '*.md' -File | Select-Object -ExpandProperty FullName)
foreach ($document in $documents) {
    $text = Get-Content -LiteralPath $document -Raw
    foreach ($match in [regex]::Matches($text, '\]\(([^)]+)\)')) {
        $link = $match.Groups[1].Value
        if ($link -match '^(https?:|mailto:|#)') { continue }
        $target = Join-Path (Split-Path -Parent $document) ([Uri]::UnescapeDataString($link.Split('#')[0]))
        if (-not (Test-Path -LiteralPath $target)) { throw "Broken documentation link in $document`: $link" }
    }
}

if (-not $SkipBuild -and -not $ApplicationDirectory) {
    dotnet build (Join-Path $projectRoot 'CupheadTrainingApp.csproj') -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}
$output = if ($ApplicationDirectory) { (Resolve-Path -LiteralPath $ApplicationDirectory).Path } else { Join-Path $projectRoot "bin/$Configuration/net8.0-windows" }
$program = Join-Path $output 'CupheadTrainingApp.exe'
$smoke = Start-Process -FilePath $program -ArgumentList '--smoke' -WorkingDirectory $output -WindowStyle Hidden -PassThru
try {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while (-not $smoke.WaitForExit(1000)) {
        if ($watch.Elapsed.TotalSeconds -ge 120) { throw "Smoke timed out. Process ID: $($smoke.Id)" }
    }
    if ($smoke.ExitCode -ne 0) {
        $errorFile = Join-Path $output 'smoke-error.txt'
        if (Test-Path -LiteralPath $errorFile) { throw (Get-Content -LiteralPath $errorFile -Raw) }
        throw "Smoke exited with code $($smoke.ExitCode)."
    }
}
finally { $smoke.Dispose() }
$result = Join-Path $output 'screenshots/result.txt'
if (-not (Test-Path -LiteralPath $result)) { throw 'Smoke did not produce a result.' }
Get-Content -LiteralPath $result
Write-Host "PASS: $($keys.Count) translation keys, runtime assets, and documentation links."
