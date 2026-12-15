# Before/after and view sheets from the Unity renders: sheets.ps1 VexaGT,OrinStradale,TaigaTrekker
param([string[]]$Cars)
Add-Type -AssemblyName System.Drawing
$root = Join-Path $PSScriptRoot '..\CarDesign\renders_v2' | Resolve-Path
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'; $q = New-Object Drawing.Imaging.EncoderParameters 1; $q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), 90L
function New-Sheet($items, $cols, $w, $h, $out) {   # items: path|label
    $rows = [math]::Ceiling($items.Count / $cols); $b = New-Object Drawing.Bitmap ($cols * $w), ($rows * $h); $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'; $f = New-Object Drawing.Font 'Segoe UI', ($h / 24), ([Drawing.FontStyle]::Bold)
    for ($i = 0; $i -lt $items.Count; $i++) { $p, $t = $items[$i] -split '\|'; $x = ($i % $cols) * $w; $y = [math]::Floor($i / $cols) * $h; if (Test-Path $p) { $m = [Drawing.Image]::FromFile($p); $g.DrawImage($m, $x, $y, $w, $h); $m.Dispose() }; $g.DrawString($t, $f, [Drawing.Brushes]::Black, $x + 13, $y + 11); $g.DrawString($t, $f, [Drawing.Brushes]::White, $x + 12, $y + 10) }
    $b.Save($out, $jpg, $q); $g.Dispose(); $b.Dispose(); $out
}
foreach ($c in ($Cars -split ',')) {
    $d = "$root\$c"
    New-Sheet @('rear34', 'front34', 'chase' | ForEach-Object { "$d\before_$_.png|Before"; "$d\after_$_.png|After" }) 2 960 540 "$root\${c}_before_after.jpg"
    New-Sheet @('front', 'rear', 'left', 'right', 'top', 'low', 'wheel', 'headlight', 'taillight', 'interior', 'braking', 'wet', 'night_front', 'night_rear', 'chase' | ForEach-Object { "$d\after_$_.png|$_" }) 3 800 450 "$root\${c}_views.jpg"
    New-Sheet @(0..4 | ForEach-Object { "$d\after_lod$_.png|detail level $_" }) 3 800 450 "$root\${c}_levels.jpg"
}
