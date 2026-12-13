# 编译 OldBiliRetro
#   .\build.ps1             只编译设备版
#   .\build.ps1 -Preview    编译 + 用同一份绘制代码在桌面渲染 PNG（验证布局）
param([switch]$Preview)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$cf   = "C:\Program Files (x86)\Microsoft.NET\SDK\CompactFramework\v3.5\WindowsCE"
$csc35 = "C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe"
$csc40 = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"

New-Item -ItemType Directory -Force -Path "$root\dist" | Out-Null

$src = @("$root\src\Ui.cs", "$root\src\Icons.cs", "$root\src\Net.cs", "$root\src\WinInet.cs", "$root\src\Json.cs", "$root\src\Session.cs", "$root\src\Certs.cs", "$root\src\Bili.cs", "$root\src\Wbi.cs", "$root\src\Settings.cs", "$root\src\SearchHistory.cs", "$root\src\History.cs", "$root\src\Nav.cs", "$root\src\QrCode.cs", "$root\src\Comments.cs", "$root\src\IntBag.cs", "$root\src\HttpDownload.cs", "$root\src\StreamProxy.cs", "$root\src\Moov.cs", "$root\src\crypto\Gcm.cs", "$root\src\crypto\Crypto.cs", "$root\src\crypto\Sha512.cs", "$root\src\crypto\Sha512Const.cs", "$root\src\crypto\BigNum.cs", "$root\src\crypto\Rsa.cs", "$root\src\crypto\EcP256.cs", "$root\src\crypto\Asn1.cs", "$root\src\crypto\TlsClient.cs", "$root\src\crypto\TlsHttp.cs", "$root\src\crypto\Chain.cs", "$root\src\crypto\Roots.cs", "$root\src\App.cs", "$root\src\Program.cs", "$root\src\AssemblyInfo.cs")
$log = "$root\dist\build.log"

Write-Host "== 1/2  Device (.NET CF 3.5) ==" -ForegroundColor Cyan
& $csc35 /nologo /noconfig /nostdlib+ /target:winexe /codepage:65001 /win32icon:"$root\assets\app.ico" /out:"$root\dist\OldBiliRetro.exe" `
    /r:"$cf\mscorlib.dll" /r:"$cf\System.dll" /r:"$cf\System.Drawing.dll" /r:"$cf\System.Windows.Forms.dll" `
    $src *> $log
if ($LASTEXITCODE -ne 0) {
    Get-Content $log | Select-Object -First 30
    throw "device build failed (log: $log)"
}
Write-Host "   OK  OldBiliRetro.exe" -ForegroundColor Green

if ($true) {
    Write-Host "== 2/2  Preview (desktop, 同一份 Ui.cs/App.cs) ==" -ForegroundColor Cyan
    & $csc40 /nologo /target:exe /codepage:65001 /out:"$root\dist\preview.exe" `
        /r:System.Drawing.dll /r:System.Windows.Forms.dll `
        "$root\src\Ui.cs" "$root\src\Icons.cs" "$root\src\Net.cs", "$root\src\WinInet.cs", "$root\src\Json.cs", "$root\src\Session.cs", "$root\src\Certs.cs", "$root\src\Bili.cs", "$root\src\Wbi.cs", "$root\src\Settings.cs", "$root\src\SearchHistory.cs", "$root\src\History.cs", "$root\src\Nav.cs", "$root\src\QrCode.cs", "$root\src\Comments.cs", "$root\src\IntBag.cs", "$root\src\HttpDownload.cs", "$root\src\StreamProxy.cs", "$root\src\Moov.cs", "$root\src\crypto\Gcm.cs", "$root\src\crypto\Crypto.cs", "$root\src\crypto\Sha512.cs", "$root\src\crypto\Sha512Const.cs", "$root\src\crypto\BigNum.cs", "$root\src\crypto\Rsa.cs", "$root\src\crypto\EcP256.cs", "$root\src\crypto\Asn1.cs", "$root\src\crypto\TlsClient.cs", "$root\src\crypto\TlsHttp.cs", "$root\src\crypto\Chain.cs", "$root\src\crypto\Roots.cs" "$root\src\App.cs" "$root\tools\Preview.cs" *> "$root\dist\preview.log"
    if ($LASTEXITCODE -ne 0) {
        Get-Content "$root\dist\preview.log" | Select-Object -First 30
        throw "preview build failed"
    }
    & "$root\dist\preview.exe" "$root\dist\shots"
}

Get-ChildItem "$root\dist" -File | Select-Object Name, Length | Format-Table -AutoSize
