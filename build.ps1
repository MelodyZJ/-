$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
New-Item -ItemType Directory -Path dist -Force | Out-Null
$root=(Get-Location).Path
$compiled=Join-Path $root ("dist\Wizard-build-"+[Guid]::NewGuid().ToString("N")+".exe")
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo "/lib:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF" /reference:PresentationCore.dll,WindowsBase.dll /utf8output /target:winexe /platform:x64 /optimize+ "/win32icon:$root\src\Mossbell.ico" "/out:$compiled" "/resource:$root\assets\TownOfWindmill.mp3,Wizard.TownOfWindmill.mp3" "$root\src\BackgroundMusic.cs" "$root\src\Monsters.cs" "$root\src\Warden.cs" "$root\src\Departure.cs" "$root\src\Coins.cs" "$root\src\Feedback.cs" "$root\src\Graphics.cs" "$root\src\Town.cs" "$root\src\Weather.cs" "$root\src\Game.cs" "$root\src\Sounds.cs" "$root\src\Magic.cs" "$root\src\Outskirts.cs"
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
Move-Item -LiteralPath $compiled -Destination (Join-Path $root "dist\穿越小法师-v18.exe") -Force
} finally { Pop-Location }

