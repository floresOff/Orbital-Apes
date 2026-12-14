param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../Reports/OA-UI-001'
$inv=[Globalization.CultureInfo]::InvariantCulture
function Read-MeasureColumn($samples,$field){
    foreach($row in $samples){[double]::Parse($row.$field,$inv)}
}
function Format-Measure($value){$value.ToString('0.###',$inv)}
$summary=foreach($group in (Import-Csv $Source | Where-Object {$_.page -like '*-sample'} | Group-Object page)){
    $r=$group.Group
    $ms=@(Read-MeasureColumn $r 'ms'|Sort-Object)
    function Get-AverageReading($col){Format-Measure ((Read-MeasureColumn $r $col|Measure-Object -Average).Average)}
    function Get-PercentileReading($p){Format-Measure $ms[[math]::Ceiling($ms.Count*$p)-1]}
    [pscustomobject]@{
        page=$group.Name.Replace('-sample','')
        n=$ms.Count
        fps=Format-Measure (1000/($ms|Measure-Object -Average).Average)
        p50=Get-PercentileReading .5
        p95=Get-PercentileReading .95
        p99=Get-PercentileReading .99
        max=Format-Measure $ms[-1]
        retained_us=Get-AverageReading 'retained_us'
        imgui_us=Get-AverageReading 'imgui_us'
        layout_peak_us=Format-Measure ((Read-MeasureColumn $r 'rebuild_us'|Measure-Object -Maximum).Maximum)
        gc_B=Get-AverageReading 'gc_B'
        memory_MiB=Format-Measure ((Read-MeasureColumn $r 'total_B'|Measure-Object -Maximum).Maximum/1MB)
        draws=Get-AverageReading 'draws'
    }
}
$summary|Export-Csv (Join-Path $root 'timing.csv') -NoTypeInformation -Encoding utf8
$stream=[IO.File]::Create((Join-Path $root 'frames.csv.gz'))
$gzip=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionMode]::Compress)
try{
    $bytes=[IO.File]::ReadAllBytes((Resolve-Path $Source))
    $gzip.Write($bytes,0,$bytes.Length)
}finally{$gzip.Dispose();$stream.Dispose()}
$summary|Select-Object page,n,fps,p50,p95,p99,max,retained_us,imgui_us,gc_B|Format-Table -AutoSize
