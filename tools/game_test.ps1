# Runs the game with a list of test steps (<Run>\steps.txt), muted, and quits by itself. Its own faces folder, its own saves (facelab_test...), nothing else of the player is read or written.
param([Parameter(Mandatory)][string]$Run,[Parameter(Mandatory)][string]$FaceLabHome,[string]$Modules='Native*SandBoxCore*Sandbox*CustomBattle*FaceLabClone',[int]$MaxSeconds=1600,[int]$Silence=70)
$ErrorActionPreference='Stop'; $game=& "$PSScriptRoot\game_folder.ps1"
if(Get-Process -Name 'Bannerlord*','TaleWorlds.MountAndBlade*' -ErrorAction SilentlyContinue){ throw 'Bannerlord is already running' }
Remove-Item "$Run\*.png","$Run\studio.log","$Run\sound.log" -ErrorAction SilentlyContinue
$env:FACELAB_TEST=$Run; $env:FACELAB_HOME=$FaceLabHome; $env:FACELAB_OPEN=''; $bin="$game\bin\Win64_Shipping_Client"
$p=Start-Process "$bin\Bannerlord.exe" -ArgumentList '/singleplayer',"_MODULES_*$Modules*_MODULES_" -WorkingDirectory $bin -PassThru; Set-Content "$Run\pid.txt" $p.Id
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public static class Popup { delegate bool F(IntPtr h,IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(F f,IntPtr l); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,F f,IntPtr l); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
  static string T(IntPtr h){ var s=new StringBuilder(256); GetWindowText(h,s,256); return s.ToString(); }
  // only 2 known questions, only of the game this script started: "mods changed" gets OK, safe mode gets No
  public static string Answer(uint pid){ string r=""; EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p!=pid) return true; var t=T(h); var b=t.Contains("Mod change")?"OK":t.ToLower().Contains("safe mode")?"No":null; if(b==null) return true; EnumChildWindows(h,(c,m)=>{ if(T(c).Replace("&","")==b){ SendMessage(c,0x00F5,IntPtr.Zero,IntPtr.Zero); r=t+": "+b; } return true; },IntPtr.Zero); return true; },IntPtr.Zero); return r; } }
"@
function Watch($p,$wait=25000){ $quiet=Join-Path $PSScriptRoot 'quiet.ps1'; $q=Start-Process powershell -WindowStyle Hidden -PassThru -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File',"`"$quiet`"",'-GamePid',$p.Id,'-Log',"`"$Run\sound.log`""
$end=(Get-Date).AddSeconds($MaxSeconds); $seen=''; while(-not $p.WaitForExit(700) -and (Get-Date) -lt $end){ if(-not $seen -or $seen -like 'Mod*'){ $x=[Popup]::Answer($p.Id); if($x){ $seen=$x; $x } }
  $g=Get-Item "$Run\studio.log" -ErrorAction SilentlyContinue; if((Get-Date) -gt $p.StartTime.AddSeconds(70) -and (-not $g -or $g.LastWriteTime -lt (Get-Date).AddSeconds(-$Silence))){ "nothing happened for $Silence s"; Add-Type -AssemblyName System.Windows.Forms,System.Drawing; $b=[Windows.Forms.Screen]::PrimaryScreen.Bounds; $m=New-Object Drawing.Bitmap $b.Width,$b.Height; [Drawing.Graphics]::FromImage($m).CopyFromScreen(0,0,0,0,$m.Size); $m.Save("$Run\hang.png"); break } }
if(-not $p.HasExited){ 'closing the game I started'; Get-CimInstance Win32_Process -Filter "ParentProcessId=$($p.Id) and Name='Watchdog.exe'" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }; $p.Kill() }; $null=$q.WaitForExit($wait); Get-Content "$Run\studio.log"; Get-Content "$Run\sound.log"; "exited with code $($p.ExitCode)" }
$after=Test-Path "$Run\steps_after.txt"; if($after){ Watch $p 300 } else { Watch $p }
if(Test-Path "$Run\steps_after.txt"){      # the test pressed Restart: the game must come back by itself
  $n=$null; for($i=0;$i -lt 40 -and -not $n;$i++){ Start-Sleep 1; $n=Get-Process Bannerlord -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $p.Id } | Select-Object -First 1 }
  if($n){ "the game came back as $($n.Id)"; Watch $n } else { 'THE GAME DID NOT COME BACK' } }
