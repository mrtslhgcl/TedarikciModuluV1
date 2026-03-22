$content = Get-Content wsdl.xml -Encoding Unicode -Raw
if ([string]::IsNullOrEmpty($content)) {
    $content = Get-Content wsdl.xml -Encoding UTF8 -Raw
}
$m = [regex]::Match($content, '(?s)<s:element name="SelectUrun">.*?</s:element>')
if ($m.Success) {
    Write-Output "SelectUrun element:"
    Write-Output $m.Value
}
$m2 = [regex]::Match($content, '(?s)<s:complexType name="UrunFiltre">.*?</s:complexType>')
if ($m2.Success) {
    Write-Output "UrunFiltre type:"
    Write-Output $m2.Value
}
