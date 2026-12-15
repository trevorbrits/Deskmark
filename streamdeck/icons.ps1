param([string]$Folder)
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Path $Folder -Force | Out-Null
function Write-DeckIcon([string]$Kind, [string]$File, [int]$Size, [string]$Color) {
    $bitmap=[System.Drawing.Bitmap]::new($Size,$Size)
    $g=[System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode='AntiAlias'
    $pen=[System.Drawing.Pen]::new([System.Drawing.Color]::White,2.2)
    $pen.LineJoin='Round'
    $pen.StartCap='Round'
    $pen.EndCap='Round'
    try {
        if ($Color) {
            $g.Clear([System.Drawing.ColorTranslator]::FromHtml($Color))
            $dimension=if ($Kind -eq 'plugin') { $Size*0.74 } else { $Size*0.47 }
            $top=if ($Kind -eq 'plugin') { 0.13 } else { 0.055 }
            $g.TranslateTransform((($Size-$dimension)/2),($Size*$top))
            $g.ScaleTransform(($dimension/28),($dimension/28))
        } else {
            $g.ScaleTransform(($Size/28),($Size/28))
        }
        switch ($Kind) {
            {$_ -in 'layout','plugin'} {
                $g.DrawRectangle($pen,3,3,22,22)
                $g.DrawLine($pen,14,3,14,25)
                $g.DrawLine($pen,14,14,25,14)
                if ($Color) { $g.FillRectangle([System.Drawing.Brushes]::Aquamarine,17,17,5,5) }
            }
            'launch' {
                $g.DrawLine($pen,3,5,12,5)
                $g.DrawLine($pen,3,5,3,25)
                $g.DrawLine($pen,3,25,23,25)
                $g.DrawLine($pen,23,25,23,16)
                $g.DrawLine($pen,10,18,25,3)
                $g.DrawLine($pen,25,3,16,3)
                $g.DrawLine($pen,25,3,25,12)
            }
            'game' {
                $g.DrawLine($pen,8,6,20,6)
                $g.DrawBezier($pen,8,6,1,4,-1,32,8,19)
                $g.DrawBezier($pen,20,6,27,4,29,32,20,19)
                $g.DrawLine($pen,8,19,20,19)
                $g.DrawLine($pen,6,13,11,13)
                $g.DrawLine($pen,8,11,8,15)
                $g.FillEllipse([System.Drawing.Brushes]::White,16,13,3,3)
                $g.FillEllipse([System.Drawing.Brushes]::White,19,10,3,3)
            }
            'undo' {
                $g.DrawLine($pen,3,11,11,4)
                $g.DrawLine($pen,3,11,11,18)
                $g.DrawBezier($pen,3,11,16,8,24,12,25,23)
            }
        }
        $bitmap.Save((Join-Path $Folder ($File+'.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $pen.Dispose(); $g.Dispose(); $bitmap.Dispose() }
}
$colors=@{layout='#5546D9';launch='#067765';game='#9B326A';undo='#255C91'}
foreach ($n in 1,2) {
    $suffix=if ($n -eq 2) {'@2x'} else {''}
    Write-DeckIcon plugin ('plugin'+$suffix) (256*$n) '#5546D9'
    foreach ($kind in $colors.Keys) {
        Write-DeckIcon $kind ($kind+$suffix) (28*$n) ''
        Write-DeckIcon $kind ($kind+'-key'+$suffix) (72*$n) $colors[$kind]
    }
}
