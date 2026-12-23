# Where Bannerlord is installed: BANNERLORD_GAME_DIR if it is set, else the Steam library that holds it.
if($env:BANNERLORD_GAME_DIR){ return $env:BANNERLORD_GAME_DIR }
$steam=(Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath; $all=@("${env:ProgramFiles(x86)}\Steam")
if($steam -and (Test-Path "$steam\steamapps\libraryfolders.vdf")){ $all=@($steam)+@(Select-String -Path "$steam\steamapps\libraryfolders.vdf" -Pattern '"path"\s+"([^"]+)"' | ForEach-Object { $_.Matches[0].Groups[1].Value -replace '\\\\','\' })+$all }
foreach($s in $all){ $g=Join-Path $s 'steamapps\common\Mount & Blade II Bannerlord'; if(Test-Path "$g\bin\Win64_Shipping_Client"){ return (Get-Item $g).FullName } }
throw 'Bannerlord was not found. Set BANNERLORD_GAME_DIR to its folder.'
