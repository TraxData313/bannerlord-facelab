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
        internal static string Person, OpenTab, Say; internal HomeVM Vm { get; private set; } private GauntletLayer _layer;
        internal static void Open() { if (Game.Current == null && !(ScreenManager.TopScreen is HomeScreen)) ScreenManager.PushScreen(new HomeScreen()); }
        protected override void OnInitialize() { base.OnInitialize(); Vm = new HomeVM(); _layer = new GauntletLayer("FaceLabHome", 100); _layer.LoadMovie("FaceLabHome", Vm); _layer.InputRestrictions.SetInputRestrictions(); _layer.IsFocusLayer = true; AddLayer(_layer); ScreenManager.TrySetFocus(_layer); }
        protected override void OnFrameTick(float dt) { base.OnFrameTick(dt); Vm.Tick(dt); if (!Pick.Open && Input.IsKeyReleased(InputKey.Escape) && !InformationManager.IsAnyInquiryActive()) { if (Vm.GuideOpen) Vm.ExecuteGuideClose(); else if (Vm.IsSheet) Vm.ExecuteSheetClose(); else Vm.ExecuteClose(); } }
        protected override void OnFinalize() { base.OnFinalize(); PhotoCheck.Stop(); RemoveLayer(_layer); _layer = null; Vm.OnFinalize(); Vm = null; }
    }

    /// <summary>The colour of the screens: pink while the player works on a woman, blue on a man, amber where it is about neither.</summary>
    internal static class Tint
    {
        internal static string Accent(bool? woman) => woman == null ? "#A8772BFF" : woman.Value ? "#B83A74FF" : "#2F6DB5FF";
        internal static string Light(bool? woman) => woman == null ? "#E0B567FF" : woman.Value ? "#F2A0C4FF" : "#8FC4F2FF";
        internal static string Deep(bool? woman) => woman == null ? "#4A3517FF" : woman.Value ? "#4A1A30FF" : "#1A3350FF";
    }

    /// <summary>A row of any list: a text, a small text, on or off, and what a click does.</summary>
    public class RowVM : ViewModel
    {
        private readonly Action _do; private bool _on; private string _text, _small;
        internal RowVM(string text, string small, bool on, Action act, bool? woman = null, string under = "", string date = "", string photo = "", string result = "") { Date = date; Photo = photo; Result = result; _text = text; _small = small; _on = on; _do = act; Accent = Tint.Accent(woman); Under = under; }
        [DataSourceProperty] public string Accent { get => _accent; set { if (value != _accent) { _accent = value; OnPropertyChangedWithValue(value, "Accent"); } } } private string _accent;
        [DataSourceProperty] public string Under { get; } [DataSourceProperty] public string Date { get; } [DataSourceProperty] public string Photo { get; } [DataSourceProperty] public string Result { get; }
        /// <summary>A model in a list: a small photo and the finished head beside it, how it was made, and when.</summary>
        internal static RowVM Of(Face f, string small, bool on, Action act) { var p = f.Photos(); var h = f.Head(); return new RowVM(f.Name, small, on, act, f.Female, f.MadeWith(h, p.Count), f.MadeText, f.Cover(p), h == null ? "" : Sharing.PictureOf(h) ?? ""); }
        [DataSourceProperty] public string Text { get => _text; set { if (value != _text) { _text = value; OnPropertyChangedWithValue(value, "Text"); } } }
        [DataSourceProperty] public string Small { get => _small; set { if (value != _small) { _small = value; OnPropertyChangedWithValue(value, "Small"); } } }
        [DataSourceProperty] public bool IsOn { get => _on; set { if (value != _on) { _on = value; OnPropertyChangedWithValue(value, "IsOn"); } } }
        public void ExecuteDo() => _do?.Invoke();
    }

    /// <summary>An example picture of the photo guide.</summary>
    public class ShotVM : ViewModel
    {
        internal ShotVM(string picture, string title, string text) { Picture = picture; Title = title; Text = text; }
        [DataSourceProperty] public string Picture { get; } [DataSourceProperty] public string Title { get; } [DataSourceProperty] public string Text { get; }
    }

    /// <summary>The examples and prompts of the photo guide, from guide\guide.json in the module.</summary>
    internal class Guide
    {
        internal readonly MBBindingList<ShotVM> Good = new MBBindingList<ShotVM>(), Bad = new MBBindingList<ShotVM>(); internal readonly List<KeyValuePair<string, string>> Prompts = new List<KeyValuePair<string, string>>();
        internal static Guide Read()
        {
            var g = new Guide(); var d = Path.Combine(Paths.Module, "guide");
            try
            {
                var j = JObject.Parse(File.ReadAllText(Path.Combine(d, "guide.json")));
                foreach (var k in new[] { "good", "bad" }) foreach (var x in j[k] ?? new JArray()) (k == "good" ? g.Good : g.Bad).Add(new ShotVM(Path.Combine(d, (string)x["picture"]), (string)x["title"] ?? "", (string)x["text"] ?? ""));
                foreach (var x in j["prompts"] ?? new JArray()) g.Prompts.Add(new KeyValuePair<string, string>((string)x["name"] ?? "", File.ReadAllText(Path.Combine(d, (string)x["file"])).Replace("\r", "").Trim()));
            }
            catch (Exception) { }
            return g;
        }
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

    public partial class HomeVM : ViewModel
    {
        private class Shot { public string File, Caption; public int Stage; public bool Live; }
        private Face _face; private bool _female = true, _outputs, _follow = true; private List<Face> _all; private Head _head; private int _photo, _shot, _tab; private List<string> _photos = new List<string>(); private List<Shot> _shots = new List<Shot>(); private JArray _stages = new JArray();
        private List<Method> _methods; private int _method; private string _said = ""; private float _slow, _fast; private int _seen = -1, _thumbs; private string _folderState = ""; private long _gpu; private Dictionary<string, long> _sizes = new Dictionary<string, long>(); private volatile bool _sizing;
        private static readonly string[] Every = typeof(HomeVM).GetProperties().Where(x => x.DeclaringType == typeof(HomeVM) && !typeof(IMBBindingList).IsAssignableFrom(x.PropertyType)).Select(x => x.Name).ToArray();
        private readonly Dictionary<string, object> _shown = new Dictionary<string, object>();

        internal HomeVM()
        {
            _methods = Method.All(); _method = _chosen != null && _methods.Any(x => x.Folder == _chosen) ? _methods.FindIndex(x => x.Folder == _chosen) : Method.Preselected(_methods); _all = Face.All(); try { _gpu = TaleWorlds.Engine.Utilities.GetGPUMemoryMB(); } catch (Exception) { }
            var f = Builder.Running && HomeScreen.OpenTab == null ? Builder.For?.Folder : HomeScreen.Person; _face = _all.FirstOrDefault(x => x.Folder == f) ?? _all.FirstOrDefault(); if (_face != null) _female = _face.Female; Load(); if (HomeScreen.OpenTab != null) { _tab = int.Parse(HomeScreen.OpenTab); HomeScreen.OpenTab = null; } else _tab = NeedsDownload && !Builder.Running ? 0 : 1; _said = HomeScreen.Say ?? Installer.Problem ?? ""; HomeScreen.Say = null;
            if (LiveHere || _head != null) Outputs(true); FillStore(); Refresh();
        }
        // only what really changed is sent to the screen
        private void Refresh() { foreach (var n in Every) { var v = GetType().GetProperty(n).GetValue(this); if (_shown.TryGetValue(n, out var o) && Equals(o, v)) continue; _shown[n] = v; OnPropertyChanged(n); } }
        private void Say(string s) { _said = s ?? ""; Refresh(); }

        internal void Tick(float dt)
        {
            Pick.Tick(); if (PhotoCheck.Tick()) { LookAtPhotos(); Refresh(); } Work.Tick(); var news = Builder.Tick(); var ended = news && !Builder.Running;
            if (news && Builder.For?.Folder == _face?.Folder) { if (!Builder.Running) BuildEnded(); else if (_outputs) LoadShots(); }
            else if (news && !Builder.Running) { _all = Face.All(); FillFaces(); }
            if (ended && (string)Builder.Status["state"] != "done" && Builder.Total == 1) _armed = false; if (_armed && !Busy && !Pick.Open && !InformationManager.IsAnyInquiryActive()) { _armed = false; if (Setup.Error == "" && _waiting.Count > 0) { Restart.Now(_face?.Folder); return; } }
            if ((_fast -= dt) <= 0) { _fast = .25f; if (_thumbs != Thumbs.Count) _thumbs = Thumbs.Count; var c = Setup.Count * 1000 + Builder.Count; if (c != _seen) { _seen = c; FillStore(); FillFaces(); } if (_tab == 0) StoreStates(); Refresh(); }
            if ((_slow -= dt) <= 0) { _slow = 1.5f; var s = State(); if (s != _folderState) { _folderState = s; Load(); Refresh(); } if (CanTakePictures) { FaceScreen.TakePictures(); return; } LookAtPhotos(); if (_method == _was && !IsMethodMissing) Builder.Prepare(M); _was = _method; }      // photos put into the folder with the Windows Explorer show up by themselves
        }
        /// <summary>A finished model gets its pictures from the game by itself, as soon as the player leaves the mouse and the keys alone for a moment.</summary>
        private bool CanTakePictures => AutoPictures && IsPhotos && !IsGuide && !IsSheet && !IsWorking && !_armed && !Pick.Open && !InformationManager.IsAnyInquiryActive() && FaceScreen.PictureNext() != null && Idle.Seconds > 4 && !Idle.Minimised;
        internal static bool AutoPictures = true; private int _was = -1;
        private string State() { try { return string.Join("|", Face.All().Select(x => x.Folder)) + "|" + (_face == null ? "" : string.Join("|", _face.Photos())); } catch (Exception) { return ""; } }

        private void Load()
        {
            _all = Face.All(); if (_face != null) { var same = _all.FirstOrDefault(x => x.Folder == _face.Folder); if (same == null) _photo = 0; _face = same ?? _all.FirstOrDefault(x => x.Female == _female); } HomeScreen.Person = _face?.Folder; FillFaces();
            _photos = _face?.Photos() ?? new List<string>(); _photo = Math.Max(0, Math.Min(_photo, _photos.Count - 1)); _head = _face?.Head(); _look = PhotoCheck.Of(_face); LoadShots(); if (_folderState == "") _folderState = State();
        }
        private void FillFaces()
        {
            _waiting = _all.Where(x => x.Head() is Head h && !h.InGame).ToList(); Faces.Clear(); foreach (var f in _all.Where(x => x.Female == _female)) { var h = f.Head(); Faces.Add(RowVM.Of(f, Building && Builder.For.Folder == f.Folder ? "building now" + (Builder.Total > 1 ? $", {Builder.Number} of {Builder.Total}" : "") : Builder.PlaceOf(f) is var q && q > 0 ? $"queue {q} of {Builder.Total}" + (Places.Live && Builder.NoPlace(f) ? ", needs a restart" : "") : h == null && Builder.Failed.ContainsKey(f.Folder) ? "didn't work" : h != null ? (h.Info["shared"] != null ? "shared, " : "") + (h.InGame ? "ready" : h.Info["shared"] != null ? "needs restart" : "needs a restart") : "", f.Folder == _face?.Folder, () => Go(f))); }
        }
        private Head Head => _head; private bool Building => Builder.Running; private bool LiveHere => Builder.For != null && Builder.For.Folder == _face?.Folder && Builder.Status != null && (Builder.Running || (string)Builder.Status["state"] != "done"); private bool ShowLive => LiveHere && (Builder.Running || _head == null || _live); private bool _live;

        private void LoadShots()
        {
            var was = _shots.Count; var old = _shot; _shots = new List<Shot>(); _stages = new JArray(); string root = null;
            try
            {
                if (ShowLive) { _stages = Builder.Status["stages"] as JArray ?? new JArray(); root = (string)Builder.Status["folder"]; }
                else if (Head != null) { var f = Path.Combine(Head.Folder, "stages.json"); root = Head.Folder; if (File.Exists(f)) _stages = JArray.Parse(File.ReadAllText(f)); _stages.Add(InGame(root, Head.InGame)); }
                for (var i = 0; i < _stages.Count; i++) { if ((bool?)_stages[i]["live"] == true) _shots.Add(new Shot { File = "", Caption = "Live", Stage = i, Live = true }); foreach (var p in _stages[i]["pictures"] as JArray ?? new JArray()) { var f = Path.GetFullPath(Path.Combine(root, (string)p["file"])); if (Paths.Inside(f, root)) _shots.Add(new Shot { File = f, Caption = (string)p["caption"], Stage = i }); } }
            }
            catch (Exception) { }
            if (_follow && ShowLive) _shot = _shots.Count - 1; else if (was != _shots.Count && !ShowLive) _shot = LastWithPicture; else _shot = old; _shot = Math.Max(0, Math.Min(_shot, _shots.Count - 1)); FillStages();
        }
        // the last step is not made by the method: it comes from Customize final appearance
        private static JObject InGame(string folder, bool live)
        {
            var p = new JArray(); for (var i = 0; i < Snap.Files.Length; i++) if (File.Exists(Path.Combine(folder, Snap.Files[i]))) p.Add(new JObject { ["file"] = Snap.Files[i], ["caption"] = i == 0 ? "In the game, from the front" : "In the game, turned halfway" });
            return new JObject { ["title"] = "In the game", ["live"] = live, ["small"] = live ? "3D" : "not yet", ["what"] = live ? "The finished character, live in 3D, with hair, body and clothes. Drag it with the mouse to turn it, and roll the wheel to come closer. " + (p.Count > 0 ? "The next 2 pictures are from Customize final appearance. Each Save makes new ones." : "Customize final appearance also takes 2 pictures.") : p.Count > 0 ? "The character as you last saved it in Customize final appearance, with hair, body and the light of the game. Each Save makes new pictures." : "Press Customize final appearance, then Save. FaceLab then takes a picture of the character in the game, with hair and body, and shows it here.", ["tech"] = (live ? "Live: the character view of the game's own clan and encyclopedia screens, with the camera at the head. " : "") + "Pictures: the game's own face screen, always from the same place and with the same size of the head.", ["pictures"] = p };
        }
        private int LastWithPicture { get { var s = _shots.FindLastIndex(x => !x.Live || FaceScreen.Loaded); return s < 0 ? 0 : _shots.FindIndex(x => x.Stage == _shots[s].Stage && (!x.Live || FaceScreen.Loaded)); } }
        private int StageNow => _shots.Count == 0 ? _stages.Count - 1 : _shots[_shot].Stage;
        private int _stageOnly = -1; private int StageShown => _stageOnly >= 0 && _stageOnly < _stages.Count ? _stageOnly : StageNow;
        private void FillStages()
        {
            while (Stages.Count > _stages.Count) Stages.RemoveAt(Stages.Count - 1);
            for (var i = 0; i < _stages.Count; i++)
            {
                var s = _stages[i]; var t = $"{i + 1}  {s["title"]}"; var u = s["small"] != null ? (string)s["small"] : s["seconds"]?.Type == JTokenType.Float || s["seconds"]?.Type == JTokenType.Integer ? Sec((double)s["seconds"]) : LiveHere && Builder.Running ? "now" : "stopped"; var n = i;
                if (i < Stages.Count) { Stages[i].Text = t; Stages[i].Small = u; Stages[i].IsOn = i == StageShown; Stages[i].Accent = Tint.Accent(_female); } else Stages.Add(new RowVM(t, u, i == StageShown, () => ToStage(n), _female));
            }
        }
        private void ToStage(int n) { var k = _shots.FindIndex(x => x.Stage == n); if (k >= 0) { _shot = k; _stageOnly = -1; } else _stageOnly = n; _follow = ShowLive && _shot == _shots.Count - 1 && _stageOnly < 0; FillStages(); Refresh(); if (ShowLoad) ExecuteLive(); }
        private static string Sec(double s) => s >= 60 ? $"{(int)s / 60} min {(int)s % 60} s" : s >= 10 ? $"{s:0} s" : s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        private void Outputs(bool on) { _guide = false; CloseSheet(); _outputs = on; _stageOnly = -1; if (on) LoadShots(); Refresh(); }
        private void BuildEnded()
        {
            var ok = (string)Builder.Status["state"] == "done"; _live = !ok; _follow = true; if (ok) { Load(); _shot = LastWithPicture; FillStages(); _said = Installer.Problem ?? $"{Builder.For.Name} is finished."; }
            else { LoadShots(); _said = (string)Builder.Status["error"]; } _outputs = true; FillFaces();
        }

        // ---- the top, and the line at the bottom that says what comes next
        [DataSourceProperty] public bool IsStore => _tab == 0; [DataSourceProperty] public bool IsPhotos => _tab == 1; [DataSourceProperty] public bool IsHelp => _tab == 3; [DataSourceProperty] public bool IsModels => _tab == 1; [DataSourceProperty] public bool HasTabs => true;
        private void Tab(int n) { _tab = n; _said = ""; _methods = Method.All(); if (n == 0) FillStore(); Refresh(); }
        public void ExecuteStore() => Tab(0); public void ExecutePhotos() => Tab(1); public void ExecuteHelp() => Tab(3);
        public void ExecuteClose() { if (!(ScreenManager.TopScreen is HomeScreen)) return; if (FaceScreen.Loaded) FaceScreen.End(); else ScreenManager.PopScreen(); }
        // a restart reads all finished models at once. While something is being built or downloaded it would stop that, so it can be left waiting for the end
        private List<Face> _waiting = new List<Face>(); private static bool _armed; private bool Busy => Building || Builder.Queue.Count > 0 || Setup.Running; private string BusyWith => Builder.Total > 1 && (Building || Builder.Queue.Count > 0) ? "the queue" : Building ? Builder.For.Name : "the download";
        private string RestartButton => !Busy ? "Restart the game now" : _armed ? "Don't restart by itself" : "Restart when " + BusyWith + " is finished";
        private void RestartOrWait() { if (!Busy) { Restart.Now(_face?.Folder); return; } _armed = !_armed; Refresh(); }
        [DataSourceProperty] public bool WaitsForRestart => HasHead && !Head.InGame; [DataSourceProperty] public string RestartText => !WaitsForRestart ? "" : $"{_face.Name} is finished, but the game reads new models only while it starts. " + (!Busy ? "Restart it, and FaceLab opens again right here. Then you can customize the final appearance." : _armed ? $"The game restarts by itself as soon as {BusyWith} is finished. Stay on this screen until then." : $"A restart now would stop {BusyWith}, so it has to wait for that. Press the button, and the game restarts by itself.") + (_waiting.Count > 1 ? $" 1 restart is enough for all {_waiting.Count} waiting models." : "");
        [DataSourceProperty] public string RestartLabel => RestartButton; public void ExecuteRestart() => RestartOrWait();
        private bool NoDownloads => NeedsDownload && !Fetching;
        [DataSourceProperty] public string NextText =>
            _tab == 0 ? (NeedsDownload ? Fetching ? "While this runs, you can already add models and photos in the next tab." : "Start here: press Download everything. It is needed only once." : "Everything is here. Next: make a model from photos.")
            : NoDownloads && _head == null ? "First FaceLab needs its downloads, only once."
            : _tab == 3 ? "Ready to start? Go to Photos to 3D."
            : Building && LiveHere ? _armed ? $"The game restarts by itself as soon as {_face.Name} is finished. Stay on this screen until then." : _waiting.Count > 0 ? $"{_face.Name} is being built. {(_waiting.Count == 1 ? _waiting[0].Name + " is" : _waiting.Count + " models are")} finished and can be opened after a restart." : $"{_face.Name} is being built. You can add more models to the queue, or close FaceLab and play on. If you exit the game, the build stops."
            : _face == null ? "Press New model to begin."
            : _head != null ? !_head.InGame ? _armed ? $"The game restarts by itself as soon as {BusyWith} is finished." : $"{_face.Name} needs 1 restart of the game before you can customize the final appearance." : $"{_face.Name} is ready. Customize the final appearance, or give the model to somebody in a campaign."
            : _photos.Count == 0 ? $"Add 5 to 8 sharp photos of {_face.Name}. Photo guide shows which ones work." : NeedsDownload ? "The photos are in. Building needs the downloads first." : Queued ? $"{_face.Name} is in the queue, {Builder.PlaceOf(_face)} of {Builder.Total}. " + (!Places.Live ? "You can add more models, or leave the computer alone. When all are done, 1 restart shows them." : Builder.NoPlace(_face) ? "It is built like the others, but there is no empty place left for it, so it shows after 1 restart." : "You can add more models, or leave the computer alone until all are done.") : Building || Builder.Queue.Count > 0 ? $"The photos are in. Press {CloneText}, and {_face.Name} joins the queue." : $"The photos are in. Press {CloneText}.";
        [DataSourceProperty] public string NextButton => NoDownloads && _tab == 0 ? "" : NoDownloads && _head == null ? "Go to Downloads" : _tab == 0 || _tab == 3 ? "Next: Photos to 3D" : _face == null ? "" : Building && LiveHere ? _waiting.Count > 0 ? RestartButton : "" : _head != null ? _head.InGame ? "Customize final appearance" : RestartButton : NeedsDownload ? "Go to Downloads" : "";
        [DataSourceProperty] public bool HasNext => NextButton != "";
        public void ExecuteNextStep() { var b = NextButton; if (b == RestartButton) { RestartOrWait(); return; } switch (b) { case "": return; case "Customize final appearance": ExecuteSee(); return; case "Go to Downloads": Tab(0); return; default: Tab(1); return; } }

        // ---- left: the people
        private bool? Who => _tab == 1 ? _female : (bool?)null; [DataSourceProperty] public string Accent => Tint.Accent(Who); [DataSourceProperty] public string Light => Tint.Light(Who); [DataSourceProperty] public string Deep => Tint.Deep(Who);
        [DataSourceProperty] public MBBindingList<RowVM> Faces { get; } = new MBBindingList<RowVM>(); [DataSourceProperty] public bool IsWomen => _female; [DataSourceProperty] public bool IsMen => !_female; [DataSourceProperty] public string FacesPath => Paths.Faces; [DataSourceProperty] public bool NoFaces => Faces.Count == 0;
        // the banner on the Faces page while something is still to be downloaded
        private bool Fetching => Setup.Running && Missing.Any(x => x.Download > 0);
        [DataSourceProperty] public bool NeedsDownload => Missing.Any(x => x.Download > 0);
        [DataSourceProperty] public bool ShowFirst => IsPhotos && NeedsDownload; [DataSourceProperty] public string FirstTitle => Fetching ? "The download is running" : Setup.Error != "" ? "The download stopped" : "First, FaceLab needs its downloads";
        [DataSourceProperty] public string FirstText => Fetching ? "You can already add models and photos. Building works as soon as the download is done." : Setup.Error != "" ? "Open the download page to see why, and to go on." : $"{Paths.Mb(Missing.Sum(x => x.Download))}, needed only once. Without them no model can be built.";
        [DataSourceProperty] public string FirstButton => Fetching ? "See the download" : "Go to the download";
        [DataSourceProperty] public string NoFacesText => _female ? "No women yet. Press New model." : "No men yet. Press New model.";
        private void Sex(bool f) { if (_female == f) return; _female = f; _face = _all.FirstOrDefault(x => x.Female == f); _said = ""; _photo = 0; Load(); Outputs(LiveHere || _head != null); }
        public void ExecuteWomen() => Sex(true); public void ExecuteMen() => Sex(false); public void ExecuteOpenFaces() { Directory.CreateDirectory(Paths.Faces); Paths.Show(Paths.Faces); }
        public void ExecuteNew() { var f = _female; InformationManager.ShowTextInquiry(new TextInquiryData(f ? "New woman" : "New man", "Who is it?", true, true, "Add", "Cancel", s => New(s, f), null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""))); }
        internal void New(string s, bool female) { if (Face.NameProblem(s) != null) return; try { _face = Face.Create(s, female); _female = female; _photo = 0; _said = "Now add 5 to 8 sharp photos."; Load(); Outputs(false); if (!Paths.GuideSeen) ExecuteGuide(); } catch (Exception e) { Say(e.Message); } }
        internal bool Select(string name) { var f = _all.FirstOrDefault(x => x.Name == name); if (f == null) return false; _female = f.Female; Go(f); return true; }
        private void Go(Face f) { _face = f; _photo = 0; _said = Builder.Failed.TryGetValue(f.Folder, out var e) && f.Head() == null ? e : ""; _follow = true; Load(); Outputs(LiveHere || _head != null); }

        // ---- middle: the pictures
        [DataSourceProperty] public bool HasFace => _face != null; [DataSourceProperty] public bool NoFace => _face == null; [DataSourceProperty] public string FaceName => _face?.Name ?? ""; [DataSourceProperty] public bool IsInputs => !_outputs; [DataSourceProperty] public bool IsOutputs => _outputs;
        public void ExecuteInputs() => Outputs(false); public void ExecuteOutputs() => Outputs(true);
        [DataSourceProperty] public string InputsText => $"Inputs ({_photos.Count})"; [DataSourceProperty] public string OutputsText => _shots.Count > 0 && _outputs ? $"Outputs ({_shots.Count})" : "Outputs";
        private string Raw => _outputs ? (_shots.Count == 0 || _stageOnly >= 0 ? "" : _shots[_shot].File) : _photos.Count == 0 ? "" : Thumbs.Of(_photos[_photo]);
        // the live character needs the game's characters and clothes, which the main menu doesn't have: they are loaded when it is asked for
        private bool AtLive => _outputs && !_guide && _stageOnly < 0 && _shot < _shots.Count && _shots[_shot].Live; [DataSourceProperty] public bool ShowLoad => AtLive && !FaceScreen.Loaded; [DataSourceProperty] public bool ShowCharacter => AtLive && Who3D != ""; private string _of, _described = "";
        [DataSourceProperty] public string Who3D { get { if (!AtLive || !FaceScreen.Loaded) return _described; if (_of != Head.Folder) { _of = Head.Folder; Models.Load(); _described = FaceScreen.Describe(Models.Find(_face.Folder)); } return _described; } }
        public void ExecuteLive() { if (!ShowLoad) return; HomeScreen.OpenTab = "1"; FaceScreen.LoadLive(); }
        [DataSourceProperty] public string Picture => Raw == "?" ? "" : Raw; [DataSourceProperty] public bool HasPicture => Picture != "";
        [DataSourceProperty] public string Empty => HasPicture || _face == null || ShowLoad || ShowCharacter ? "" : _outputs ? AtLive ? "This character can't be shown here. Try Customize final appearance." : _stageOnly >= 0 ? (string)St?["small"] == "not yet" ? "The picture comes when you press Save in Customize final appearance." : "This step has no picture." : Building && LiveHere ? "The first picture comes in a few seconds." : _head == null ? "Nothing is built yet." : "This model has no step pictures." : _photos.Count == 0 ? "Add photos of " + _face.Name + ".\n\n" + Tips : Raw == "?" ? "This picture can't be shown." : "Loading the picture...";
        [DataSourceProperty] public string Caption => _outputs ? (_shots.Count == 0 || _stageOnly >= 0 ? "" : $"{_shot + 1} of {_shots.Count}:  {_shots[_shot].Caption}") : _photos.Count == 0 ? "" : $"{_photo + 1} of {_photos.Count}:  {Path.GetFileName(_photos[_photo])}";
        private bool IsCover => _face != null && _photo < _photos.Count && _face.Cover(_photos) == _photos[_photo]; [DataSourceProperty] public bool HasCover => !_outputs && _photos.Count > 0; [DataSourceProperty] public bool CanCover => HasCover && !IsCover; [DataSourceProperty] public string CoverText => IsCover ? "This photo is in the list" : "Show this photo in the list";
        public void ExecuteCover() { if (!CanCover) return; _face.SetCover(_photos[_photo]); FillFaces(); Refresh(); }
        [DataSourceProperty] public bool CanTurn => (_outputs ? _shots.Count : _photos.Count) > 1;
        private void Turn(int d) { if (_outputs) { if (_shots.Count == 0) return; _stageOnly = -1; _shot = (_shot + d + _shots.Count) % _shots.Count; _follow = ShowLive && _shot == _shots.Count - 1; FillStages(); } else if (_photos.Count > 0) _photo = (_photo + d + _photos.Count) % _photos.Count; Refresh(); }
        public void ExecutePrevious() => Turn(-1); public void ExecuteNext() => Turn(1);

        // ---- the steps
        [DataSourceProperty] public MBBindingList<RowVM> Stages { get; } = new MBBindingList<RowVM>(); private JToken St => StageShown >= 0 && StageShown < _stages.Count ? _stages[StageShown] : null; [DataSourceProperty] public bool HasStage => _outputs && St != null;
        [DataSourceProperty] public string StageTitle => St == null ? "" : $"Step {StageShown + 1}: {St["title"]}"; [DataSourceProperty] public string StageWhat => ((string)St?["what"] ?? "").Replace(" Restart the game to see it in 3D with hair, or to give it to a character.", CanSee && !ShowLive ? " Customize final appearance shows it in 3D with hair." : " After a restart you can see it in 3D with hair."); [DataSourceProperty] public string StageTech => (string)St?["tech"] ?? "";
        [DataSourceProperty] public string StageValues => St?["values"] is JArray v && v.Count > 0 ? string.Join("\n", v.Select(x => (string)x)) : "";
        [DataSourceProperty] public bool HasValues => StageValues != "";

        // ---- right: building
        private const string Tips = "5 to 8 real, sharp photos work best:\nfrom the front, turned halfway to both sides, and from both sides.\nPhoto guide shows examples.\n\nDifferent light, without hard shadows.\nHair off the forehead and the brows, or falling differently in each photo.\nA calm face, mouth closed, eyes open.\nSharp and big enough, but not a close selfie.\nNo glasses, hats, hands, heavy make-up or filters.\nNobody else in the picture, all from about the same age.\n\n1 bad photo can hurt more than 1 extra photo helps.";
        private bool _guide; private string _prompted = ""; internal bool GuideOpen => IsGuide; [DataSourceProperty] public bool IsGuide => _guide && _tab == 1; [DataSourceProperty] public string PromptSaid => _prompted;
        [DataSourceProperty] public string PromptText => _prompt < _guided.Prompts.Count ? _guided.Prompts[_prompt].Value : ""; [DataSourceProperty] public string PromptName => _prompt < _guided.Prompts.Count ? _guided.Prompts[_prompt].Key : ""; [DataSourceProperty] public bool HasPrompts => _guided.Prompts.Count > 1;
        private readonly Guide _guided = Guide.Read(); private int _prompt; [DataSourceProperty] public MBBindingList<ShotVM> GuideGood => _guided.Good; [DataSourceProperty] public MBBindingList<ShotVM> GuideBad => _guided.Bad;
        private void TurnPrompt(int d) { var n = _guided.Prompts.Count; if (n == 0) return; _prompt = (_prompt + d + n) % n; _prompted = ""; Refresh(); } public void ExecutePromptBack() => TurnPrompt(-1); public void ExecutePromptNext() => TurnPrompt(1);
        public void ExecuteGuide() { if (IsWorking) return; CloseSheet(); _guide = true; _prompted = ""; Refresh(); } public void ExecuteGuideClose() { _guide = false; Paths.GuideSeen = true; Refresh(); }
        public void ExecuteCopyPrompt() { try { Input.SetClipboardText(PromptText.Replace("\n", "\r\n")); _prompted = "Copied. Paste it into the chat with Ctrl + V."; } catch (Exception e) { _prompted = "Not copied: " + e.Message; } Refresh(); }
        private Method M => _methods.Count == 0 ? null : _methods[Math.Min(_method, _methods.Count - 1)]; [DataSourceProperty] public string MethodName => M == null ? "No method found" : M.Name + (M.Mine ? " (yours)" : M.Trial ? " (new, to try)" : ""); [DataSourceProperty] public string MethodText => M == null ? "" : M.Text("description"); [DataSourceProperty] public string MethodFacts => M == null ? "" : !CanSwitchMethod ? $"Takes {M.Text("time")}." : (M.Text("short") == "" ? "" : M.Text("short") + " ") + $"By {M.Text("author")}. Takes {M.Text("time")}. Photos: {M.Text("photos")}.";
        [DataSourceProperty] public bool OneMethod => !CanSwitchMethod; [DataSourceProperty] public string MethodTitle => "Method " + MethodName; [DataSourceProperty] public string MethodMissing => M == null || M.MissingFile == "" ? "" : $"Method {M.Name} can't build yet: its network file is missing. It belongs here: {M.MissingFile}"; [DataSourceProperty] public bool IsMethodMissing => MethodMissing != ""; [DataSourceProperty] public bool CanSwitchMethod => _methods.Count > 1;
        public void ExecuteMethodBack() { _method = (_method + _methods.Count - 1) % _methods.Count; _chosen = M?.Folder; Refresh(); } private static string _chosen; public void ExecuteMethodNext() { _method = (_method + 1) % _methods.Count; _chosen = M?.Folder; Refresh(); }
        public void ExecuteAdd() { var f = _face; if (f != null) Pick.Photos(x => Added(x, f)); }
        internal void Added(string[] x, Face f) { var bad = Pick.Copy(x, f); if (f.Folder == _face?.Folder) { Load(); _photo = Math.Max(0, _photos.Count - 1); Outputs(false); } Say(bad.Count > 0 ? "Could not be read as a picture: " + string.Join(", ", bad) : $"{x.Length} photo{(x.Length == 1 ? "" : "s")} added."); }
        public void ExecuteRemovePhoto() { if (!CanRemovePhoto) return; var p = _photos[_photo]; var e = Manage.ToBin(p, _face.Inputs); Load(); Say(e ?? Path.GetFileName(p) + " is in the Recycle Bin."); }
        [DataSourceProperty] public bool CanRemovePhoto => !_outputs && _head == null && _photos.Count > 0;
        [DataSourceProperty] public bool CanBuild => _face != null && _head == null && !(Building && LiveHere) && (Queued || !Setup.Running && _photos.Count > 0 && M != null); private bool Queued => _face != null && Builder.PlaceOf(_face) > 0; [DataSourceProperty] public string BuildText => Queued ? "Take out of the queue" : Setup.Running && !Building ? "Waiting for the download" : CloneText; private string CloneText => _face == null ? "Clone this person" : _face.Female ? "Clone her" : "Clone him";
        [DataSourceProperty] public bool IsBuilding => Building; [DataSourceProperty] public bool NotBuilding => !(Building && LiveHere); [DataSourceProperty] public bool CanEdit => _face != null && _head == null && !(Building && LiveHere);
        public void ExecuteBuild()
        {
            if (!CanBuild) return; if (Queued) { Builder.Remove(_face); FillFaces(); Refresh(); return; } var miss = Setup.Missing(M); if (miss.Count == 1 && miss[0].Kind == "prepared") { Say("The game was updated, so its heads are measured again first. This takes about 1 minute, then press " + CloneText + " again."); Setup.Start(miss); return; }
            if (miss.Count > 0) { InformationManager.ShowInquiry(new InquiryData("Something is still missing", $"The method \"{M.Name}\" needs {miss.Count} more thing{(miss.Count == 1 ? "" : "s")}: {string.Join(", ", miss.Select(x => x.Title))}.", true, true, "Show me", "Cancel", ExecuteStore, null)); return; }
            if (IsMethodMissing) { InformationManager.ShowInquiry(new InquiryData("A file is missing", MethodMissing, true, false, "OK", "", null, null)); return; }
            var first = !Building && Builder.Queue.Count == 0; Builder.Add(_face, M); _follow = true; _live = true; _said = ""; if (first) Outputs(true); FillFaces(); Refresh();
        }
        // the photos on the screen are looked at by themselves. What is wrong with one is written at that photo, and it never stops anything
        private PhotoCheck.Result _look;
        private void LookAtPhotos() { _look = PhotoCheck.Of(_face); if (_look != null || PhotoCheck.Running || _face == null || _outputs || _photos.Count == 0 || !IsPhotos || IsGuide || IsSheet || NeedsDownload || Setup.Running) return; try { PhotoCheck.Start(_face); } catch (Exception e) { Setup.Log("photo check: " + e.Message); } }
        [DataSourceProperty] public string PhotoWarning => !_outputs && _look != null && _photo < _photos.Count && _look.By.TryGetValue(Path.GetFileName(_photos[_photo]), out var w) ? "WARNING: " + w : ""; [DataSourceProperty] public bool HasPhotoWarning => PhotoWarning != "";
        [DataSourceProperty] public string PhotoNotes { get { if (_face == null || _photos.Count == 0) return ""; if (_look == null) return PhotoCheck.Running && PhotoCheck.For.Folder == _face.Folder ? "Looking at the photos..." : ""; var n = _photos.Count(x => _look.By.ContainsKey(Path.GetFileName(x))); return ((n == 0 ? "" : $"{n} of {_photos.Count} photo{(_photos.Count == 1 ? "" : "s")} with a warning, written on the photo under Inputs. You can clone anyway. ") + _look.All).Trim(); } } [DataSourceProperty] public bool HasPhotoNotes => PhotoNotes != "";
        public void ExecuteStop() { Builder.Stop(); }
        private double Since(string k) => Builder.Status?[k] == null ? 0 : Math.Max(0, (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - (double)Builder.Status[k]); private int Step => (int?)Builder.Status?["step"] ?? 0; private int Steps => Math.Max(1, (int?)Builder.Status?["steps"] ?? 1);
        private string NowName => Builder.For.Name + (Builder.Total > 1 ? $", {Builder.Number} of {Builder.Total}" : ""); [DataSourceProperty] public string NowTitle => !Building ? "" : Step == 0 ? $"{NowName}: starting" : $"{NowName}: step {Step} of {Steps}, {(Builder.Status["stages"] as JArray)?.LastOrDefault()?["title"]}"; [DataSourceProperty] public string NowTime => !Building || Step == 0 ? "" : $"{(int)Since("stage_started")} s on this step, {(int)Since("started")} s in all"; [DataSourceProperty] public string NowProgress => !Building ? "" : (string)Builder.Status?["progress"] ?? "";
        [DataSourceProperty] public float NowBar => !Building ? 0 : 500f * Math.Max(0, Step - 1) / Steps + 8;

        // ---- right: the finished model
        [DataSourceProperty] public bool HasHead => Head != null && !(Building && LiveHere); [DataSourceProperty] public bool CanSee => HasHead && Head.InGame;
        [DataSourceProperty] public string HeadText => Head == null ? "" : (Head.Info["shared"] == null ? "" : Head.Text("by") == "" ? "A shared model. " : $"Shared by {Head.Text("by")}. ") + $"Made with {Method.Say(Head.Text("method"))} from {Head.Text("photos")} photo{(Head.Text("photos") == "1" ? "" : "s")} in {Head.Text("seconds")} s, {Head.Text("built")}.";
        [DataSourceProperty] public string Notes => _outputs || Head == null || !(Head.Info["notes"] is JArray n) || n.Count == 0 ? "" : "About these photos:\n" + string.Join("\n", n.Select(x => "- " + (string)x));
        public void ExecuteSee() { if (!CanSee) return; Models.Load(); var m = Models.Find(_face.Folder); if (m != null) FaceScreen.Show(m); }
        public void ExecuteAgain() { var f = _face; if (f == null) return; InformationManager.ShowTextInquiry(new TextInquiryData("Try again as a new model", $"The photos of {f.Name} are copied. Then you can add or remove some and build. {f.Name} stays as it is.", true, true, "Make the new model", "Cancel", s => Again(f, s), null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""), "", f.NextName())); }
        internal void Again(Face f, string s) { if (Face.NameProblem(s) != null) return; try { _face = f.Again(s); _photo = 0; _tab = 1; Load(); Outputs(false); Say("The photos are copied. Change them as you like, then press " + CloneText + "."); } catch (Exception e) { Say(e.Message); } }
        public void ExecuteRename() { var f = _face; if (f == null) return; InformationManager.ShowTextInquiry(new TextInquiryData("Rename", "New name for " + f.Name + ":", true, true, "Rename", "Cancel", s => Rename(f, s), null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""), "", f.Name)); }
        internal void Rename(Face f, string s)
        {
            if (Face.NameProblem(s) != null) return; try
            {
                var old = f.Folder; f.Rename(s, !(Building && Builder.For.Folder == old)); foreach (var q in Builder.Queue.Where(x => x.Face.Folder == old)) q.Face = f; if (Building && Builder.For.Folder == old) Builder.For = f; if (Builder.Failed.TryGetValue(old, out var e)) { Builder.Failed.Remove(old); Builder.Failed[f.Folder] = e; }
                _face = f; Models.Load(); Load(); Say("Renamed.");
            }
            catch (Exception e) { Say("Not renamed: " + e.Message); }
        }
        public void ExecuteDelete() { var f = _face; if (f == null || Building && LiveHere) return; InformationManager.ShowInquiry(new InquiryData("Delete " + f.Name + "?", $"The model and its {f.Photos().Count} photos go to the Windows Recycle Bin. Characters in a campaign who wear it get their own look back.", true, true, "Delete", "Cancel", () => Delete(f), null)); }
        internal void Delete(Face f) { Builder.Remove(f); var e = Manage.ToBin(f.Folder, Paths.Faces); Installer.Sync(); Models.Load(); Load(); Outputs(_head != null); Say(e ?? f.Name + " is in the Recycle Bin."); }

        [DataSourceProperty] public bool IsPhotosFace => IsPhotos && HasFace && !IsGuide && !IsSheet; [DataSourceProperty] public bool ShowNobody => IsModels && NoFace && !IsGuide && !IsSheet;
        [DataSourceProperty] public string TouchState => !CanSee ? "" : File.Exists(Path.Combine(_head.Folder, "look.xml")) ? "Your final appearance is saved in this model." : "This model still looks the way it came out of the photos.";
        public void ExecuteOpenFace() { if (_face != null) Paths.Show(_face.Folder); } public void ExecuteOpenMethods() => Paths.Show(M?.Folder ?? Paths.Module);
        [DataSourceProperty] public string Said => _said;

        // ---- downloads and storage
        [DataSourceProperty] public MBBindingList<StoreVM> Store { get; } = new MBBindingList<StoreVM>();
        // the empty places. What they cost was measured, see Places.Cost
        [DataSourceProperty] public bool HasPlaces => Places.Live; [DataSourceProperty] public bool NoPlaces => !Places.Live; private int Rooms => Places.Each; private void Room(int d) { var c = Places.Choices; var i = Array.FindLastIndex(c, x => x <= Rooms); Paths.Places = c[Math.Max(0, Math.Min(c.Length - 1, i + d))]; Places.TopUp(); Refresh(); }
        public void ExecuteFewerPlaces() => Room(-1); public void ExecuteMorePlaces() => Room(1); [DataSourceProperty] public bool HasFewer => Rooms > 0; [DataSourceProperty] public bool HasMore => Rooms < Places.Choices[Places.Choices.Length - 1];
        [DataSourceProperty] public string PlacesNumber => Rooms == 0 ? "None" : $"{Rooms} women, {Rooms} men"; [DataSourceProperty] public string PlacesCost => Places.Cost(Rooms) + $" A change counts from the next start of the game. Still empty in this one: {Places.Left(true)} for women, {Places.Left(false)} for men.";
        private void FillStore()
        {
            Store.Clear(); foreach (var c in Setup.All()) Store.Add(new StoreVM(this, c, c.Title, c.What + (c.Licence == "" ? "" : " Licence: " + c.Licence + "."), c.FullPath));
            Store.Add(new StoreVM(this, null, "Your models", "Photos and finished heads of everybody. Single models are deleted in Photos to 3D.", Paths.Faces)); Store.Add(new StoreVM(this, null, "Copies inside the game", "The game can only read heads from its own folder. They follow your models by themselves.", Installer.Packs)); Store.Add(new StoreVM(this, null, "Work for your graphics card", "What the driver has translated for your card. It makes building faster after the first few models, and comes back by itself.", Paths.CardCache)); Store.Add(new StoreVM(this, null, "Logs", "What the last builds and downloads said. Useful when you report a problem.", Paths.Logs)); StoreStates(); Measure();
        }
        private void Measure() { if (_sizing) return; _sizing = true; var p = Store.Select(x => x.Folder).Where(x => !Setup.Running || x != Paths.PythonDir).ToList(); System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { _sizes = p.Distinct().ToDictionary(x => x, Paths.Size); } finally { _sizing = false; } }); }
        private void StoreStates()
        {
            foreach (var s in Store) { var has = _sizes.TryGetValue(s.Folder, out var n); s.Size = !has ? "..." : n > 0 ? Paths.Mb(n) : "0 MB"; var r = s.C?.Ready ?? false; s.State = s.C == null ? "" : r ? "Ready" : Setup.Now == s.C.Id ? "Working..." : s.C.Kind == "prepared" ? "Made after the downloads" : "Missing, " + Paths.Mb(s.C.Download); s.CanRemove = !Setup.Running && !Building && (s.C == null ? (s.Folder == Paths.Logs || s.Folder == Paths.CardCache) && n > 0 : r || n > 0); }
        }
        internal void AskRemove(StoreVM s) { InformationManager.ShowInquiry(new InquiryData("Remove " + s.Title + "?", $"{s.Folder}\n\nThis frees {s.Size}. " + (s.C == null ? s.Folder == Paths.CardCache ? "The next few models then take a little longer." : "The logs are gone then." : "Your models stay and keep working. To build new ones, it has to be downloaded or made again."), true, true, "Remove", "Cancel", () => Remove(s), null)); }
        internal void Remove(StoreVM s) { string e = null; if (s.C != null) e = Setup.Remove(s.C); else try { Builder.StopHelper(); if (s.Folder == Paths.CardCache) Directory.Delete(s.Folder, true); else foreach (var f in Directory.GetFiles(Paths.Logs, "*.log")) File.Delete(f); } catch (Exception x) { e = x.Message; } _storeSaid = e ?? s.Title + ": removed."; FillStore(); Refresh(); }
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
        /// <param name="person">the model FaceLab shows after the start</param>
        internal static void Now(string person = null)
        {
            try
            {
                var p = System.Diagnostics.Process.GetCurrentProcess(); var c = Environment.CommandLine; var a = c.StartsWith("\"") ? c.Substring(c.IndexOf('"', 1) + 1).Trim() : c.Contains(" ") ? c.Substring(c.IndexOf(' ') + 1).Trim() : ""; var file = p.MainModule.FileName;
                if (!a.Contains("_MODULES_"))      // started from the launcher, which runs the game inside itself: start the game directly, with the same mods, or the launcher would open again
                {
                    var on = System.Text.RegularExpressions.Regex.Match(TaleWorlds.Engine.Utilities.GetFullCommandLineString() ?? "", @"_MODULES_\*\S*\*_MODULES_").Value; if (on == "") on = "_MODULES_*" + string.Join("*", TaleWorlds.Engine.Utilities.GetModulesNames().Where(x => x != "")) + "*_MODULES_";
                    var game = Path.Combine(Path.GetDirectoryName(file), "Bannerlord.exe"); if (File.Exists(game)) { file = game; a = "/singleplayer " + on; }
                }
                Setup.Log("restart: " + Path.GetFileName(file) + " " + a); var q = "'"; string Q(string s) => q + s.Replace("'", "''") + q; var exe = file;
                var i = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -WindowStyle Hidden -Command \"Wait-Process -Id {p.Id} -Timeout 120 -ErrorAction SilentlyContinue; Start-Sleep 2; Start-Process -FilePath {Q(exe)} {(a == "" ? "" : "-ArgumentList " + Q(a).Replace("\"", "\\\""))} -WorkingDirectory {Q(Path.GetDirectoryName(exe))}\"") { UseShellExecute = false, CreateNoWindow = true };
                i.EnvironmentVariables["FACELAB_OPEN"] = "1"; if (person != null) i.EnvironmentVariables["FACELAB_PERSON"] = person; System.Diagnostics.Process.Start(i); TaleWorlds.Engine.Utilities.QuitGame();
            }
            catch (Exception e) { InformationManager.DisplayMessage(new InformationMessage("Please restart the game by hand. " + e.Message)); }
        }
    }
}
