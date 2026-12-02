param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$root = [System.IO.Path]::GetFullPath($Directory)
$manifest = Get-Content (Join-Path $root 'manifest.json') -Raw | ConvertFrom-Json
$gpuPath=Join-Path $root 'gpu.ndjson'
$gpu = if(Test-Path -LiteralPath $gpuPath){@(Get-Content -LiteralPath $gpuPath | ForEach-Object { $_ | ConvertFrom-Json })}else{@()}
$rows = @()
foreach ($name in $manifest.runs) {
    $run = Get-Content (Join-Path $root ($name + '.json')) -Raw | ConvertFrom-Json
    foreach ($stage in $run.results) {
        if (-not $stage.focused) { throw "Unfocused run: $name / $($stage.stage)" }
        if ($stage.rasterError) { throw "Graph worker fallback: $name / $($stage.stage): $($stage.rasterError)" }
        if ($stage.directError -or ($stage.rendererRequested -eq 'direct2d' -and -not $stage.hardware)) { throw "Direct2D hardware validation failed: $name" }
        $ui = if ($run.mode -eq 'native') { $stage } else { $stage.ui }
        if ($run.mode -eq 'webview' -and $ui.visibility -ne 'visible') { throw "Hidden web graph: $name" }
        $resources = $stage.resources
        $gpuSamples = @()
        foreach ($sample in $gpu) {
            if ($sample.PSObject.Properties.Name -contains 'validCounters' -and $sample.validCounters -eq 0) { continue }
            $time = [DateTime]$sample.utc
            if ($time -lt [DateTime]$resources.startedAtUtc -or $time -gt [DateTime]$resources.endedAtUtc) { continue }
            $engines = @{}
            foreach ($value in $sample.values) {
                if ($value.instance -match '^pid_(\d+)_(.*)$' -and [int]$Matches[1] -in $resources.processIds) {
                    $key = $Matches[2]
                    $engines[$key] += [double]$value.value
                }
            }
            $gpuSamples += if ($engines.Count) { ($engines.Values | Measure-Object -Maximum).Maximum } else { 0 }
        }
        $rows += [pscustomobject]@{
            run=$name; mode=$run.mode; renderer=if($stage.rendererUsed){$stage.rendererUsed}else{$run.mode};clears=$run.clearsPerBoss; variation=if($run.dataset.variation){$run.dataset.variation}else{'standard'};stage=$stage.stage
            cpuPercent=[double]$resources.cpuMachinePercent; privateMiB=[double]$resources.privateMeanMiB; privatePeakMiB=[double]$resources.privatePeakMiB
            inputHz=[double]$ui.heartbeat.perSecond; inputGapP95ms=[double]$ui.heartbeat.p95GapMs; inputMaxGapMs=[double]$ui.heartbeat.maxGapMs; longInputGaps=$ui.heartbeat.gapsOver50ms
            graphUpdatesHz=[double]$ui.graphUpdates.perSecond; graphGapP95ms=[double]$ui.graphUpdates.p95GapMs
            rasterAgeP95ms=if($run.mode -eq 'native'){$stage.rasterAgeP95Ms}else{$null}
            gpuMeanPercent=if($gpuSamples.Count){($gpuSamples|Measure-Object -Average).Average}else{$null}
            gpuPeakPercent=if($gpuSamples.Count){($gpuSamples|Measure-Object -Maximum).Maximum}else{$null}
            gpuSamples=$gpuSamples.Count
        }
    }
}
$rows | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $root 'summary.json')
$rows | Export-Csv (Join-Path $root 'summary.csv') -NoTypeInformation
$table = @('| Profile | Requested clears | Workload | Renderer | CPU % | Private MiB | Input Hz | Input p95 ms | GPU %* |','|---|---:|---|---|---:|---:|---:|---:|---:|')
foreach ($group in $rows | Group-Object variation,clears,stage,renderer) {
    $items=$group.Group
    function Mean($field) { [math]::Round(($items | Measure-Object $field -Average).Average,1) }
    $gpuText=if(($items.gpuSamples|Measure-Object -Sum).Sum -gt 0){Mean 'gpuMeanPercent'}else{'n/a'}
    $table += "| $($items[0].variation) | $($items[0].clears) | $($items[0].stage) | $($items[0].renderer) | $(Mean 'cpuPercent') | $(Mean 'privateMiB') | $(Mean 'inputHz') | $(Mean 'inputGapP95ms') | $gpuText |"
}
$table | Set-Content (Join-Path $root 'table.md')
$table
