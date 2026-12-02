$d='F:\PCShopSell\docs\art-direction\concept\游戏图标-20261202\最终导出'
Add-Type -AssemblyName System.Drawing
function C([string]$h){ [Drawing.ColorTranslator]::FromHtml($h) }
function Br([string]$h){ New-Object Drawing.SolidBrush (C $h) }
function Shade([string]$h,[double]$f){ $c=C $h; '#{0:X2}{1:X2}{2:X2}' -f ([int]($c.R*$f)),([int]($c.G*$f)),([int]($c.B*$f)) }
function RRPath([double]$x,[double]$y,[double]$w,[double]$h,[double]$r){ $p=New-Object Drawing.Drawing2D.GraphicsPath; $dd=2*$r
 $p.AddArc($x,$y,$dd,$dd,180,90);$p.AddArc($x+$w-$dd,$y,$dd,$dd,270,90);$p.AddArc($x+$w-$dd,$y+$h-$dd,$dd,$dd,0,90);$p.AddArc($x,$y+$h-$dd,$dd,$dd,90,90);$p.CloseFigure(); $p }
function RR($g,[string]$col,[double]$x,[double]$y,[double]$w,[double]$h,[double]$r){ $p=RRPath $x $y $w $h $r; $g.FillPath((Br $col),$p); $p.Dispose() }
function Poly($g,[string]$col,$pts){ $arr=@(); for($i=0;$i -lt $pts.Count;$i+=2){ $arr+=New-Object Drawing.PointF ([single]$pts[$i]),([single]$pts[$i+1]) }; $g.FillPolygon((Br $col),$arr) }
function Candle($g,[double]$cx,[double]$top,[double]$bot,[double]$w,[double]$wt,[double]$wb,[string]$col){
 RR $g $col ($cx-8) $wt 16 ($wb-$wt) 4
 $p=RRPath ($cx-$w/2) $top $w ($bot-$top) 10; $g.FillPath((Br $col),$p)
 $st=$g.Save(); $g.SetClip($p); $g.FillRectangle((Br (Shade $col 0.8)),$cx+$w*0.14,$top-2,$w,($bot-$top)+4); $g.Restore($st); $p.Dispose() }
function Chart($g,$P){
 $cl=@(570,450,340,430,400,520,410,310,450,590); $hx=@(30,26,34,22,30,24,26,36,22,28); $lx=@(24,30,22,34,26,28,32,22,30,24)
 $y=700
 for($i=0;$i -lt 10;$i++){ $o=$y; $c=$cl[$i]; $y=$c; $up=($c -lt $o)
  $top=[math]::Min($o,$c); $bot=[math]::Max($o,$c); $col= if($up){$P.up}else{$P.dn}
  Candle $g (105+$i*90) $top $bot 60 ($top-$hx[$i]*1.6) ($bot+$lx[$i]*1.6) $col } }
function Charm($g,$P,[double]$ax,[double]$ay,[double]$cx,[double]$cy,[string]$kind){
 $pen=New-Object Drawing.Pen (C $P.gold),9; $pen.StartCap='Round'; $pen.EndCap='Round'
 $g.DrawLine($pen,[single]$ax,[single]$ay,[single]$cx,[single]($cy-70))
 $g.DrawEllipse($pen,$ax-16,$ay-16,32,32)
 $rp=New-Object Drawing.Pen (C $P.gold),7; $g.DrawEllipse($rp,$cx-13,$cy-82,26,26)
 if($kind -eq 'car'){ $st=$g.Save(); $g.TranslateTransform($cx,$cy); $g.RotateTransform(-8); $g.ScaleTransform(0.98,0.98); $g.TranslateTransform(-115,-45); Car $g $P 0 0 1; $g.Restore($st) } else { Ball $g $P $cx ($cy+8) 70 }
}function Register($g,$P){ $stR=$g.Save(); $g.TranslateTransform(512,1000); $g.ScaleTransform(1.2,1.2); $g.TranslateTransform(-512,-1000)
 RR $g $P.regDark 372 556 280 84 16; RR $g (Shade $P.regDark 0.8) 392 574 240 48 8
 Poly $g $P.reg2 @(340,724,684,724,654,632,370,632)
 foreach($x in 420,490,560){ RR $g $P.gold $x 650 44 30 8 }
 $bp=RRPath 300 706 424 186 28; $g.FillPath((Br $P.reg),$bp); $st=$g.Save(); $g.SetClip($bp); $g.FillRectangle((Br (Shade $P.reg 0.84)),290,846,450,60); $g.Restore($st); $bp.Dispose()
 RR $g $P.reg2 340 748 344 74 12; RR $g $P.gold 452 776 120 20 10; $g.Restore($stR) }
