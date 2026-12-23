using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>The FaceLab screen of the main menu.</summary>
    public class HomeScreen : ScreenBase
    {
        internal static string Person, OpenTab; internal HomeVM Vm { get; private set; } private GauntletLayer _layer;
        internal static void Open() { if (Game.Current == null && !(ScreenManager.TopScreen is HomeScreen)) ScreenManager.PushScreen(new HomeScreen()); }
        protected override void OnInitialize() { base.OnInitialize(); Vm = new HomeVM(); _layer = new GauntletLayer("FaceLabHome", 100); _layer.LoadMovie("FaceLabHome", Vm); _layer.InputRestrictions.SetInputRestrictions(); _layer.IsFocusLayer = true; AddLayer(_layer); ScreenManager.TrySetFocus(_layer); }
        protected override void OnFrameTick(float dt) { base.OnFrameTick(dt); Vm.Tick(dt); if (!Pick.Open && Input.IsKeyReleased(InputKey.Escape) && !InformationManager.IsAnyInquiryActive()) Vm.ExecuteClose(); }
        protected override void OnFinalize() { base.OnFinalize(); RemoveLayer(_layer); _layer = null; Vm.OnFinalize(); Vm = null; }
    }

    /// <summary>A row of any list: a text, a small text, on or off, and what a click does.</summary>
    public class RowVM : ViewModel
    {
        private readonly Action _do; private bool _on; private string _text, _small;
        internal RowVM(string text, string small, bool on, Action act) { _text = text; _small = small; _on = on; _do = act; }
        [DataSourceProperty] public string Text { get => _text; set { if (value != _text) { _text = value; OnPropertyChangedWithValue(value, "Text"); } } }
        [DataSourceProperty] public string Small { get => _small; set { if (value != _small) { _small = value; OnPropertyChangedWithValue(value, "Small"); } } }
        [DataSourceProperty] public bool IsOn { get => _on; set { if (value != _on) { _on = value; OnPropertyChangedWithValue(value, "IsOn"); } } }
        public void ExecuteDo() => _do?.Invoke();
    }

    /// <summary>One line of the Downloads and storage page.</summary>
    public class StoreVM : ViewModel
    {
        private readonly HomeVM _h; internal readonly Component C; internal readonly string Folder; private string _state = "", _size = ""; private bool _can;
        internal StoreVM(HomeVM h, Component c, string title, string what, string folder) { _h = h; C = c; Title = title; What = what; Folder = folder; }
        [DataSourceProperty] public string Title { get; } [DataSourceProperty] public string What { get; } [DataSourceProperty] public string PathText => Folder;
        [DataSourceProperty] public string State { get => _state; set { if (value != _state) { _state = value; OnPropertyChangedWithValue(value, "State"); } } }
        [DataSourceProperty] public string Size { get => _size; set { if (value != _size) { _size = value; OnPropertyChangedWithValue(value, "Size"); } } }
        [DataSourceProperty] public bool CanRemove { get => _can; set { if (value != _can) { _can = value; OnPropertyChangedWithValue(value, "CanRemove"); } } }
        public void ExecuteOpen() => Paths.Show(Folder);
        public void ExecuteRemove() => _h.AskRemove(this);
    }

    public class HomeVM : ViewModel
    {
        private class Shot { public string File, Caption; public int Stage; }
        private Face _face; private bool _female = true, _outputs, _follow = true; private List<Face> _all; private List<Head> _heads = new List<Head>(); private int _head, _photo, _shot, _tab; private List<string> _photos = new List<string>(); private List<Shot> _shots = new List<Shot>(); private JArray _stages = new JArray();
        private List<Method> _methods; private int _method; private string _said = ""; private float _slow, _fast; private int _seen = -1, _thumbs; private string _folderState = ""; private long _gpu; private Dictionary<string, long> _sizes = new Dictionary<string, long>(); private volatile bool _sizing;
        private static readonly string[] Every = typeof(HomeVM).GetProperties().Where(x => x.DeclaringType == typeof(HomeVM) && !typeof(IMBBindingList).IsAssignableFrom(x.PropertyType)).Select(x => x.Name).ToArray();
        private readonly Dictionary<string, object> _shown = new Dictionary<string, object>();

        internal HomeVM()
        {
            _methods = Method.All(); _all = Face.All(); try { _gpu = TaleWorlds.Engine.Utilities.GetGPUMemoryMB(); } catch (Exception) { }
            var f = Builder.Running ? Builder.For?.Folder : HomeScreen.Person; _face = _all.FirstOrDefault(x => x.Folder == f) ?? _all.FirstOrDefault(); if (_face != null) _female = _face.Female; Load(true); if (HomeScreen.OpenTab != null) { _tab = int.Parse(HomeScreen.OpenTab); HomeScreen.OpenTab = null; } else if (Setup.Missing(null).Count > 0 && _all.Count == 0) _tab = 1;
            if (Builder.Running) Outputs(true); FillStore(); Refresh();
        }
        // only what really changed is sent to the screen
        private void Refresh() { foreach (var n in Every) { var v = GetType().GetProperty(n).GetValue(this); if (_shown.TryGetValue(n, out var o) && Equals(o, v)) continue; _shown[n] = v; OnPropertyChanged(n); } }
        private void Say(string s) { _said = s ?? ""; Refresh(); }

        internal void Tick(float dt)
        {
            Pick.Tick(); var news = Builder.Tick();
            if (news && Builder.For?.Folder == _face?.Folder) { if (!Builder.Running) BuildEnded(); else if (_outputs) LoadShots(); }
            else if (news && !Builder.Running) { _all = Face.All(); FillFaces(); }
            if ((_fast -= dt) <= 0) { _fast = .25f; if (_thumbs != Thumbs.Count) _thumbs = Thumbs.Count; var c = Setup.Count * 1000 + Builder.Count; if (c != _seen) { _seen = c; FillStore(); } if (_tab == 1) StoreStates(); Refresh(); }
            if ((_slow -= dt) <= 0) { _slow = 1.5f; var s = State(); if (s != _folderState) { _folderState = s; Load(false); Refresh(); } }      // photos put into the folder with the Windows Explorer show up by themselves
        }
        private string State() { try { return string.Join("|", Face.All().Select(x => x.Folder)) + "|" + (_face == null ? "" : string.Join("|", _face.Photos())); } catch (Exception) { return ""; } }

        private void Load(bool newest)
        {
            _all = Face.All(); if (_face != null && !_all.Any(x => x.Folder == _face.Folder)) { _face = _all.FirstOrDefault(x => x.Female == _female); newest = true; } HomeScreen.Person = _face?.Folder; FillFaces();
            _photos = _face?.Photos() ?? new List<string>(); _photo = Math.Max(0, Math.Min(_photo, _photos.Count - 1)); _heads = _face?.Heads() ?? new List<Head>(); if (newest) _head = _heads.Count - 1; _head = Math.Max(0, Math.Min(_head, _heads.Count - 1)); LoadShots(); if (_folderState == "") _folderState = State();
        }
        private void FillFaces()
        {
            Faces.Clear(); foreach (var f in _all.Where(x => x.Female == _female)) { var p = f.Photos().Count; var h = f.Heads().Count; Faces.Add(new RowVM(f.Name, Building && Builder.For.Folder == f.Folder ? "building now" : h > 0 ? h + (h == 1 ? " version" : " versions") : p > 0 ? p + (p == 1 ? " photo" : " photos") : "no photos yet", f.Folder == _face?.Folder, () => { _face = f; _photo = 0; _said = ""; _follow = true; Load(true); Outputs(LiveHere || _heads.Count > 0); })); }
        }
        private Head Head => _heads.Count == 0 ? null : _heads[_head]; private bool Building => Builder.Running; private bool LiveHere => Builder.For != null && Builder.For.Folder == _face?.Folder && Builder.Status != null && (Builder.Running || (string)Builder.Status["state"] != "done"); private bool ShowLive => LiveHere && (Builder.Running || _heads.Count == 0 || _live); private bool _live;

        private void LoadShots()
        {
            var was = _shots.Count; var old = _shot; _shots = new List<Shot>(); _stages = new JArray(); string root = null;
            try
            {
                if (ShowLive) { _stages = Builder.Status["stages"] as JArray ?? new JArray(); root = (string)Builder.Status["folder"]; }
                else if (Head != null) { var f = Path.Combine(Head.Folder, "stages.json"); root = Head.Folder; if (File.Exists(f)) _stages = JArray.Parse(File.ReadAllText(f)); }
                for (var i = 0; i < _stages.Count; i++) foreach (var p in _stages[i]["pictures"] as JArray ?? new JArray()) { var f = Path.GetFullPath(Path.Combine(root, (string)p["file"])); if (Paths.Inside(f, root)) _shots.Add(new Shot { File = f, Caption = (string)p["caption"], Stage = i }); }
            }
            catch (Exception) { }
            if (_follow && ShowLive) _shot = _shots.Count - 1; else if (was != _shots.Count && !ShowLive) _shot = Math.Max(0, _shots.FindIndex(x => x.Stage == _stages.Count - 1)); else _shot = old; _shot = Math.Max(0, Math.Min(_shot, _shots.Count - 1)); FillStages();
        }
        private int StageNow => _shots.Count == 0 ? _stages.Count - 1 : _shots[_shot].Stage;
        private int _stageOnly = -1; private int StageShown => _stageOnly >= 0 && _stageOnly < _stages.Count ? _stageOnly : StageNow;
        private void FillStages()
        {
            while (Stages.Count > _stages.Count) Stages.RemoveAt(Stages.Count - 1);
            for (var i = 0; i < _stages.Count; i++)
            {
                var s = _stages[i]; var t = $"{i + 1}  {s["title"]}"; var u = s["seconds"]?.Type == JTokenType.Float || s["seconds"]?.Type == JTokenType.Integer ? Sec((double)s["seconds"]) : LiveHere && Builder.Running ? "now" : "stopped"; var n = i;
                if (i < Stages.Count) { Stages[i].Text = t; Stages[i].Small = u; Stages[i].IsOn = i == StageShown; } else Stages.Add(new RowVM(t, u, i == StageShown, () => ToStage(n)));
            }
        }
        private void ToStage(int n) { var k = _shots.FindIndex(x => x.Stage == n); if (k >= 0) { _shot = k; _stageOnly = -1; } else _stageOnly = n; _follow = ShowLive && _shot == _shots.Count - 1 && _stageOnly < 0; FillStages(); Refresh(); }
        private static string Sec(double s) => s >= 60 ? $"{(int)s / 60} min {(int)s % 60} s" : s >= 10 ? $"{s:0} s" : s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        private void Outputs(bool on) { _outputs = on; _stageOnly = -1; if (on) LoadShots(); Refresh(); }
        private void BuildEnded()
        {
            var ok = (string)Builder.Status["state"] == "done"; _live = !ok; _follow = true; if (ok) { Load(true); _shot = Math.Max(0, _shots.FindIndex(x => x.Stage == _stages.Count - 1)); FillStages(); _said = $"{Builder.For.Name}, {Builder.Version} is finished. " + (Installer.Problem ?? "Restart the game to see it in 3D and to use it."); }
            else { LoadShots(); _said = (string)Builder.Status["error"]; } _outputs = true; FillFaces();
        }

        // ---- the top
        [DataSourceProperty] public bool IsFaces => _tab == 0; [DataSourceProperty] public bool IsStore => _tab == 1; [DataSourceProperty] public bool IsHelp => _tab == 2;
        public void ExecuteFaces() { _tab = 0; _methods = Method.All(); Refresh(); } public void ExecuteStore() { _tab = 1; FillStore(); Refresh(); } public void ExecuteHelp() { _tab = 2; Refresh(); }
        public void ExecuteClose() { if (ScreenManager.TopScreen is HomeScreen) ScreenManager.PopScreen(); }
        [DataSourceProperty] public bool NeedsRestart => Installer.Waiting > 0 && !Building && !Setup.Running;
        [DataSourceProperty] public string RestartText => Installer.Waiting == 1 ? "1 new head is ready. The game has to start again to show it in 3D." : Installer.Waiting + " new heads are ready. The game has to start again to show them in 3D.";
        public void ExecuteRestart() => Restart.Now();

        // ---- left: the people
        [DataSourceProperty] public MBBindingList<RowVM> Faces { get; } = new MBBindingList<RowVM>(); [DataSourceProperty] public bool IsWomen => _female; [DataSourceProperty] public bool IsMen => !_female; [DataSourceProperty] public string FacesPath => Paths.Faces; [DataSourceProperty] public bool NoFaces => Faces.Count == 0;
        [DataSourceProperty] public string NoFacesText => _female ? "No women yet. Press New face." : "No men yet. Press New face.";
        private void Sex(bool f) { if (_female == f) return; _female = f; _face = _all.FirstOrDefault(x => x.Female == f); _said = ""; _photo = 0; Load(true); Outputs(LiveHere || _heads.Count > 0); }
        public void ExecuteWomen() => Sex(true); public void ExecuteMen() => Sex(false); public void ExecuteOpenFaces() { Directory.CreateDirectory(Paths.Faces); Paths.Show(Paths.Faces); }
        public void ExecuteNew() { var f = _female; InformationManager.ShowTextInquiry(new TextInquiryData(f ? "New woman" : "New man", "Whose face is it?", true, true, "Add", "Cancel", s => New(s, f), null, false, s => Tuple.Create(Face.NameProblem(s, f) == null, Face.NameProblem(s, f) ?? ""))); }
        internal void New(string s, bool female) { if (Face.NameProblem(s, female) != null) return; try { _face = Face.Create(s, female); _female = female; _photo = 0; _said = "Now add some photos."; Load(true); Outputs(false); } catch (Exception e) { Say(e.Message); } }
        internal bool Select(string name) { var f = _all.FirstOrDefault(x => x.Name == name); if (f == null) return false; _female = f.Female; _face = f; _photo = 0; Load(true); Outputs(_heads.Count > 0); return true; }

        // ---- middle: the pictures
        [DataSourceProperty] public bool HasFace => _face != null; [DataSourceProperty] public bool NoFace => _face == null; [DataSourceProperty] public string FaceName => _face?.Name ?? ""; [DataSourceProperty] public bool IsInputs => !_outputs; [DataSourceProperty] public bool IsOutputs => _outputs;
        public void ExecuteInputs() => Outputs(false); public void ExecuteOutputs() => Outputs(true);
        [DataSourceProperty] public string InputsText => $"Inputs ({_photos.Count})"; [DataSourceProperty] public string OutputsText => _shots.Count > 0 && _outputs ? $"Outputs ({_shots.Count})" : "Outputs";
        private string Raw => _outputs ? (_shots.Count == 0 || _stageOnly >= 0 ? "" : _shots[_shot].File) : _photos.Count == 0 ? "" : Thumbs.Of(_photos[_photo]);
        [DataSourceProperty] public string Picture => Raw == "?" ? "" : Raw; [DataSourceProperty] public bool HasPicture => Picture != "";
        [DataSourceProperty] public string Empty => HasPicture || _face == null ? "" : _outputs ? _stageOnly >= 0 ? "This step has no picture." : Building && LiveHere ? "The first picture comes in a few seconds." : _heads.Count == 0 ? "Nothing is built yet." : "This version has no step pictures." : _photos.Count == 0 ? "Add photos of " + _face.Name + ".\n\n4 to 6 clear photos from different angles work best:\n1 from the front, 1 or 2 turned a little, 1 from the side.\nEven light, hair away from the face, no glasses." : Raw == "?" ? "This picture can't be shown." : "Loading the picture...";
        [DataSourceProperty] public string Caption => _outputs ? (_shots.Count == 0 || _stageOnly >= 0 ? "" : $"{_shot + 1} of {_shots.Count}:  {_shots[_shot].Caption}") : _photos.Count == 0 ? "" : $"{_photo + 1} of {_photos.Count}:  {Path.GetFileName(_photos[_photo])}";
        [DataSourceProperty] public bool CanTurn => (_outputs ? _shots.Count : _photos.Count) > 1;
        private void Turn(int d) { if (_outputs) { if (_shots.Count == 0) return; _stageOnly = -1; _shot = (_shot + d + _shots.Count) % _shots.Count; _follow = ShowLive && _shot == _shots.Count - 1; FillStages(); } else if (_photos.Count > 0) _photo = (_photo + d + _photos.Count) % _photos.Count; Refresh(); }
        public void ExecutePrevious() => Turn(-1); public void ExecuteNext() => Turn(1);

        // ---- the steps
        [DataSourceProperty] public MBBindingList<RowVM> Stages { get; } = new MBBindingList<RowVM>(); private JToken St => StageShown >= 0 && StageShown < _stages.Count ? _stages[StageShown] : null; [DataSourceProperty] public bool HasStage => _outputs && St != null;
        [DataSourceProperty] public string StageTitle => St == null ? "" : $"Step {StageShown + 1}: {St["title"]}"; [DataSourceProperty] public string StageWhat => (string)St?["what"] ?? ""; [DataSourceProperty] public string StageTech => (string)St?["tech"] ?? "";
        [DataSourceProperty] public string StageValues => St?["values"] is JArray v && v.Count > 0 ? string.Join("\n", v.Select(x => (string)x)) : "";
        [DataSourceProperty] public bool HasValues => StageValues != "";

        // ---- right: building
        private Method M => _methods.Count == 0 ? null : _methods[Math.Min(_method, _methods.Count - 1)]; [DataSourceProperty] public string MethodName => M == null ? "No method found" : M.Name + (M.Mine ? " (yours)" : ""); [DataSourceProperty] public string MethodText => M == null ? "" : M.Text("description"); [DataSourceProperty] public string MethodFacts => M == null ? "" : $"By {M.Text("author")}. Takes {M.Text("time")}. Photos: {M.Text("photos")}."; [DataSourceProperty] public bool CanSwitchMethod => _methods.Count > 1;
        public void ExecuteMethodBack() { _method = (_method + _methods.Count - 1) % _methods.Count; Refresh(); } public void ExecuteMethodNext() { _method = (_method + 1) % _methods.Count; Refresh(); }
        public void ExecuteAdd() { var f = _face; if (f != null) Pick.Photos(x => Added(x, f)); }
        internal void Added(string[] x, Face f) { var bad = Pick.Copy(x, f); if (f.Folder == _face?.Folder) { Load(false); _photo = Math.Max(0, _photos.Count - 1); Outputs(false); } Say(bad.Count > 0 ? "Could not be read as a picture: " + string.Join(", ", bad) : $"{x.Length} photo{(x.Length == 1 ? "" : "s")} added."); }
        public void ExecuteRemovePhoto() { if (_photos.Count == 0 || _outputs) return; var p = _photos[_photo]; var e = Manage.ToBin(p, _face.Inputs); Load(false); Say(e ?? Path.GetFileName(p) + " is in the Recycle Bin."); }
        [DataSourceProperty] public bool CanRemovePhoto => !_outputs && _photos.Count > 0;
        [DataSourceProperty] public bool CanBuild => _face != null && !Building && !Setup.Running && _photos.Count > 0 && M != null; [DataSourceProperty] public string BuildText => _heads.Count == 0 ? "Build the face" : "Build again, as " + (_face?.NextVersion() ?? "");
        [DataSourceProperty] public bool IsBuilding => Building; [DataSourceProperty] public bool NotBuilding => !Building;
        public void ExecuteBuild()
        {
            if (!CanBuild) return; var miss = Setup.Missing(M); if (miss.Count == 1 && miss[0].Kind == "prepared") { Say("The game was updated, so its heads are measured again first. This takes about 1 minute, then press Build again."); Setup.Start(miss); return; }
            if (miss.Count > 0) { InformationManager.ShowInquiry(new InquiryData("Something is still missing", $"The method \"{M.Name}\" needs {miss.Count} more thing{(miss.Count == 1 ? "" : "s")}: {string.Join(", ", miss.Select(x => x.Title))}.", true, true, "Show me", "Cancel", ExecuteStore, null)); return; }
            try { _follow = true; _live = true; _said = ""; Builder.Start(_face, M); Outputs(true); FillFaces(); } catch (Exception e) { Say("The build could not start: " + e.Message); }
        }
        public void ExecuteStop() { Builder.Stop(); }
        private double Since(string k) => Builder.Status?[k] == null ? 0 : Math.Max(0, (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - (double)Builder.Status[k]); private int Step => (int?)Builder.Status?["step"] ?? 0; private int Steps => Math.Max(1, (int?)Builder.Status?["steps"] ?? 1);
        [DataSourceProperty] public string NowTitle => !Building ? "" : Step == 0 ? $"{Builder.For.Name}: starting" : $"{Builder.For.Name}: step {Step} of {Steps}, {(Builder.Status["stages"] as JArray)?.LastOrDefault()?["title"]}"; [DataSourceProperty] public string NowTime => !Building || Step == 0 ? "" : $"{(int)Since("stage_started")} s on this step, {(int)Since("started")} s in all"; [DataSourceProperty] public string NowProgress => !Building ? "" : (string)Builder.Status?["progress"] ?? "";
        [DataSourceProperty] public float NowBar => !Building ? 0 : 500f * Math.Max(0, Step - 1) / Steps + 8;

        // ---- right: the versions
        [DataSourceProperty] public bool HasHead => Head != null && !Building; [DataSourceProperty] public string HeadName => Head == null ? "" : $"{Head.Name}  ({_head + 1} of {_heads.Count})"; [DataSourceProperty] public bool CanTurnHead => _heads.Count > 1; [DataSourceProperty] public bool CanSee => Head != null && Head.InGame && !Building;
        [DataSourceProperty] public string HeadText => Head == null ? "" : $"{Head.Text("method")}, {Head.Text("photos")} photo{(Head.Text("photos") == "1" ? "" : "s")}, {Head.Text("seconds")} s, {Head.Text("built")}" + (Head.InGame ? "" : "\nIn 3D after a restart of the game."); [DataSourceProperty] public string Notes => _outputs || Head == null || !(Head.Info["notes"] is JArray n) || n.Count == 0 ? "" : "About the photos of " + Head.Name + ":\n" + string.Join("\n", n.Select(x => "- " + (string)x));
        private void TurnHead(int d) { if (_heads.Count == 0) return; _head = (_head + d + _heads.Count) % _heads.Count; _live = false; _follow = false; Outputs(true); }
        public void ExecuteHeadBack() => TurnHead(-1); public void ExecuteHeadNext() => TurnHead(1);
        public void ExecuteSee() { if (!CanSee) return; Models.Load(); FaceScreen.Show("model_" + Head.Race); }
        public void ExecuteRenameHead() { var h = Head; if (h == null) return; InformationManager.ShowTextInquiry(new TextInquiryData("Rename", "New name for " + h.Name + ":", true, true, "Rename", "Cancel", s => { try { File.WriteAllText(Path.Combine(h.Folder, "name.txt"), s.Trim()); } catch (Exception e) { _said = e.Message; } Load(false); Refresh(); }, null, false, s => Tuple.Create(Manage.NameProblem(s) == null, Manage.NameProblem(s) ?? ""), "", h.Name)); }
        public void ExecuteDeleteHead() { var h = Head; if (h == null) return; InformationManager.ShowInquiry(new InquiryData($"Delete {h.Of.Name}, {h.Name}?", "It goes to the Windows Recycle Bin. The photos and the other versions stay. Characters in a campaign that wear this face get their own face back.", true, true, "Delete", "Cancel", () => DeleteHead(h), null)); }
        internal void DeleteHead(Head h) { var e = Manage.ToBin(h.Folder, h.Of.Versions); Installer.Sync(); Models.Load(); Load(true); Outputs(_heads.Count > 0); Say(e ?? "Deleted. It is in the Recycle Bin."); }
        public void ExecuteDeleteFace() { var f = _face; if (f == null || Building && Builder.For.Folder == f.Folder) return; InformationManager.ShowInquiry(new InquiryData("Delete " + f.Name + "?", $"The whole folder with {f.Photos().Count} photos and {f.Heads().Count} versions goes to the Windows Recycle Bin.", true, true, "Delete", "Cancel", () => { var e = Manage.ToBin(f.Folder, Paths.Faces); Installer.Sync(); Models.Load(); Load(true); Outputs(_heads.Count > 0); Say(e ?? f.Name + " is in the Recycle Bin."); }, null)); }
        public void ExecuteOpenFace() { if (_face != null) Paths.Show(_face.Folder); } public void ExecuteOpenMethods() => Paths.Show(M?.Folder ?? Paths.Module);
        [DataSourceProperty] public string Said => _said;

        // ---- downloads and storage
        [DataSourceProperty] public MBBindingList<StoreVM> Store { get; } = new MBBindingList<StoreVM>();
        private void FillStore()
        {
            Store.Clear(); foreach (var c in Setup.All()) Store.Add(new StoreVM(this, c, c.Title, c.What + (c.Licence == "" ? "" : " Licence: " + c.Licence + "."), c.FullPath));
            Store.Add(new StoreVM(this, null, "Your faces", "Photos and built heads of everybody. Delete single people or versions on the first page.", Paths.Faces)); Store.Add(new StoreVM(this, null, "Copies inside the game", "The game can only read heads from its own folder. They follow your faces by themselves.", Installer.Packs)); Store.Add(new StoreVM(this, null, "Logs", "What the last builds and downloads said. Useful when you report a problem.", Paths.Logs)); StoreStates(); Measure();
        }
        private void Measure() { if (_sizing) return; _sizing = true; var p = Store.Select(x => x.Folder).Where(x => !Setup.Running || x != Paths.PythonDir).ToList(); System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { _sizes = p.Distinct().ToDictionary(x => x, Paths.Size); } finally { _sizing = false; } }); }
        private void StoreStates()
        {
            foreach (var s in Store) { var has = _sizes.TryGetValue(s.Folder, out var n); s.Size = !has ? "..." : n > 0 ? Paths.Mb(n) : "0 MB"; var r = s.C?.Ready ?? false; s.State = s.C == null ? "" : r ? "Ready" : Setup.Now == s.C.Id ? "Working..." : s.C.Kind == "prepared" ? "Made after the downloads" : "Missing, " + Paths.Mb(s.C.Download); s.CanRemove = !Setup.Running && !Building && (s.C == null ? s.Folder == Paths.Logs && n > 0 : r || n > 0); }
        }
        internal void AskRemove(StoreVM s) { InformationManager.ShowInquiry(new InquiryData("Remove " + s.Title + "?", $"{s.Folder}\n\nThis frees {s.Size}. " + (s.C == null ? "The logs are gone then." : "Your faces stay and keep working. To build new ones, it has to be downloaded or made again."), true, true, "Remove", "Cancel", () => Remove(s), null)); }
        internal void Remove(StoreVM s) { string e = null; if (s.C != null) e = Setup.Remove(s.C); else try { foreach (var f in Directory.GetFiles(Paths.Logs, "*.log")) File.Delete(f); } catch (Exception x) { e = x.Message; } _storeSaid = e ?? s.Title + ": removed."; FillStore(); Refresh(); }
        private string _storeSaid = ""; private List<Component> _missing; private int _missingAt = -1; private List<Component> Missing { get { var c = Setup.Count; if (_missing == null || _missingAt != c) { _missing = Setup.Missing(null); _missingAt = c; } return _missing; } }
        [DataSourceProperty] public string StorePath => Paths.Downloads; [DataSourceProperty] public string StoreTotal => $"All downloads together: {Paths.Mb(Store.Where(x => x.C != null).Sum(x => _sizes.TryGetValue(x.Folder, out var n) ? n : 0))}.  Free on {Path.GetPathRoot(Paths.Downloads)} {Paths.Mb(Paths.Free(Paths.Downloads))}.";
        [DataSourceProperty] public bool CanDownload => !Setup.Running && !Building && Missing.Count > 0; [DataSourceProperty] public string DownloadText => Setup.Running ? "Downloading..." : Missing.Count == 0 ? "Everything is downloaded" : Missing.Sum(x => x.Download) == 0 ? "Prepare" : $"Download everything ({Paths.Mb(Missing.Sum(x => x.Download))})"; [DataSourceProperty] public bool IsDownloading => Setup.Running;
        [DataSourceProperty] public string DownloadState => Setup.Running ? Setup.Text + (Setup.Of > 0 ? $"   {Paths.Mb(Setup.Got)} of {Paths.Mb(Setup.Of)}   {Setup.Speed()}" : "") : Setup.Error != "" ? Setup.Error : _storeSaid != "" ? _storeSaid : Setup.Text; [DataSourceProperty] public float DownloadBar => !Setup.Running || Setup.Of <= 0 ? 0 : (float)(700.0 * Math.Min(1, (double)Setup.Got / Setup.Of));
        [DataSourceProperty] public string CardText => !File.Exists(Path.Combine(Environment.SystemDirectory, "nvcuda.dll")) ? "No NVIDIA graphics card was found. Building needs one. Finished faces work on every card." : _gpu > 0 && _gpu < 7500 ? $"Your graphics card has {_gpu / 1024.0:0} GB of memory. Building was tested with 16 GB and needs about 6 GB free, so it may run out of memory." : "";
        public void ExecuteDownload()
        {
            if (!CanDownload) return; _storeSaid = ""; var m = Missing; if (m.Any(x => x.Licence.Contains("non-commercial"))) InformationManager.ShowInquiry(new InquiryData("Before the download", $"These programs and networks come from their own makers, each with its own licence. You find the licence in every line of the list.\n\nMeta Sapiens may only be used for non-commercial purposes (CC BY-NC 4.0).\n\nIn all {Paths.Mb(m.Sum(x => x.Download))} are downloaded, and {Paths.Mb(m.Sum(x => x.Bytes))} are used on the disk in\n{Paths.Downloads}", true, true, "Agree and download", "Cancel", () => Setup.Start(m), null)); else Setup.Start(m);
        }
        public void ExecuteStopDownload() => Setup.Stop(); public void ExecuteOpenStore() { Directory.CreateDirectory(Paths.Downloads); Paths.Show(Paths.Downloads); }
        public void ExecuteMoveStore() { if (Setup.Running || Building) return; Pick.Folder(Paths.Downloads, f => { try { var d = Path.GetFileName(f.TrimEnd('\\')).Equals("FaceLab", StringComparison.OrdinalIgnoreCase) ? f : Path.Combine(f, "FaceLab"); var old = Paths.Downloads; Paths.SetDownloads(d); _missing = null; _storeSaid = "New downloads go to " + d + "." + (Directory.Exists(old) && old != d ? " What is already in " + old + " stays there: move it by hand, or delete it." : ""); } catch (Exception e) { _storeSaid = e.Message; } FillStore(); Refresh(); }); }
        [DataSourceProperty] public string MethodsPath => Paths.MyMethods; public void ExecuteOpenMine() { Directory.CreateDirectory(Paths.MyMethods); Paths.Show(Paths.MyMethods); } public void ExecuteOpenGuide() => Paths.Show(Path.Combine(Paths.Module, "METHODS.md"));
    }

    /// <summary>Closes the game and starts it again with the same mods.</summary>
    internal static class Restart
    {
        internal static void Now()
        {
            try
            {
                var p = System.Diagnostics.Process.GetCurrentProcess(); var c = Environment.CommandLine; var a = c.StartsWith("\"") ? c.Substring(c.IndexOf('"', 1) + 1).Trim() : c.Contains(" ") ? c.Substring(c.IndexOf(' ') + 1).Trim() : ""; var q = "'"; string Q(string s) => q + s.Replace("'", "''") + q; var exe = p.MainModule.FileName;
                var i = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -WindowStyle Hidden -Command \"Wait-Process -Id {p.Id} -Timeout 120 -ErrorAction SilentlyContinue; Start-Sleep 2; Start-Process -FilePath {Q(exe)} {(a == "" ? "" : "-ArgumentList " + Q(a).Replace("\"", "\\\""))} -WorkingDirectory {Q(Path.GetDirectoryName(exe))}\"") { UseShellExecute = false, CreateNoWindow = true };
                i.EnvironmentVariables["FACELAB_OPEN"] = "1"; System.Diagnostics.Process.Start(i); TaleWorlds.Engine.Utilities.QuitGame();
            }
            catch (Exception e) { InformationManager.DisplayMessage(new InformationMessage("Please restart the game by hand. " + e.Message)); }
        }
    }
}
