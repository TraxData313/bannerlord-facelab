using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator;
using TaleWorlds.ScreenSystem;
using Module = TaleWorlds.MountAndBlade.Module;
using Path = System.IO.Path;

namespace FaceLabClone
{
    /// <summary>Self-test, only when FACELAB_TEST names a folder with steps.txt. One step per line, then the game quits.</summary>
    internal class Test
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly string _d; private readonly Queue<string> _s; private float _t, _all; internal float _need = 6f; private int _shot; private string _key0, _tag; private int _fpsN; private float _fpsT, _fpsLog, _slow;
        private static readonly string[] Any = { "quit", "wait", "shot", "waitfile", "answer", "exit", "top", "restart", "picksave" }; private static TaleWorlds.MountAndBlade.Mission Mission => TaleWorlds.MountAndBlade.Mission.Current;
        internal Test(string d, bool again) { HomeVM.AutoPictures = false; _d = d; _shot = again ? 100 : 0; _s = new Queue<string>(File.ReadAllLines(Path.Combine(d, again ? "steps_after.txt" : "steps.txt")).Where(x => x.Trim() != "")); Log("loaded, " + _s.Count + " steps"); }
        internal void Log(string s) => File.AppendAllText(Path.Combine(_d, "studio.log"), DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n");
        internal void Shot(string n) { Utilities.TakeScreenshotAsPng(Path.Combine(_d, $"{_shot++:000}_{n.Replace("/", "-")}.png")); }
        private static string Key(object v) { var g = v.GetType().GetProperty("BodyGen", F).GetValue(v); return g.GetType().GetField("CurrentBodyProperties", F).GetValue(g).ToString(); }

        private float _still = -1; private static TaleWorlds.MountAndBlade.View.AgentVisuals Who(object v) => v?.GetType().GetField("_visualToShow", F).GetValue(v) as TaleWorlds.MountAndBlade.View.AgentVisuals;
        internal void Tick(float dt)
        {
            if (_still >= 0 && FaceScreen.Open) { var k = Who(FaceScreen.View)?.GetVisuals()?.GetSkeleton(); if (k != null) for (var i = 0; i < 2; i++) k.SetAnimationParameterAtChannel(i, _still); }
            if (_fpsLog > 0) { _fpsN++; _fpsT += dt; if (dt > _slow) _slow = dt; if (_fpsT >= _fpsLog) { Log($"FPS {_tag} {_fpsN / _fpsT:0.0} slowest frame {_slow * 1000:0} ms gpu {Utilities.GetCurrentEstimatedGPUMemoryCostMB()} of {Utilities.GetGPUMemoryMB()} MB"); _fpsLog = 0; } }
            _t += dt; _all += dt; if (_all > 1500) { Log("time limit"); _all = -1e9f; Utilities.QuitGame(); return; }
            if (_t < _need || _s.Count == 0) return;
            var a = _s.Peek().Trim().Split(' '); var v = FaceScreen.Open ? FaceScreen.View : null; var vm = FaceScreen.Sliders(v); var home = ScreenManager.TopScreen as HomeScreen;
            var ready = Any.Contains(a[0]) || (a[0] == "menu" || a[0] == "newgame" || a[0] == "loadgame" || a[0] == "loadmenu" ? GameStateManager.Current?.ActiveState is TaleWorlds.MountAndBlade.InitialState && Game.Current == null : a[0].StartsWith("h.") ? home != null : a[0] == "skipvideo" ? (GameStateManager.Current?.ActiveState is TaleWorlds.MountAndBlade.VideoPlaybackState || GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.CharacterCreationContent.CharacterCreationState) : a[0] == "created" ? GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.CharacterCreationContent.CharacterCreationState : a[0].StartsWith("m.") ? Mission != null && Mission.Scene != null && TaleWorlds.MountAndBlade.Agent.Main != null : a[0].StartsWith("c.") ? (GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState || a[0] != "c.wait" && SandBox.View.Map.MapScreen.Instance != null) && Mission == null : vm != null && FaceScreen.Picker != null);
            if (!ready) { if (_t > (a[0] == "created" || a[0] == "skipvideo" || a[0] == "c.wait" || a[0].StartsWith("m.") ? 240 : 60)) { Log("STUCK at " + _s.Peek() + " top " + ScreenManager.TopScreen?.GetType().Name + " state " + GameStateManager.Current?.ActiveState?.GetType().Name); Shot("stuck"); _s.Clear(); _s.Enqueue("wait 2"); _s.Enqueue("quit"); } return; }
            _s.Dequeue(); _t = 0; _need = .55f;
            try { if (a[0].StartsWith("h.")) Home(a, home.Vm); else if (a[0] == "newgame" || a[0] == "loadgame" || a[0] == "created" || a[0] == "skipvideo" || a[0].StartsWith("c.") || a[0].StartsWith("m.")) CampaignTest.Do(this, a); else Do(a, v, vm); } catch (Exception e) { Log("ERROR " + string.Join(" ", a) + " " + e); }
        }

        private FaceGenPropertyVM Find(FaceGenVM vm, string k) => new[] { vm.BodyProperties, vm.FaceProperties, vm.EyesProperties, vm.NoseProperties, vm.MouthProperties, vm.HairProperties, vm.TaintProperties }.SelectMany(x => x).Concat(new[] { vm.FaceTypes, vm.EyebrowTypes, vm.TeethTypes, vm.SoundPreset }).FirstOrDefault(x => x != null && (k[0] == '#' ? x.KeyNo.ToString() == k.Substring(1) : x.Name.Replace(" ", "").TrimEnd(':') == k));
        private void Do(string[] a, object v, FaceGenVM vm)
        {
            switch (a[0])
            {
                case "loadmenu": ScreenManager.PushScreen(SandBox.View.SandBoxViewCreator.CreateSaveLoadScreen(false)); _need = 5; return;      // then: picksave <save>, wait, shot
                case "picksave": Log("picked " + a[1] + ": " + LoadMenu.Pick(a[1])); _need = 5; return;
                case "menu": Log("main menu: " + string.Join(", ", Module.CurrentModule.GetInitialStateOptions().Select(x => x.Id))); Shot("menu"); if (a.Length > 1) Module.CurrentModule.ExecuteInitialStateOptionWithId("FaceLabClone"); _need = 4; return;
                case "pick": FaceScreen.Picker.Items[int.Parse(a[1])].ExecuteDo(); _need = 4; return;
                case "go": { var w = string.Join(" ", a.Skip(1)); var m = Models.All.FirstOrDefault(x => x.Label == w); if (m == null) { Log("NO MODEL " + w); return; } FaceScreen.Picker.Go(m); _need = 4; return; }
                case "done": vm.ExecuteDone(); Log("done: " + HomeScreen.Say); _need = 4; return;
                case "cancel": vm.ExecuteCancel(); Log("cancel, a question is open: " + InformationManager.IsAnyInquiryActive()); _need = 2; return;
                case "changed": Log("changed: " + FaceScreen.Changed); return;
                case "copy": FaceScreen.Picker.Copy(string.Join(" ", a.Skip(1))); Log("copy: " + FaceScreen.Picker?.Said); _need = 4; return;
                case "fresh": FaceScreen.Show(FaceScreen.Shown, true); _need = 4; return;
                case "ask": typeof(PickerVM).GetMethod("Execute" + a[1]).Invoke(FaceScreen.Picker, null); _need = 1; return;
                case "open": FaceScreen.Picker.ExecuteToggle(); return;
                case "tabto": typeof(PickerVM).GetMethod("Execute" + a[1]).Invoke(FaceScreen.Picker, null); _need = 3; return;
                case "photo": FaceScreen.Picker.ExecuteNext(); Log("photo " + FaceScreen.Picker.PhotoText + " " + System.IO.Path.GetFileName(FaceScreen.Picker.Photo)); return;
                case "shown": _key0 = Key(v); Log("shown " + FaceScreen.Shown.Label + " | " + string.Join(" | ", FaceScreen.Picker.Items.Select(x => x.Text)) + " | " + _key0); return;
                case "same": Log((Key(v) == _key0 ? "SAME " : "DIFFERENT ") + FaceScreen.Shown.Label + " " + Key(v)); return;
                case "shot": Shot(a[1]); return;
                case "hide": foreach (var l in new[] { FaceScreen.Layer, v.GetType().GetProperty("GauntletLayer", F).GetValue(v) as TaleWorlds.Engine.GauntletUI.GauntletLayer }) if (l != null) l.UIContext.ContextAlpha = 0; _need = .1f; return;
                case "still": _still = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); _need = 1; return;      // the pose stays at this part of the idle movement, -1 = moves again
                case "snap": Snap.Frame(Who(v), v); Log($"SNAP {_shot:000}_{a[1]} {Snap.Eye.x:0.0} {Snap.Eye.y:0.0} {Snap.Eye.z:0.0}"); Shot(a[1]); _need = .3f; return;
                case "burst": { var n = int.Parse(a[2]); Snap.Frame(Who(v), v); Log($"SNAP {_shot:000}_{a[1]} {Snap.Eye.x:0.0} {Snap.Eye.y:0.0} {Snap.Eye.z:0.0}"); Shot(a[1]); _need = .04f; if (n > 1) { var q = _s.ToArray(); _s.Clear(); _s.Enqueue($"burst {a[1]} {n - 1}"); foreach (var x in q) _s.Enqueue(x); } return; }
                case "face": TaleWorlds.MountAndBlade.MBSkeletonExtensions.SetFacialAnimation(Who(v).GetEntity().Skeleton, 0, a[1], true, a.Length > 2); _need = .05f; return;
                case "cam": v.GetType().GetField("_cameraCurrentDistanceAdder", F).SetValue(v, float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); _need = 1.5f; return;
                case "turn": v.GetType().GetField("_characterTargetRotation", F).SetValue(v, float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); _need = 2f; return;
                case "tab": vm.Tab = int.Parse(a[1]); return;
                case "list":
                    foreach (var g in new[] { vm.BodyProperties, vm.FaceProperties, vm.EyesProperties, vm.NoseProperties, vm.MouthProperties, vm.HairProperties, vm.TaintProperties }) Log("LIST " + string.Join(";", g.Select(x => $"{x.Name.Replace(" ", "").TrimEnd(':')},{x.Min},{x.Max},{x.Value:0.00},{x.KeyNo},{x.KeyTimePoint}")));
                    foreach (var (n, x) in new[] { ("FaceTypes", vm.FaceTypes), ("EyebrowTypes", vm.EyebrowTypes), ("TeethTypes", vm.TeethTypes), ("SoundPreset", vm.SoundPreset) }) Log($"TYPE {n} name {x?.Name} max {x?.Max} value {x?.Value}");
                    Log($"COUNTS hair {vm.HairTypes.Count} beard {vm.BeardTypes.Count} tattoo {vm.TaintTypes.Count} haircolour {vm.HairColorSelector.ItemList.Count} at {vm.HairColorSelector.SelectedIndex} skin {vm.SkinColorSelector.ItemList.Count} at {vm.SkinColorSelector.SelectedIndex} tattoocolour {vm.TattooColorSelector.ItemList.Count}"); return;
                case "set": { var p = Find(vm, a[1]); if (p == null) { Log("NO SLIDER " + a[1]); return; } var k = Key(v); p.Value = a[2] == "min" ? p.Min : a[2] == "max" ? p.Max : float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); Log($"set {a[1]} {a[2]} key changed {k != Key(v)}"); return; }
                case "type": { var p = a[1] == "face" ? vm.FaceTypes : a[1] == "brow" ? vm.EyebrowTypes : a[1] == "teeth" ? vm.TeethTypes : vm.SoundPreset; p.Value = Math.Min(int.Parse(a[2]), p.Max); return; }
                case "colour": { var s = a[1] == "hair" ? vm.HairColorSelector : a[1] == "skin" ? vm.SkinColorSelector : vm.TattooColorSelector; s.SelectedIndex = Math.Min(int.Parse(a[2]), s.ItemList.Count - 1); return; }
                case "hair": vm.HairTypes[Math.Min(int.Parse(a[1]), vm.HairTypes.Count - 1)].ExecuteAction(); return;
                case "beard": if (vm.BeardTypes.Count > 0) vm.BeardTypes[Math.Min(int.Parse(a[1]), vm.BeardTypes.Count - 1)].ExecuteAction(); return;
                case "tattoo": vm.TaintTypes[Math.Min(int.Parse(a[1]), vm.TaintTypes.Count - 1)].ExecuteAction(); return;
                case "voice": vm.ExecuteHearCurrentVoiceSample(); Log("voice sample asked"); return;
                case "random": vm.ExecuteRandomizeAll(); return;
                case "resetall": vm.GetType().GetMethod("ResetAll", F).Invoke(vm, null); return;
                case "thin": FaceScreen.ThinBody = new[] { a[1] }; FaceScreen.ThinLeg = new[] { a[2] }; FaceScreen.Thin = false; vm.ExecuteChangeClothing(); _need = 2f; return;
                case "undress": vm.ExecuteChangeClothing(); _need = .15f; return;
                case "leave": ScreenManager.TopScreen.GetType().GetMethod("OnExit", F).Invoke(ScreenManager.TopScreen, null); FaceLabLeft(); _need = 3; return;
                case "hit": { var l = FaceScreen.Layer; var hit = l.GetType().GetMethods().First(m => m.Name == "HitTest" && m.GetParameters().Length == 1); var hits = 0; var sc = 0; for (var y = 0f; y < 1; y += .02f) for (var x = 0f; x < 1; x += .02f) { sc++; if ((bool)hit.Invoke(l, new[] { Activator.CreateInstance(hit.GetParameters()[0].ParameterType, x * Screen.RealScreenResolutionWidth, y * Screen.RealScreenResolutionHeight) })) { hits++; if (hits == 1) Log($"list starts at {x:0.00},{y:0.00}"); } } Log($"list takes the mouse on {hits} of {sc} points"); return; }
                case "cursor": foreach (var l in ScreenManager.TopScreen.Layers) Log($"cursor: layer {l.Name} active {l.IsActive} asks for a visible cursor: {l.InputRestrictions.MouseVisibility} mask {l.InputRestrictions.InputUsageMask} order {l.InputRestrictions.Order}"); return;
                case "wait": _need = float.Parse(a[1]); return;
                case "fps": _fpsN = 0; _fpsT = 0; _slow = 0; _fpsLog = float.Parse(a[1]); _need = _fpsLog + .5f; _tag = a[2]; return;
                case "waitfile": if (!File.Exists(Path.Combine(_d, a[1]))) { var q = _s.ToArray(); _s.Clear(); _s.Enqueue(string.Join(" ", a)); foreach (var x in q) _s.Enqueue(x); _need = 1; _all -= 1; } return;
                case "view":      // view <metres from the character> <vertical lens angle in degrees>
                {
                    var o0 = ((MatrixFrame)v.GetType().GetField("_initialCharacterFrame", F).GetValue(v)).origin.AsVec2; var o1 = ((MatrixFrame)v.GetType().GetField("_targetCameraGlobalFrame", F).GetValue(v)).origin.AsVec2; var ci = System.Globalization.CultureInfo.InvariantCulture; var b0 = (o1 - o0).Length;
                    v.GetType().GetField("_cameraCurrentDistanceAdder", F).SetValue(v, float.Parse(a[1], ci) - b0); ((Camera)v.GetType().GetField("_camera", F).GetValue(v)).SetFovVertical(float.Parse(a[2], ci) * (float)Math.PI / 180f, Screen.AspectRatio, .02f, 200f); var av = v.GetType().GetField("_visualToShow", F).GetValue(v) as TaleWorlds.MountAndBlade.View.AgentVisuals; var eye = av.GetGlobalStableEyePoint(true); eye.z -= .035f; var pos = new Vec3(o0 + (o1 - o0).Normalized() * float.Parse(a[1], ci), ((MatrixFrame)v.GetType().GetField("_targetCameraGlobalFrame", F).GetValue(v)).origin.z); ((Camera)v.GetType().GetField("_camera", F).GetValue(v)).LookAt(pos, eye, Vec3.Up);      // aim at the face; the game keeps this direction
                    Log($"view: normal distance {b0:0.00} m, now {a[1]} m, lens {a[2]}"); _need = 2.5f; return;
                }
                case "answer":      // presses a button of the open question: yes or no
                {
                    var g = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("TaleWorlds.MountAndBlade.GauntletUI.GauntletQueryManager")).First(x => x != null); var q = g.GetField("_activeDataSource", F | BindingFlags.Static); object at = null; if (!q.IsStatic) at = typeof(ScreenManager).GetField("_globalLayers", F | BindingFlags.Static) is var gl && gl?.GetValue(null) is System.Collections.IEnumerable ls ? ls.Cast<object>().FirstOrDefault(x => g.IsInstanceOfType(x)) : null;
                    var d = q.GetValue(at); if (d == null) { Log("NO QUESTION"); return; } Log("question: " + d.GetType().GetProperty("TitleText")?.GetValue(d) + " | " + Convert.ToString(d.GetType().GetProperty("PopUpLabel")?.GetValue(d)).Replace("\n", " / ")); d.GetType().GetMethod(a[1] == "yes" ? "ExecuteAffirmativeAction" : "ExecuteNegativeAction").Invoke(d, null); _need = 2; return;
                }
                case "engine":      // engine register <model> | flush | check | clear: does the running game take a new shape?
                {
                    if (a[1] == "flush") TaleWorlds.MountAndBlade.MBBodyProperties.FlushFaceCache(); else if (a[1] == "check") Utilities.CheckResourceModifications(); else if (a[1] == "clear") Utilities.ClearOldResourcesAndObjects();
                    else { var w = string.Join(" ", a.Skip(2)); var m = Models.All.First(x => x.Label == w); var n = System.Xml.Linq.XElement.Load(Path.Combine(m.Folder, "race.xml")).Descendants("skin").Select(x => (string)x.Attribute("face_meta_mesh")).Where(x => x != null && x.Contains("facelab")).Distinct().ToList(); foreach (var x in n) Utilities.RegisterMeshForGPUMorph(x); Log("registered " + string.Join(", ", n)); }
                    Log("engine " + a[1]); _need = 1; return;
                }
                case "exit": Module.CurrentModule.ExecuteInitialStateOptionWithId("Exit"); Log("exit pressed"); _need = 1.5f; return;
                case "restart": Log("restart"); _s.Clear(); Restart.Now(); return;
                case "top": Log("top " + ScreenManager.TopScreen?.GetType().Name + " layers " + string.Join(", ", ScreenManager.TopScreen?.Layers.Select(x => x.Name) ?? new string[0])); return;
                case "quit": Log("quit"); _s.Clear(); Utilities.QuitGame(); return;
            }
        }
        private static object Get(object o, string n) => o.GetType().GetProperty(n).GetValue(o);
        private void Home(string[] a, HomeVM h)
        {
            var rest = string.Join(" ", a.Skip(1));
            switch (a[0])
            {
                case "h.state": Log("screen mode " + SubModule.ScreenMode()); foreach (var p in typeof(HomeVM).GetProperties().Where(x => x.DeclaringType == typeof(HomeVM) && !typeof(IMBBindingList).IsAssignableFrom(x.PropertyType))) { var x = Convert.ToString(p.GetValue(h)).Replace("\n", " / "); if (x != "" && x != "False") Log("  " + p.Name + " = " + x); } Log("  people " + string.Join("; ", h.Faces.Select(x => x.Text + "," + x.Small + "," + x.IsOn)) + "  pages " + string.Join("; ", h.Pages.Select(x => x.Text + "," + x.Small + "," + x.IsOn))); return;
                case "h.method": for (var i = 0; i < 20 && !h.MethodName.StartsWith(rest); i++) h.ExecuteMethodNext(); Log("method " + h.MethodName); return;
                case "h.rename": { var o = h.FaceName; h.Rename(Face.All().First(x => x.Folder == HomeScreen.Person), rest); Log("rename " + o + " to " + h.FaceName + ", folder " + Path.GetFileName(HomeScreen.Person) + ": " + h.Said); return; }
                case "h.age": h.SetAge(Face.All().First(x => x.Folder == HomeScreen.Person), rest); Log("age: " + h.FaceTitle + ": " + h.Said); return;
                case "h.list": Log("list: " + string.Join("; ", Face.All().Select(x => $"{x.Name} [{Path.GetFileName(x.Folder)}] id {x.Id} race {x.Head()?.Race}"))); return;
                case "h.helper": Log("helper: " + Builder.HelperState); return;
                case "h.auto": HomeVM.AutoPictures = true; Log("pictures by themselves"); return;
                case "h.queue": Log($"queue: building {(Builder.Running ? Builder.For.Name : "nothing")} | waiting {string.Join(", ", Builder.Queue.Select(x => x.Face.Name))} | {Builder.Number} of {Builder.Total} | " + string.Join("; ", h.Faces.Select(x => x.Text + "=" + x.Small)) + " | failed " + string.Join("; ", Builder.Failed.Select(x => Path.GetFileName(x.Key) + ": " + x.Value))); return;
                case "h.empty":      // waits until everything is built and photographed
                    if (Builder.Running || Builder.Queue.Count > 0 || HomeVM.AutoPictures && FaceScreen.PictureNext() != null) { var q = _s.ToArray(); _s.Clear(); _s.Enqueue("h.empty"); foreach (var x in q) _s.Enqueue(x); _need = 1; if (_n++ % 20 == 0) { Log("... " + h.NowTitle + " | " + string.Join("; ", h.Faces.Select(x => x.Text + "=" + x.Small))); if (_n % 100 == 1) Shot("queue"); } } else Log("all done"); return;
                case "h.do": typeof(HomeVM).GetMethod("Execute" + a[1]).Invoke(h, null); Log("did " + a[1] + "  " + h.Said); _need = 1; return;
                case "h.new": h.New(string.Join(" ", a.Skip(2)), a[1] == "female"); Log("new: " + h.Said); return;
                case "h.add": h.Added(Directory.GetFiles(rest), Face.All().First(x => x.Name == h.FaceName)); Log("add: " + h.Said); _need = 1.5f; return;
                case "h.select": Log("select " + rest + " " + h.Select(rest)); _need = 1; return;
                case "h.delete": h.Delete(Face.All().First(x => x.Name == h.FaceName)); Log("delete: " + h.Said); _need = 1; return;
                case "h.share": h.ShareTo(rest); _need = 1; return;
                case "h.backup": h.BackupTo(rest); _need = 1; return;
                case "h.import": h.OpenFile(rest); _need = 1; return;
                case "h.tick": h.Ticks[int.Parse(a[1])].ExecuteDo(); _need = 1; return;
                case "h.work": if (h.IsWorking) { var q = _s.ToArray(); _s.Clear(); _s.Enqueue("h.work"); foreach (var x in q) _s.Enqueue(x); _need = .3f; } else Log("sheet: " + h.SheetTitle + " | " + h.SheetText.Replace("\n", " / ") + " | " + string.Join("; ", h.Ticks.Select(x => x.Text + "=" + x.Small)) + " | " + h.SheetYes + " | " + h.SheetOther + " | " + h.SheetNote); return;
                case "h.page": h.Pages[int.Parse(a[1])].ExecuteDo(); _need = 1; return;
                case "h.finish": if (h.IsBuilding || h.IsDownloading) { var q = _s.ToArray(); _s.Clear(); _s.Enqueue(string.Join(" ", a)); foreach (var x in q) _s.Enqueue(x); _need = 1; if (_n++ % 10 == 0) { Log("... " + h.NowTitle + " | " + h.NowLine + " " + h.NowHow + " | " + h.NowTime + " " + (h.IsDownloading ? h.DownloadState : "")); if (_n % 20 == 1) Shot("working"); } } else { _n = 0; Log("finished: " + h.Said + " " + h.DownloadState); } return;
                case "h.download": Setup.Start(Setup.Missing(Method.All()[Method.Preselected(Method.All())])); _need = 1; return;
                case "h.fps": _fpsN = 0; _fpsT = 0; _slow = 0; _fpsLog = float.Parse(a[1]); _need = _fpsLog + .5f; _tag = "home"; return;
            }
            Log("UNKNOWN " + a[0]);
        }
        private int _n;
        private void FaceLabLeft() => Log("left the screen");
    }
}
