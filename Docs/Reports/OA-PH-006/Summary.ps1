$ErrorActionPreference='Stop'
function Get-Quantile($Sample,[double]$Ratio){
    $ordered=@($Sample|ForEach-Object {[double]$_}|Sort-Object)
    if($ordered.Count){[math]::Round($ordered[[math]::Ceiling($Ratio*$ordered.Count)-1],3)}
}
foreach($case in 'land','water'){
    $data=Import-Csv "$PSScriptRoot/$case.csv"
    if($data.Count -ne 600){throw 'Wrong sample count'}
    foreach($start in 0,200,400){
        $sample=$data[($start+20)..($start+199)]
        $gpu=@($sample.gpu_ms|Where-Object {[double]$_ -gt 0})
        [pscustomobject]@{
            scene=$case;stage=$start;frames=$sample.Count
            p50=Get-Quantile $sample.ms .50;p95=Get-Quantile $sample.ms .95
            p99=Get-Quantile $sample.ms .99;max=Get-Quantile $sample.ms 1
            cpu=Get-Quantile $sample.cpu_ms .5;gpu=Get-Quantile $gpu .5;gpuCount=$gpu.Count
            stepUs=Get-Quantile $sample.step_us .5;rigUs=Get-Quantile $sample.rig_us .5;hudUs=Get-Quantile $sample.hud_us .5
            gcBytes=Get-Quantile $sample.gc_B .5;maxBytes=Get-Quantile $sample.total_B 1
        }
    }
}
