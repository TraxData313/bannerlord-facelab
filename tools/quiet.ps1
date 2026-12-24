# Mutes only Bannerlord's own entry in the Windows volume mixer while a test runs, and restores it when the game ends. Usage: quiet.ps1 -GamePid 123  |  quiet.ps1 -Status  |  quiet.ps1 -Unmute
param([int]$GamePid=0,[switch]$Status,[switch]$Unmute,[string]$Log='')
Add-Type @"
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DevEnum {}
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevEnum { int EnumAudioEndpoints(int f,int m,out IDevCol c); }
[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevCol { int GetCount(out int n); int Item(int i,out IDev d); }
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { int Activate(ref Guid id,int ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)] out object o); }
[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMgr { int a(); int b(); int GetSessionEnumerator(out ISesEnum e); }
[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISesEnum { int GetCount(out int n); int GetSession(int i,[MarshalAs(UnmanagedType.IUnknown)] out object s); }
[Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICtl2 { int a(); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); int k(); int GetProcessId(out uint pid); }
[Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVol { int SetMasterVolume(float v,ref Guid g); int GetMasterVolume(out float v); int SetMute([MarshalAs(UnmanagedType.Bool)] bool m,ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
public static class Quiet {
  static List<KeyValuePair<uint,IVol>> All(){ var r=new List<KeyValuePair<uint,IVol>>(); IDevCol c; ((IDevEnum)new DevEnum()).EnumAudioEndpoints(0,1,out c); int n; c.GetCount(out n);
    for(int i=0;i<n;i++){ IDev d; c.Item(i,out d); var id=typeof(IMgr).GUID; object o; if(d.Activate(ref id,23,IntPtr.Zero,out o)!=0) continue; ISesEnum e; if(((IMgr)o).GetSessionEnumerator(out e)!=0) continue; int k; e.GetCount(out k);
      for(int j=0;j<k;j++){ object s; e.GetSession(j,out s); uint p; ((ICtl2)s).GetProcessId(out p); r.Add(new KeyValuePair<uint,IVol>(p,(IVol)s)); } } return r; }
  static List<IVol> held=new List<IVol>(); static Guid G=Guid.Empty;
  public static string Set(uint pid,bool mute,bool hold){ int n=0,was=0; foreach(var x in All()) if(x.Key==pid){ bool m; x.Value.GetMute(out m); if(m) was++; if(m!=mute) x.Value.SetMute(mute,ref G); if(hold) held.Add(x.Value); n++; } return n+" sound entries, already muted before: "+was; }
  public static string Get(uint pid){ string t=""; foreach(var x in All()) if(x.Key==pid){ bool m; float v; x.Value.GetMute(out m); x.Value.GetMasterVolume(out v); t+="muted="+m+" volume="+v+"; "; } return t==""?"no sound entry":t; }
  public static string Release(){ int ok=0; foreach(var v in held){ bool m; if(v.SetMute(false,ref G)==0 && v.GetMute(out m)==0 && !m) ok++; } return ok+" of "+held.Count+" sound entries restored"; } }
"@
function Say($s){ $l="$(Get-Date -Format HH:mm:ss)  $s"; if($Log){ Add-Content $Log $l } else { $l } }
if($GamePid -eq 0){ foreach($g in Get-Process Bannerlord -ErrorAction SilentlyContinue){ if($Unmute){ Say ([Quiet]::Set($g.Id,$false,$false)) }; Say ([Quiet]::Get($g.Id)) }; exit }
$seen=''; $sl=if($Log){ Join-Path (Split-Path -Parent $Log) 'studio.log' } else { '' }; $open=$false
# Mute only after the game has set up its sound (its own log is past that point). 2 of 69 starts crashed there in the second of the mute, on 2026-12-24. Whether the mute was the reason isn't known: 60 more starts with the early mute, without FaceLab, had no crash
$game="C:\ProgramData\Mount and Blade II Bannerlord\logs\rgl_log_$GamePid.txt"; $limit=(Get-Date).AddSeconds(120)
while((Get-Process -Id $GamePid -ErrorAction SilentlyContinue) -and (Get-Date) -lt $limit -and -not ((Test-Path $game) -and (Select-String -Path $game -SimpleMatch 'ValidMaterials.xml' -Quiet))){ Start-Sleep -Milliseconds 150 }
while(Get-Process -Id $GamePid -ErrorAction SilentlyContinue){
  # Windows does not reliably save an unmute made after the game has closed: do it while the game is still alive, as the test quits
  if(-not $open -and $seen -and $sl -and (Test-Path $sl) -and ((Get-Content $sl -Tail 1) -match '  (quit|restart|NO MODEL closing)')){ Say "unmuted before closing: $([Quiet]::Set($GamePid,$false,$false)); now $([Quiet]::Get($GamePid))"; $open=$true }
  if(-not $open){ $r=[Quiet]::Set($GamePid,$true,$seen -eq ''); if($r -notlike '0 *' -and $seen -eq ''){ $seen=$r; Say "muted: $r" } }
  Start-Sleep -Milliseconds 150 }
Say "game ended: $([Quiet]::Release())"; Start-Sleep 14
$v=Get-ChildItem 'HKCU:\Software\Microsoft\Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore' | Where-Object { $_.GetValue('') -match 'Win64_Shipping_Client.*(Bannerlord|Launcher)\.exe' } | ForEach-Object { Get-ChildItem $_.PSPath | ForEach-Object { $x=$_.GetValue('5'); if($x){ if($x[8] -eq 255){'MUTED'}else{'not muted'} } } }
Say "saved by Windows for the next start: $($v -join ', ')"