function Car($g,$P,[double]$tx,[double]$ty,[double]$sc){
 $st=$g.Save(); $g.TranslateTransform($tx,$ty); $g.ScaleTransform($sc,$sc)
 $b=$P.car; $tr=$P.carTrim
 RR $g $tr 4 4 40 12 5; RR $g $tr 20 12 10 26 3
 RR $g $b 30 30 160 32 15; Poly $g $b @(176,30,224,52,224,62,176,62)
 RR $g $tr 86 10 52 28 13; RR $g $tr 206 62 30 9 4
 $g.FillEllipse((Br (Shade $b 0.82)),30,46,160,16)
 foreach($x in 64,162){ $g.FillEllipse((Br $tr),$x-28,40,56,56); $g.FillEllipse((Br '#1E1C19'),$x-23,45,46,46); $g.FillEllipse((Br $tr),$x-9,59,18,18) }
 $g.Restore($st) }function Ball($g,$P,[double]$cx,[double]$cy,[double]$r){
 $path=New-Object Drawing.Drawing2D.GraphicsPath; $path.AddEllipse($cx-$r,$cy-$r,2*$r,2*$r)
 $g.FillPath((Br $P.ballW),$path); $st=$g.Save(); $g.SetClip($path)
 $db=Br $P.ballD; $sp=New-Object Drawing.Pen (C $P.ballD),([single]($r*0.07))
 $pts=@(); for($k=0;$k -lt 5;$k++){ $a=[math]::PI*(-0.5+2*$k/5); $pts+=New-Object Drawing.PointF ([single]($cx+$r*0.32*[math]::Cos($a))),([single]($cy+$r*0.32*[math]::Sin($a))) }; $g.FillPolygon($db,$pts)
 for($k=0;$k -lt 5;$k++){ $a=[math]::PI*(-0.5+2*$k/5)
  $g.DrawLine($sp,[single]($cx+$r*0.32*[math]::Cos($a)),[single]($cy+$r*0.32*[math]::Sin($a)),[single]($cx+$r*0.72*[math]::Cos($a)),[single]($cy+$r*0.72*[math]::Sin($a)))
  $b=$a+[math]::PI/5; $g.DrawLine($sp,[single]($cx+$r*0.72*[math]::Cos($a)),[single]($cy+$r*0.72*[math]::Sin($a)),[single]($cx+$r*0.98*[math]::Cos($b)),[single]($cy+$r*0.98*[math]::Sin($b)))
  $b2=$a-[math]::PI/5; $g.DrawLine($sp,[single]($cx+$r*0.72*[math]::Cos($a)),[single]($cy+$r*0.72*[math]::Sin($a)),[single]($cx+$r*0.98*[math]::Cos($b2)),[single]($cy+$r*0.98*[math]::Sin($b2)))
  $pa=$a+[math]::PI/5; $g.FillEllipse($db,[single]($cx+$r*1.02*[math]::Cos($pa)-$r*0.26),[single]($cy+$r*1.02*[math]::Sin($pa)-$r*0.26),[single]($r*0.52),[single]($r*0.52)) }
 $g.Restore($st); $pen=New-Object Drawing.Pen (C $P.ballD),4; $g.DrawEllipse($pen,$cx-$r,$cy-$r,2*$r,2*$r) }function Icon($name,$P){
 $bm=New-Object Drawing.Bitmap 1024,1024; $g=[Drawing.Graphics]::FromImage($bm); $g.SmoothingMode='AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
 $g.FillEllipse((Br $P.disc),12,12,1000,1000)
 $g.TranslateTransform(512,487); $g.ScaleTransform(0.95,0.95); $g.TranslateTransform(-512,-512)
 Chart $g $P; Register $g $P; Charm $g $P 262 676 212 792 'car'; Charm $g $P 762 676 814 792 'ball'
 $bm.Save("$d\$name.png",[Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bm.Dispose() }
$base=@{bg='#33302C';disc='#5A5040';up='#6FA882';dn='#C4695A';reg='#EFE4CC';reg2='#D9CCAE';regDark='#3F6B58';gold='#D3A84E';carTrim='#EFE4CC';ballW='#EFE4CC';ballD='#33302C';car='#E9C45F'}
Icon 'game_icon_transparent_1024' $base
