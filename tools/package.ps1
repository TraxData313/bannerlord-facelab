# Builds the mod and makes the zip for players: dist\FaceLab-<version>.zip. Unpack it into the game's Modules folder.
$ErrorActionPreference='Stop'; $root=Split-Path -Parent $PSScriptRoot; $game=& "$PSScriptRoot\game_folder.ps1"; $v=([xml](Get-Content "$root\module\FaceLabClone\SubModule.xml")).Module.Version.value
dotnet build "$root\src" -c Release -v q "-p:Game=$game"; if($LASTEXITCODE){ throw 'the build failed' }
$tmp=Join-Path $root 'dist\pack'; if(Test-Path $tmp){ Remove-Item $tmp -Recurse -Force }; New-Item -ItemType Directory -Force "$tmp\FaceLabClone\AssetPackages" | Out-Null
robocopy "$root\module\FaceLabClone" "$tmp\FaceLabClone" /E /XD AssetPackages __pycache__ /XF *.pdb /NJH /NJS /NDL /NFL /NP | Out-Null; if($LASTEXITCODE -ge 8){ throw "robocopy $LASTEXITCODE" }
Copy-Item "$root\LICENSE","$root\THIRD_PARTY.md" "$tmp\FaceLabClone\"
$bad=Get-ChildItem $tmp -Recurse -File | Where-Object { $_.FullName -ne "$tmp\FaceLabClone\methods\pipe\shape_small.pt" -and !($_.Extension -in '.facelab','.jpg' -and $_.Directory.FullName -eq "$tmp\FaceLabClone\examples") } | Where-Object { $_.Extension -in '.tpac','.onnx','.pt','.pt2','.task','.tflite','.npz','.facelab' -or ($_.Extension -in '.png','.jpg' -and $_.Directory.FullName -ne "$tmp\FaceLabClone\guide") }; if($bad){ throw "must not be shipped: $($bad.FullName -join ', ')" }
$zip="$root\dist\FaceLab-$v.zip"; if(Test-Path $zip){ Remove-Item $zip }; & "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C $tmp FaceLabClone; if($LASTEXITCODE){ throw 'zip failed' }; Remove-Item $tmp -Recurse -Force
"$zip  $([math]::Round((Get-Item $zip).Length/1MB,2)) MB"; exit 0
