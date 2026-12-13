# Builds: portable folder + CAB + zip. ASCII-only on purpose.
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist  = Join-Path $root "dist"
$app   = Join-Path $dist "OldBiliRetro"
$stage = Join-Path $dist "stage"
$pack  = Join-Path $root "pack"

Remove-Item $app, $stage -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dist "OldBiliRetro.cab") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $dist "OldBiliRetro-0.1.0-portable.zip") -Force -ErrorAction SilentlyContinue

# ---- 1. portable folder
New-Item -ItemType Directory -Force -Path $app | Out-Null
foreach ($d in @("data", "data\cache", "data\download", "data\log", "data\icons")) {
    New-Item -ItemType Directory -Force -Path (Join-Path $app $d) | Out-Null
}
Copy-Item (Join-Path $dist "OldBiliRetro.exe") (Join-Path $app "OldBiliRetro.exe") -Force
New-Item -ItemType Directory -Force -Path (Join-Path $app "certs") | Out-Null
Copy-Item (Join-Path $pack "certs\*.cer") (Join-Path $app "certs") -Force

$readme = [System.IO.File]::ReadAllText((Join-Path $pack "README.txt"))
$readme = $readme.Replace("`r`n", "`n").Replace("`n", "`r`n")
[System.IO.File]::WriteAllText((Join-Path $app "README.txt"), $readme, (New-Object System.Text.UTF8Encoding($true)))

# ---- 2. CAB (mirror the structure of a known-good 2006 cab)
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item (Join-Path $dist "OldBiliRetro.exe") (Join-Path $stage "OBR~1.001") -Force
$hasDll = Test-Path (Join-Path $dist "obarm.dll")
if ($hasDll) { Copy-Item (Join-Path $dist "obarm.dll") (Join-Path $stage "OBRARM~1.002") -Force }
Copy-Item (Join-Path $pack "_setup.xml")     (Join-Path $stage "_setup.xml") -Force

# no ReservePerCabinetSize: the working cabs on the device carry zero reserve.
# _setup.xml goes in its own UNCOMPRESSED folder, same as cabwiz output.
$ddfLines = @(
    ".Set CabinetNameTemplate=OldBiliRetro.cab",
    ".Set DiskDirectoryTemplate=$dist",
    ".Set Cabinet=on",
    ".Set MaxDiskSize=0",
    ".Set SourceDir=$stage",
    ".Set Compress=off",
    "_setup.xml",
    ".Set Compress=on",
    "OBR~1.001"
)
if ($hasDll) { $ddfLines += "OBRARM~1.002" }
$ddfPath = Join-Path $dist "obr.ddf"
[System.IO.File]::WriteAllLines($ddfPath, $ddfLines, (New-Object System.Text.UTF8Encoding($false)))

& makecab.exe /f $ddfPath | Out-Null
$cab = Join-Path $dist "OldBiliRetro.cab"
if (-not (Test-Path $cab)) { throw "makecab failed" }

# ---- 3. zip
Compress-Archive -Path (Join-Path $app "*") -DestinationPath (Join-Path $dist "OldBiliRetro-0.1.0-portable.zip") -Force

Get-ChildItem $dist -File |
    Where-Object { $_.Extension -in ".exe", ".cab", ".zip" } |
    Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
