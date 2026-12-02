param([string]$Output)
$ErrorActionPreference = 'Stop'
$gpuOutput = [System.IO.Path]::GetFullPath($Output)
$stopFile = Join-Path $gpuOutput 'stop-gpu'
$logFile = Join-Path $gpuOutput 'gpu.ndjson'
while (-not (Test-Path -LiteralPath $stopFile)) {
    $reading = Get-Counter -Counter '\GPU Engine(*)\Utilization Percentage' -SampleInterval 1 -MaxSamples 1 -ErrorAction SilentlyContinue -ErrorVariable counterErrors
    $valid = @($reading.CounterSamples | Where-Object { $_.Status -eq 0 -and [double]::IsFinite($_.CookedValue) })
    $values = @($valid | Where-Object CookedValue -gt 0 | ForEach-Object { @{instance=$_.InstanceName;value=$_.CookedValue} })
    @{utc=[DateTime]::UtcNow.ToString('O');validCounters=$valid.Count;errors=@($counterErrors|ForEach-Object{$_.ToString()});values=$values} | ConvertTo-Json -Compress -Depth 4 | Add-Content -LiteralPath $logFile
}
