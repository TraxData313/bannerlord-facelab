# Builds the mod and copies the module into the game. Never touches the player's faces. Refuses while the game runs.
$ErrorActionPreference='Stop'; $to=Join-Path (& "$PSScriptRoot\game_folder.ps1") 'Modules\FaceLabClone'; $from=Join-Path (Split-Path -Parent $PSScriptRoot) 'module\FaceLabClone'
if(Get-Process -Name 'Bannerlord*','TaleWorlds.MountAndBlade*' -ErrorAction SilentlyContinue){ throw 'Bannerlord is running' }
dotnet build (Join-Path (Split-Path -Parent $PSScriptRoot) 'src') -c Release -v q "-p:Game=$(& "$PSScriptRoot\game_folder.ps1")" | Out-Host; if($LASTEXITCODE){ throw 'the build failed' }
robocopy $from $to /MIR /XD AssetPackages places __pycache__ /XF skins.xml monsters.xml facelab_models.xml *.pdb /NJH /NJS /NDL /NFL /NP | Out-Null; if($LASTEXITCODE -ge 8){ throw "robocopy $LASTEXITCODE" }
New-Item -ItemType Directory -Force "$to\AssetPackages" | Out-Null
foreach($x in 'skins','monsters','facelab_models'){ if(-not(Test-Path "$to\ModuleData\$x.xml")){ Copy-Item "$from\ModuleData\$x.xml" "$to\ModuleData\" } }
"deployed to $to"
