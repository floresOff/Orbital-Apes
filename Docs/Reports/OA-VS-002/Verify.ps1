# Run in a folder containing one complete -oaOceanBench capture.
# Optional -MovieFolder points at the separate -oaOceanFilm run.
param([string]$MovieFolder)
$ErrorActionPreference="Stop"

$series=Import-Csv profile.csv
if($series.Count -ne 4200){throw "Incomplete profile"}
foreach($set in $series|Group-Object -Property site,tier,cut){
    if($set.Count -ne 200){throw "Incomplete sample $($set.Name)"}
    $row=@($set.Name)
    foreach($field in 'ms','cpuMs','gpuMs'){
        $data=@($set.Group|ForEach-Object {[double]$_.$field}|Where-Object {$_ -gt 0}|Sort-Object)
        if(!$data.Count){throw "Timing unavailable $field"}
        foreach($q in 0.50,0.95,0.99){
            $row+=[Math]::Round($data[[Math]::Ceiling($data.Count*$q)-1],3)
        }
        $row+=$data.Count
    }
    $row -join ' | '
}
if(Import-Csv settled.csv|Where-Object {[int]$_.pending -ne 0}){throw "Queue still working"}
$bounce=Import-Csv bounce.csv
if($bounce.Count -ne 5){throw "Missing GI test"}
foreach($sample in $bounce){
    if([int]$sample.lit -le 0){throw "Unlit radiance buffer"}
    if($sample.region -eq 'Glacier' -and ([int]$sample.increased -le 0 -or [int]$sample.sumR -le 0)){
        throw "No positive contribution on glacier"
    }
}

# An identical pair means the switch or the render failed. A difference
# alone cannot prove physically correct reflection or shadow shape.
foreach($pair in 'BasaltEmitter SnowEmitter','Finish IceMatte','Beach WaterMatte','Hard Finish','Direct Air','Direct Bounce','Quality1 Quality3'){
    $names=$pair.Split(' ')
    if((Get-FileHash ($names[0]+'.jpg')).Hash -eq (Get-FileHash ($names[1]+'.jpg')).Hash){throw "Identical pair $pair"}
}
if($MovieFolder){
    $track=Import-Csv (Join-Path $MovieFolder 'track.csv')
    if($track.Count -ne 2304){throw "Incomplete flight"}
    $maxStep=0
    for($i=0;$i -lt $track.Count;$i++){
        $p=$track[$i]
        foreach($name in 'lat','lon','agl','heading','tilt','speed'){
            $value=[double]$p.$name
            if([double]::IsInfinity($value) -or [double]::IsNaN($value)){throw "Invalid $name at $i"}
        }
        if([int]$p.frame -ne $i -or [double]$p.agl -lt 1 -or [Math]::Abs([double]$p.lat) -gt 90){throw "Invalid pose $i"}
        $maxStep=[Math]::Max([double]$maxStep,[double]$p.speed/24)
    }
    "Largest camera step $maxStep m"
    for($i=0;$i -lt 4512;$i++){
        $file=Join-Path $MovieFolder ('f{0:D5}.jpg' -f $i)
        if(!(Test-Path -LiteralPath $file)){throw "Frame $i missing"}
    }
}
"Checks passed"
