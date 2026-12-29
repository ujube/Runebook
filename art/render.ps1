# art.html içindeki görselleri şeffaf PNG'ye çevirir (Edge gerekir). Beşerli gruplar halinde paralel çalışır.
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$page = ([uri]"$PSScriptRoot\art.html").AbsoluteUri
$sizes = [ordered]@{ icon_book='128,128'; icon_tablet='128,128'; icon_tablet_lit='128,128'; tex_cover='384,480'; tex_leather='128,128'; tex_pages='128,128'; tex_stone='256,256'; panel_stone='640,340'; book_open='1120,740' }
$names = @($sizes.Keys)
for ($i = 0; $i -lt $names.Count; $i += 5) {
    $running = foreach ($n in $names[$i..($i + 4)]) {
        $out = "$PSScriptRoot\$n.png"
        if (Test-Path $out) { Remove-Item $out }
        $a = '--headless=new','--disable-gpu','--hide-scrollbars','--no-first-run',"--user-data-dir=`"$env:TEMP\runebook-edge\$n`"",'--force-device-scale-factor=1','--default-background-color=00000000',"--window-size=$($sizes[$n])","--screenshot=`"$out`"","`"$page#$n`""
        Start-Process $edge -ArgumentList $a -PassThru -WindowStyle Hidden
    }
    $running | Wait-Process -Timeout 60
}
foreach ($n in $names) { if (!(Test-Path "$PSScriptRoot\$n.png")) { throw "$n çizilemedi" } }
