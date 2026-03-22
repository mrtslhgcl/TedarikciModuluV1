$content = Get-Content wsdl.xml -Encoding Unicode -Raw
if ([string]::IsNullOrEmpty($content)) {
    $content = Get-Content wsdl.xml -Encoding UTF8 -Raw
}
$matches = [regex]::Matches($content, '<wsdl:operation name="([^"]+)"')
$ops = @()
foreach ($m in $matches) {
    $op = $m.Groups[1].Value
    if ($op -match "Urun|Select") {
        $ops += $op
    }
}
$ops | Select-Object -Unique | Sort-Object
