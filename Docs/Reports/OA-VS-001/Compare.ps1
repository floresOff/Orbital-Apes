param([string]$Folder=".",[string]$Ffmpeg="ffmpeg")
$ErrorActionPreference="Stop"
$Ffmpeg=(Get-Command $Ffmpeg).Source
Push-Location -LiteralPath $Folder
try {
    $rows=foreach($site in 'Rock','Desert','Snow','Plain','Beach'){
        foreach($variant in 'repeat','0','1','3'){
            $suffix=if($variant -eq 'repeat'){''}else{$variant}
            $ref=$site+'2.jpg'
            $test=$site+$suffix+'.jpg'
            $stats=& $Ffmpeg -hide_banner -i $ref -i $test -lavfi "ssim" -f null - 2>&1
            if($LASTEXITCODE){throw "decode $test"}
            $line=($stats|Select-String 'All:([0-9.]+)'|Select-Object -Last 1)
            if(!$line){throw "no SSIM $test"}
            [pscustomobject]@{site=$site;highVs=$variant;ssim=$line.Matches[0].Groups[1].Value}
        }
    }
    $rows|Export-Csv -Path 'comparison.csv' -NoTypeInformation -Encoding utf8
}
finally { Pop-Location }
