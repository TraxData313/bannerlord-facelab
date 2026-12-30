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
        internal static string Person, Say; internal HomeVM Vm { get; private set; } private GauntletLayer _layer;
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
        internal static RowVM Of(Face f, string small, bool on, Action act) { var p = f.Photos(); var h = f.Head(); return new RowVM(f.NameAge, small, on, act, f.Female, f.MadeWith(h, p.Count), f.MadeText, f.Cover(p), h == null ? "" : Sharing.PictureOf(h) ?? ""); }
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

    public partial class HomeVM : ViewModel
    {
        private class Shot { public string File, Caption, How; public JToken Stage; public bool Live; }
        private Face _face; private bool _female = true, _follow = true; private List<Face> _all; private Head _head; private string _trouble = "", _astray = ""; private int _photo; private List<string> _photos = new List<string>();
        // the 3 things to click for a model: its photos, the pictures the method made on the way, the finished character
        private const int In = 0, Making = 1, Out = 2; private int _page; private readonly List<Shot>[] _lists = { new List<Shot>(), new List<Shot>(), new List<Shot>() }; private readonly int[] _at = new int[3]; private string _of3 = "";
        private List<Shot> Shots => _lists[_page]; private Shot Now => _page != In && _at[_page] < Shots.Count ? Shots[_at[_page]] : null; private bool Inputs => _page == In;
        private List<Method> _methods; private int _method; private string _said = ""; private float _slow, _fast; private int _seen = -1, _thumbs; private string _folderState = ""; private long _gpu;
        private static readonly string[] Every = typeof(HomeVM).GetProperties().Where(x => x.DeclaringType == typeof(HomeVM) && !typeof(IMBBindingList).IsAssignableFrom(x.PropertyType)).Select(x => x.Name).ToArray();
        private readonly Dictionary<string, object> _shown = new Dictionary<string, object>();

        internal HomeVM()
        {
            _methods = Method.All(); _method = _chosen != null && _methods.Any(x => x.Folder == _chosen) ? _methods.FindIndex(x => x.Folder == _chosen) : Method.Preselected(_methods); _all = Face.All(); try { _gpu = TaleWorlds.Engine.Utilities.GetGPUMemoryMB(); } catch (Exception) { }
            var f = HomeScreen.Person ?? (Builder.Running ? Builder.For?.Folder : null); _face = _all.FirstOrDefault(x => x.Folder == f) ?? _all.FirstOrDefault(); if (_face != null) _female = _face.Female; Load(); _said = HomeScreen.Say ?? Installer.Problem ?? ""; HomeScreen.Say = null;
            Open(Best()); Refresh();
        }
        // only what really changed is sent to the screen
        private void Refresh() { foreach (var n in Every) { var v = GetType().GetProperty(n).GetValue(this); if (_shown.TryGetValue(n, out var o) && Equals(o, v)) continue; _shown[n] = v; OnPropertyChanged(n); } }
        private void Say(string s) { _said = s ?? ""; Refresh(); }

        internal void Tick(float dt)
        {
            Pick.Tick(); var later = _later; if (later != null) { _later = null; later(); } if (PhotoCheck.Tick()) { LookAtPhotos(); Refresh(); } Work.Tick(); var news = Builder.Tick(); var ended = news && !Builder.Running;
            if (news && Builder.For?.Folder == _face?.Folder) { if (!Builder.Running) BuildEnded(); else LoadShots(); }
            else if (news && !Builder.Running) { _all = Face.All(); FillFaces(); }
            if (ended && (string)Builder.Status["state"] != "done" && Builder.Total == 1) _armed = false; if (_armed && !Busy && !Pick.Open && !InformationManager.IsAnyInquiryActive()) { _armed = false; if (Setup.Error == "" && _waiting.Count > 0) { Restart.Now(_face?.Folder); return; } }
            if ((_fast -= dt) <= 0) { _fast = .25f; if (_thumbs != Thumbs.Count) _thumbs = Thumbs.Count; var c = Setup.Count * 1000 + Builder.Count; if (c != _seen) { _seen = c; FillFaces(); } Refresh(); }
            if ((_slow -= dt) <= 0) { _slow = 1.5f; if (!Setup.Running) _missing = null; var s = State(); if (s != _folderState) { if (s == _coming) { _folderState = s; ByHand(); } else _coming = s; } else _coming = null; if (CanTakePictures) { FaceScreen.TakePictures(); return; } LookAtPhotos(); if (_method == _was && !IsMethodMissing) Builder.Prepare(M); _was = _method; }      // what is put into the folders with the Windows Explorer shows up by itself, as soon as nothing changes there any more
        }
        /// <summary>A finished model gets its pictures from the game by itself, as soon as the player leaves the mouse and the keys alone for a moment.</summary>
        private bool CanTakePictures => AutoPictures && !IsGuide && !IsSheet && !IsWorking && !_armed && !Pick.Open && !InformationManager.IsAnyInquiryActive() && FaceScreen.PictureNext() != null && Idle.Seconds > 4 && !Idle.Minimised;
        internal static bool AutoPictures = true; private int _was = -1;
        private string State() { try { return Heads() + "|" + string.Join("|", Face.Astray()) + "|" + (_face == null ? "" : string.Join("|", _face.Photos())); } catch (Exception) { return ""; } }

        private static string Heads() => string.Join("|", Face.All().Select(x => { var h = Directory.Exists(x.Versions) ? string.Join(",", Directory.GetFiles(x.Versions, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".tpac") || f.EndsWith("race.xml") || f.EndsWith("monsters.xml") || f.EndsWith("version.json")).Select(f => new FileInfo(f)).Select(f => f.Length + " " + f.LastWriteTimeUtc.Ticks)) : ""; return x.Folder + " " + h; })); private string _coming, _heads;
        /// <summary>Somebody changed the folders by hand: a character came, went, or got other photos.</summary>
        private void ByHand()
        {
            var had = new HashSet<string>(_all.Select(x => x.Folder)); var h = Heads(); if (h != _heads && !Building) { _heads = h; Installer.Sync(); Models.Load(); } Load(); var came = _all.Where(x => !had.Contains(x.Folder)).ToList(); if (came.Count > 0 && !Building) { var bad = came.Select(x => x.Trouble()).FirstOrDefault(x => x != ""); Say(bad ?? (came.Count == 1 ? $"{came[0].Name} was added from the folder." : $"{came.Count} characters were added from the folder.")); } Refresh();
        }

        private void Load()
        {
            _all = Face.All(); if (_face != null) { var same = _all.FirstOrDefault(x => x.Folder == _face.Folder); if (same == null) _photo = 0; _face = same ?? _all.FirstOrDefault(x => x.Female == _female); } HomeScreen.Person = _face?.Folder; FillFaces();
            _photos = _face?.Photos() ?? new List<string>(); _photo = Math.Max(0, Math.Min(_photo, _photos.Count - 1)); _head = _face?.Head(); _trouble = _face == null || Building && Builder.For.Folder == _face.Folder ? "" : _face.Trouble(); if (_head != null && _head.Trouble != "") _head = null; _astray = string.Join(", ", Face.Astray()); if (_heads == null) _heads = Heads(); _look = PhotoCheck.Of(_face); LoadShots(); if (_folderState == "") _folderState = State();
        }
        private void FillFaces()
        {
            _waiting = _all.Where(x => x.Head() is Head h && !h.InGame && h.Trouble == "").ToList(); Faces.Clear(); foreach (var f in _all.Where(x => x.Female == _female)) { var h = f.Head(); Faces.Add(RowVM.Of(f, Building && Builder.For.Folder == f.Folder ? "building now" + (Builder.Total > 1 ? $", {Builder.Number} of {Builder.Total}" : "") : Builder.PlaceOf(f) is var q && q > 0 ? $"queue {q} of {Builder.Total}" : h == null && Builder.Failed.ContainsKey(f.Folder) ? "didn't work" : f.Trouble() != "" ? "can't be read" : h != null ? (Examples.Is(h) ? "example, " : h.Info["shared"] != null ? "shared, " : "") + (h.InGame ? "ready" : h.Info["shared"] != null ? "needs restart" : "needs a restart") : "", f.Folder == _face?.Folder, () => Go(f))); }
        }
        private Head Head => _head; private bool Building => Builder.Running; private bool LiveHere => Builder.For != null && Builder.For.Folder == _face?.Folder && Builder.Status != null && (Builder.Running || (string)Builder.Status["state"] != "done"); private bool ShowLive => LiveHere && (Builder.Running || _head == null || _live); private bool _live;

        private void LoadShots()
        {
            List<Shot> make = _lists[Making], done = _lists[Out]; make.Clear(); done.Clear(); var stages = new JArray(); string root = null;
            try
            {
                if (ShowLive) { stages = Builder.Status["stages"] as JArray ?? stages; root = (string)Builder.Status["folder"]; }
                else if (_head != null) { root = _head.Folder; var f = Path.Combine(root, "stages.json"); if (File.Exists(f)) stages = JArray.Parse(File.ReadAllText(f)); }
                foreach (var s in stages) foreach (var p in s["pictures"] as JArray ?? new JArray()) { var f = Path.GetFullPath(Path.Combine(root, (string)p["file"])); if (Paths.Inside(f, root)) make.Add(new Shot { File = f, Caption = (string)p["caption"], How = (string)p["how"], Stage = s }); }
            }
            catch (Exception) { }
            if (_head != null && !ShowLive) { for (var i = 0; i < Snap.Files.Length; i++) { var f = Path.Combine(_head.Folder, Snap.Files[i]); if (File.Exists(f)) done.Add(new Shot { File = f, Caption = i == 0 ? "From the front" : "Turned halfway" }); } if (_head.InGame) done.Add(new Shot { File = "", Caption = "Live in 3D", Live = true }); }
            var of = (ShowLive ? "live " : "") + _face?.Folder + "|" + _head?.Folder; if (of != _of3) { _of3 = of; _at[Making] = 0; _at[Out] = FaceScreen.Loaded ? Math.Max(0, done.FindIndex(x => x.Live)) : 0; } if (ShowLive && _follow) _at[Making] = make.Count - 1;
            for (var i = Making; i <= Out; i++) _at[i] = Math.Max(0, Math.Min(_at[i], _lists[i].Count - 1)); FillPages();
        }
        private int Best() => LiveHere ? Making : _head == null ? In : _lists[Out].Count > 0 ? Out : _lists[Making].Count > 0 ? Making : In;
        private void Open(int page)
        {
            _guide = false; CloseSheet(); _page = page; LoadShots(); if (page == Making && !ShowLive && _head != null && _lists[Out].Count == 0 && !_byHand) _at[Making] = Math.Max(0, _lists[Making].FindIndex(x => x.Stage == _lists[Making].Last().Stage)); _byHand = false; FillPages(); Refresh();      // nothing from the game yet: the finished head says the most
        }
        private bool _byHand; private void Click(int page) { _byHand = true; _follow = true; if (page == Making && !ShowLive) _at[Making] = 0; Open(page); }
        /// <summary>Inputs, Making of, Outputs. They are always there, whatever the model has.</summary>
        [DataSourceProperty] public MBBindingList<RowVM> Pages { get; } = new MBBindingList<RowVM>();
        private void FillPages()
        {
            string n(int c, string one) => c == 0 ? "" : c == 1 ? "1 " + one : $"{c} {one}s"; var snaps = _lists[Out].Count(x => !x.Live); var small = new[] { _photos.Count == 0 ? "no photos yet" : n(_photos.Count, "photo"), _lists[Making].Count == 0 ? "" : n(_lists[Making].Count, "picture"), string.Join(", ", new[] { n(snaps, "picture"), _lists[Out].Count > snaps ? "3D" : "" }.Where(x => x != "")) }; var names = new[] { "Inputs", "Making of", "Outputs" };
            for (var i = 0; i < 3; i++) { var k = i; if (Pages.Count <= i) Pages.Add(new RowVM(names[i], small[i], i == _page, () => Click(k), _female)); Pages[i].Small = small[i]; Pages[i].IsOn = i == _page; Pages[i].Accent = Tint.Accent(_female); }
        }
        private void BuildEnded()
        {
            var ok = (string)Builder.Status["state"] == "done"; _live = !ok; _follow = true; Load(); _said = ok ? Installer.Problem ?? $"{Builder.For.Name} is finished." : (string)Builder.Status["error"]; if (!Inputs) { _page = ok ? Best() : Making; Open(_page); } FillFaces();
        }

        // ---- the top, and the line at the bottom that says what comes next
        internal const string Repo = "https://github.com/TraxData313/bannerlord-facelab", Trax = "https://github.com/TraxData313";
        public void ExecuteCharacters() { foreach (var s in new[] { "female", "male" }) Directory.CreateDirectory(Path.Combine(Paths.Faces, s)); Paths.Show(Paths.Faces); }
        public void ExecuteModels() { Setup.Describe(); Paths.Show(Paths.Downloads); }
        private static volatile Action _later; private static volatile bool _counting;
        /// <summary>Asks twice, the downloads first and the models separately, and touches nothing before both answers.</summary>
        public void ExecuteRemoveAll()
        {
            if (Busy || PhotoCheck.Running) { Say("Not while " + (Busy ? BusyWith : "the photos are being looked at") + " is running."); return; } if (_counting) return; _counting = true; Say("Looking how much space everything takes...");
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                long store = 0, small = 0, mine = 0; try { store = Setup.Made().Sum(Paths.Size); small = Paths.Size(Thumbs.Dir); mine = Paths.Size(Paths.Faces); } catch (Exception) { }
                _later = () => { _counting = false; Say(""); AskRemove(store, small, mine); };
            });
        }
        private void AskRemove(long store, long small, long mine)
        {
            var n = Face.All().Count;
            InformationManager.ShowInquiry(new InquiryData("Remove everything?", $"Deleted for good:\n\nDownloads, {Paths.Mb(store)}, in {Paths.Downloads}\nSmall preview pictures, {Paths.Mb(small)}\n\nFinished models keep working without them. To build new ones, FaceLab downloads its parts again." + (n == 0 ? "" : "\n\nYour models are asked about next."), true, true, n == 0 ? "Remove" : "Go on", "Cancel", () =>
            {
                if (n == 0) { Remove(false); return; }
                _later = () => InformationManager.ShowInquiry(new InquiryData(n == 1 ? "Remove your model too?" : $"Remove your {n} models too?", $"{(n == 1 ? "It goes" : "They go")} to the Windows Recycle Bin, together with the copies of the photos in {(n == 1 ? "it" : "them")}, {Paths.Mb(mine)}. Characters in a campaign who wear {(n == 1 ? "it" : "one")} get their own look back.\n\nThe downloads are removed with both answers.", true, true, "Remove too", "Keep my models", () => Remove(true), () => Remove(false)));
            }, null));
        }
        internal void Remove(bool models)
        {
            if (Busy || PhotoCheck.Running) { Say("Nothing was removed, because FaceLab is busy. Try again in a moment."); return; } var wrong = "";
            if (models) { foreach (var f in Face.All()) { var e = Manage.ToBin(f.Folder, Paths.Faces); if (e != null) wrong = f.Name + ": " + e + " "; } Installer.Sync(); Models.Load(); Load(); Open(Best()); }
            if (!Setup.Wipe(e => _later = () => { _missing = null; Say(wrong + e + (wrong + e == "" ? (models ? "Everything is removed, and your models are in the Recycle Bin." : "The downloads are removed, and your models are still here.") + " To remove the mod itself, close the game and delete the folder Modules\\FaceLabClone." : "")); })) Say("Nothing was removed, because FaceLab is busy."); Refresh();
        }
        public void ExecuteHow() => Paths.Web(Repo + "/blob/main/docs/HOW_IT_WORKS.md"); public void ExecuteTrax() => Paths.Web(Trax);
        public void ExecuteClose() { if (!(ScreenManager.TopScreen is HomeScreen)) return; if (FaceScreen.Loaded) FaceScreen.End(); else ScreenManager.PopScreen(); }
        // a restart reads all finished models at once. While something is being built or downloaded it would stop that, so it can be left waiting for the end
        private List<Face> _waiting = new List<Face>(); private static bool _armed; private bool Busy => Building || Builder.Queue.Count > 0 || Setup.Running; private string BusyWith => Builder.Total > 1 && (Building || Builder.Queue.Count > 0) ? "the queue" : Building ? Builder.For.Name : Setup.Wiping ? "the removal" : "the download";
        private string RestartButton => !Busy ? "Restart the game now" : _armed ? "Don't restart by itself" : "Restart when " + BusyWith + " is finished";
        private void RestartOrWait() { if (!Busy) { Restart.Now(_face?.Folder); return; } _armed = !_armed; Refresh(); }
        [DataSourceProperty] public bool WaitsForRestart => HasHead && !Head.InGame; [DataSourceProperty] public string RestartText => !WaitsForRestart ? "" : $"{_face.Name} is finished, but the game reads new models only while it starts. " + (!Busy ? "Restart it, and FaceLab opens again right here. Then you can customize the final appearance." : _armed ? $"The game restarts by itself as soon as {BusyWith} is finished. Stay on this screen until then." : $"A restart now would stop {BusyWith}, so it has to wait for that. Press the button, and the game restarts by itself.") + (_waiting.Count > 1 ? $" 1 restart is enough for all {_waiting.Count} waiting models." : "");
        [DataSourceProperty] public string RestartLabel => RestartButton; public void ExecuteRestart() => RestartOrWait();
        [DataSourceProperty] public string NextText =>
            _face != null && _trouble != "" ? _trouble
            : NeedsDownload && _head == null && _photos.Count > 0 ? Fetching ? $"The photos are in. {CloneText} works as soon as the download is done." : "The photos are in. FaceLab needs its download first, see above."
            : Building && LiveHere ? _armed ? $"The game restarts by itself as soon as {_face.Name} is finished. Stay on this screen until then." : _waiting.Count > 0 ? $"{_face.Name} is being built. {(_waiting.Count == 1 ? _waiting[0].Name + " is" : _waiting.Count + " models are")} finished and can be opened after a restart." : $"{_face.Name} is being built. You can add more models to the queue, or close FaceLab and play on. If you exit the game, the build stops."
            : _face == null ? Fetching ? "FaceLab is downloading. You can already press New model and add photos." : NeedsDownload ? "Press Download first. It is needed only once." : "Press New model to begin."
            : _head != null ? !_head.InGame ? _armed ? $"The game restarts by itself as soon as {BusyWith} is finished." : $"{_face.Name} needs 1 restart of the game before you can customize the final appearance." : $"{_face.Name} is ready. Customize the final appearance, or give the model to somebody in a campaign."
            : _photos.Count == 0 ? $"Add 5 to 8 sharp photos of {_face.Name}. Photo guide shows which ones work." : Queued ? $"{_face.Name} is in the queue, {Builder.PlaceOf(_face)} of {Builder.Total}. " + "You can add more models, or leave the computer alone. When all are done, 1 restart shows them." : Building || Builder.Queue.Count > 0 ? $"The photos are in. Press {CloneText}, and {_face.Name} joins the queue." : $"The photos are in. Press {CloneText}.";
        [DataSourceProperty] public string NextButton => _face == null || _trouble != "" ? "" : Building && LiveHere ? _waiting.Count > 0 ? RestartButton : "" : _head != null ? _head.InGame ? "Customize final appearance" : RestartButton : "";
        [DataSourceProperty] public bool HasNext => NextButton != "";
        public void ExecuteNextStep() { var b = NextButton; if (b == "") return; if (b == RestartButton) RestartOrWait(); else ExecuteSee(); }

        // ---- left: the people
        private bool? Who => _female; [DataSourceProperty] public string Accent => Tint.Accent(Who); [DataSourceProperty] public string Light => Tint.Light(Who); [DataSourceProperty] public string Deep => Tint.Deep(Who);
        [DataSourceProperty] public MBBindingList<RowVM> Faces { get; } = new MBBindingList<RowVM>(); [DataSourceProperty] public bool IsWomen => _female; [DataSourceProperty] public bool IsMen => !_female; [DataSourceProperty] public string Astray => _astray == "" ? "" : $"FaceLab can't tell who this is: {_astray}. Put the folder into \"female\" or \"male\"."; [DataSourceProperty] public bool HasAstray => _astray != ""; [DataSourceProperty] public bool NoFaces => Faces.Count == 0;
        // the download, above the 3 columns for as long as something is missing
        private List<Component> _missing; private int _missingAt = -1; private List<Component> Missing { get { var c = Setup.Count; if (_missing == null || _missingAt != c) { _missing = Setup.Missing(M); _missingAt = c; } return _missing; } }
        private bool Fetching => Setup.Running; private bool Again => Missing.Any(x => x.Kind == "python") && Setup.Cached; private string TooDeep => Missing.Any(x => x.Kind == "python") ? Card.TooDeep(Paths.Downloads) : ""; private long ToGet => Missing.Sum(x => x.Download);
        [DataSourceProperty] public bool NeedsDownload => Missing.Count > 0; [DataSourceProperty] public float InputsRoom => ShowFirst ? 480 : 612; [DataSourceProperty] public float OutputsRoom => ShowFirst ? 384 : 516; [DataSourceProperty] public bool ShowFirst => NeedsDownload || Setup.Running; [DataSourceProperty] public bool IsDownloading => Setup.Running && !Setup.Wiping; [DataSourceProperty] public bool CanDownload => !Setup.Running && !Building && Missing.Count > 0; [DataSourceProperty] public bool NotDownloading => !Setup.Running;
        [DataSourceProperty] public string FirstTitle => Setup.Wiping ? "Removing the downloads" : Fetching ? "The download is running" : Setup.Error != "" ? Again && Setup.Error == Card.Said ? "Your graphics card can't be used yet" : "The download stopped" : ToGet == 0 ? Again ? "FaceLab has to check your graphics card again" : "FaceLab has to look at the heads of your game" : _all.Any(x => x.Head() is Head h && h.Info["shared"] == null) ? "A part of the download is missing" : "First, FaceLab needs its download";
        [DataSourceProperty] public string FirstText => Setup.Wiping ? "This can take a minute." : Fetching ? DownloadState + "\nYou can already add models and photos." : Setup.Error != "" ? Setup.Error : (Setup.Text.StartsWith("Stopped") ? Setup.Text + " " : "") + (ToGet == 0 ? Again ? "Everything is downloaded already." : "This is needed once, and again after a game update. It takes about 1 minute." : $"{Paths.Mb(ToGet)} to download, {Paths.Mb(Missing.Sum(x => x.Bytes))} on the disk, needed only once. It goes to {Paths.Downloads}, where {Paths.Mb(Paths.Free(Paths.Downloads))} is free.") + (Missing.Any(x => x.Licence.Contains("non-commercial")) ? "\n" + NonCommercial : "") + (TooDeep != "" ? $"\nThis folder is too deep for the long file names of {Card.Other.Maker}. Press the button, and FaceLab offers a shorter one." : CardText == "" ? "" : "\n" + CardText);
        private const string NonCommercial = "Meta Sapiens, a part of it, may only be used for non-commercial purposes (CC BY-NC 4.0)."; [DataSourceProperty] public string DownloadText => ToGet == 0 ? Again ? "Check again" : "Get ready" : $"Download ({Paths.Mb(ToGet)})";
        [DataSourceProperty] public string DownloadState => Setup.Running ? Setup.Text + (Setup.Of > 0 ? $"   {Paths.Mb(Setup.Got)} of {Paths.Mb(Setup.Of)}   {Setup.Speed()}" : "") : Setup.Error != "" ? Setup.Error : Setup.Text; [DataSourceProperty] public float DownloadBar => !Setup.Running || Setup.Of <= 0 ? 0 : (float)(1000.0 * Math.Min(1, (double)Setup.Got / Setup.Of));
        [DataSourceProperty] public string CardText => Card.Text(_gpu); [DataSourceProperty] public bool HasCardText => CardText != "" && !ShowFirst;
        public void ExecuteDownload()
        {
            if (!CanDownload) return; if (TooDeep != "") { AskShorter(); return; } var m = Missing; if (m.All(x => x.Download == 0)) { Setup.Start(m); return; } var other = string.Join("\n", m.Where(x => x.Licence != "").Select(x => $"{x.Title}: {x.Licence}"));
            InformationManager.ShowInquiry(new InquiryData("Before the download", $"These parts come from their own makers, each with its own licence:\n\n{other}\n\nIn all {Paths.Mb(m.Sum(x => x.Download))} are downloaded, and {Paths.Mb(m.Sum(x => x.Bytes))} are used on the disk in\n{Paths.Downloads}", true, true, "Agree and download", "Cancel", () => Setup.Start(m), null));
        }
        /// <summary>Before anything is downloaded: the files of AMD or Intel don't fit into this folder. The standard one is offered, if it isn't too deep itself.</summary>
        private void AskShorter()
        {
            var ok = Card.TooDeep(Paths.Standard) == ""; InformationManager.ShowInquiry(new InquiryData("The folder is too deep", TooDeep + (ok ? $"\n\nThe standard folder is short enough:\n{Paths.Standard}\n{Paths.Mb(Paths.Free(Paths.Standard))} is free there." : "\n\nPlease choose another one, for example D:\\FaceLab."), true, true, ok ? "Use the standard folder" : "Choose a folder", ok ? "Choose another" : "Cancel",
                () => { if (!ok) { ExecuteMoveStore(); return; } if (MoveTo(Paths.Standard)) _later = ExecuteDownload; }, () => { if (ok) ExecuteMoveStore(); }));
        }
        private bool MoveTo(string d) { try { var deep = Card.TooDeep(d); if (deep != "") { _said = deep; return false; } Paths.SetDownloads(d); _missing = null; _said = "Downloads go to " + d + "."; return true; } catch (Exception e) { _said = e.Message; return false; } finally { Refresh(); } }
        public void ExecuteStopDownload() => Setup.Stop();
        public void ExecuteMoveStore() { if (Setup.Running || Building) return; Pick.Folder(Paths.Downloads, f => { MoveTo(Path.GetFileName(f.TrimEnd('\\')).Equals("FaceLab", StringComparison.OrdinalIgnoreCase) ? f : Path.Combine(f, "FaceLab")); }); }
        [DataSourceProperty] public string NoFacesText => _female ? "No women yet. Press New model." : "No men yet. Press New model.";
        private void Sex(bool f) { if (_female == f) return; _female = f; _face = _all.FirstOrDefault(x => x.Female == f); _said = ""; _photo = 0; Load(); Open(Best()); }
        public void ExecuteWomen() => Sex(true); public void ExecuteMen() => Sex(false);
        public void ExecuteNew() { var f = _female; InformationManager.ShowTextInquiry(new TextInquiryData(f ? "New woman" : "New man", "Who is it?", true, true, "Add", "Cancel", s => { New(s, f); AskAge("Skip"); }, null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""))); }
        internal void New(string s, bool female) { if (Face.NameProblem(s) != null) return; try { _face = Face.Create(s, female); _female = female; _photo = 0; _said = "Now add 5 to 8 sharp photos."; Load(); Open(In); if (!Paths.GuideSeen) ExecuteGuide(); } catch (Exception e) { Say(e.Message); } }
        internal bool Select(string name) { var f = _all.FirstOrDefault(x => x.Name == name); if (f == null) return false; _female = f.Female; Go(f); return true; }
        private void Go(Face f) { _face = f; _photo = 0; _said = Builder.Failed.TryGetValue(f.Folder, out var e) && f.Head() == null ? e : ""; _follow = true; Load(); Open(Best()); }

        // ---- middle: the pictures
        [DataSourceProperty] public bool HasFace => _face != null; [DataSourceProperty] public bool NoFace => _face == null; [DataSourceProperty] public string FaceName => _face?.Name ?? ""; [DataSourceProperty] public string FaceTitle => _face?.NameAge ?? ""; [DataSourceProperty] public string AgeButton => _face == null || _face.Age == 0 ? "Age" : "Age: " + _face.Age; [DataSourceProperty] public bool IsInputs => Inputs; [DataSourceProperty] public bool IsOutputs => !Inputs;
        private string Raw => !Inputs ? Now?.File ?? "" : _photos.Count == 0 ? "" : Thumbs.Of(_photos[_photo]);
        // the live character needs the game's characters and clothes, which the main menu doesn't have: they are loaded when it is asked for
        private bool AtLive => !_guide && Now != null && Now.Live; [DataSourceProperty] public bool CanLive => _page == Out && !_guide && !AtLive && Shots.Any(x => x.Live); [DataSourceProperty] public bool ShowLoad => AtLive && !FaceScreen.Loaded; [DataSourceProperty] public bool ShowCharacter => AtLive && Who3D != ""; private string _of, _described = "";
        [DataSourceProperty] public string Who3D { get { if (!AtLive || !FaceScreen.Loaded) return _described; if (_of != Head.Folder) { _of = Head.Folder; Models.Load(); _described = FaceScreen.Describe(Models.Find(_face.Folder)); } return _described; } }
        public void ExecuteLive() { var n = _lists[Out].FindIndex(x => x.Live); if (n < 0) return; _page = Out; _at[Out] = n; if (!FaceScreen.Loaded) FaceScreen.LoadLive(); Refresh(); }
        [DataSourceProperty] public string Picture => Raw == "?" ? "" : Raw; [DataSourceProperty] public bool HasPicture => Picture != "";
        [DataSourceProperty] public string Empty => HasPicture || _face == null || ShowLoad || ShowCharacter ? "" : AtLive ? "This character can't be shown here. Try Customize final appearance." : _page == Making ? Building && LiveHere ? "The first picture comes in a few seconds." : _head == null ? $"Here you will see how {_face.Name} is made, picture by picture." : "This model came without pictures of how it was made." : _page == Out ? _head == null ? $"Here you will see {_face.Name} when the model is finished." : "The pictures come after the restart." : _photos.Count == 0 ? "Add photos of " + _face.Name + ".\n\n" + Tips : Raw == "?" ? "This picture can't be shown." : "Loading the picture...";
        [DataSourceProperty] public string Caption => !Inputs ? Now == null ? "" : $"{_at[_page] + 1} of {Shots.Count}:  {Now.Caption}" : _photos.Count == 0 ? "" : $"{_photo + 1} of {_photos.Count}:  {Path.GetFileName(_photos[_photo])}";
        private bool IsCover => _face != null && _photo < _photos.Count && _face.Cover(_photos) == _photos[_photo]; [DataSourceProperty] public bool HasCover => Inputs && _photos.Count > 0; [DataSourceProperty] public bool CanCover => HasCover && !IsCover; [DataSourceProperty] public string CoverText => IsCover ? "This photo is in the list" : "Show this photo in the list";
        public void ExecuteCover() { if (!CanCover) return; _face.SetCover(_photos[_photo]); FillFaces(); Refresh(); }
        [DataSourceProperty] public bool CanTurn => (Inputs ? _photos.Count : Shots.Count) > 1;
        private void Turn(int d) { if (!Inputs) { if (Shots.Count == 0) return; _at[_page] = (_at[_page] + d + Shots.Count) % Shots.Count; _follow = _page == Making && ShowLive && _at[_page] == Shots.Count - 1; } else if (_photos.Count > 0) _photo = (_photo + d + _photos.Count) % _photos.Count; Refresh(); }
        public void ExecutePrevious() => Turn(-1); public void ExecuteNext() => Turn(1);

        // ---- what a picture shows, and how it was made
        [DataSourceProperty] public bool HasStage => Now != null; private JToken St => Now?.Stage;
        [DataSourceProperty] public string StageTitle => Now == null ? "" : St != null ? (string)St["title"] : Now.Live ? "Live in 3D" : "In the game"; [DataSourceProperty] public string StageWhat => St != null ? ((string)St["what"] ?? "").Replace(" Restart the game to see it in 3D with hair, or to give it to a character.", "") : Now == null ? "" : Now.Live ? "Drag with the mouse to turn, and roll the wheel to come closer." : "Every Save in Customize final appearance makes these pictures new.";
        /// <summary>The names to look up on the internet. Models from before 2026-12-26 only have the long text, so it is its first sentence.</summary>
        private static string How(JToken stage, string own = null) { var h = !string.IsNullOrEmpty(own) ? own : (string)stage?["how"] ?? ""; if (h != "") return h; h = (string)stage?["tech"] ?? ""; var i = h.IndexOf(". ", StringComparison.Ordinal); return (i < 0 ? h : h.Substring(0, i)).TrimEnd('.'); }
        [DataSourceProperty] public string StageHow => St == null || How(St, Now.How) == "" ? "" : "Made with: " + How(St, string.IsNullOrEmpty(Now.How) && Now.Caption?.EndsWith("478 points") == true ? "MediaPipe Face Landmarker" : Now.How);

        // ---- right: building
        private const string Tips = "5 to 8 real, sharp photos work best:\nfrom the front, turned halfway to both sides, and from both sides.\nPhoto guide shows examples.\n\nDifferent light, without hard shadows.\nHair off the forehead and the brows, or falling differently in each photo.\nA calm face, mouth closed, eyes open.\nSharp and big enough, but not a close selfie.\nNo glasses, hats, hands, heavy make-up or filters.\nNobody else in the picture, all from about the same age.\n\n1 bad photo can hurt more than 1 extra photo helps.";
        private bool _guide; private string _prompted = ""; internal bool GuideOpen => IsGuide; [DataSourceProperty] public bool IsGuide => _guide; [DataSourceProperty] public string PromptSaid => _prompted;
        [DataSourceProperty] public string PromptText => _prompt < _guided.Prompts.Count ? _guided.Prompts[_prompt].Value : ""; [DataSourceProperty] public string PromptName => _prompt < _guided.Prompts.Count ? _guided.Prompts[_prompt].Key : ""; [DataSourceProperty] public bool HasPrompts => _guided.Prompts.Count > 1;
        private readonly Guide _guided = Guide.Read(); private int _prompt; [DataSourceProperty] public MBBindingList<ShotVM> GuideGood => _guided.Good; [DataSourceProperty] public MBBindingList<ShotVM> GuideBad => _guided.Bad;
        private void TurnPrompt(int d) { var n = _guided.Prompts.Count; if (n == 0) return; _prompt = (_prompt + d + n) % n; _prompted = ""; Refresh(); } public void ExecutePromptBack() => TurnPrompt(-1); public void ExecutePromptNext() => TurnPrompt(1);
        public void ExecuteGuide() { if (IsWorking) return; CloseSheet(); _guide = true; _prompted = ""; Refresh(); } public void ExecuteGuideClose() { _guide = false; Paths.GuideSeen = true; Refresh(); }
        public void ExecuteCopyPrompt() { try { Input.SetClipboardText(PromptText.Replace("\n", "\r\n")); _prompted = "Copied. Paste it into the chat with Ctrl + V."; } catch (Exception e) { _prompted = "Not copied: " + e.Message; } Refresh(); }
        private Method M => _methods.Count == 0 ? null : _methods[Math.Min(_method, _methods.Count - 1)]; [DataSourceProperty] public string MethodName => M == null ? "No method found" : M.Name + (M.Mine ? " (yours)" : M.Trial ? " (new, to try)" : ""); [DataSourceProperty] public string MethodText => M == null ? "" : M.Text("description"); [DataSourceProperty] public string MethodFacts => M == null ? "" : !CanSwitchMethod ? $"Takes {M.Text("time")}." : (M.Text("short") == "" ? "" : M.Text("short") + " ") + $"By {M.Text("author")}. Takes {M.Text("time")}. Photos: {M.Text("photos")}.";
        [DataSourceProperty] public bool OneMethod => !CanSwitchMethod; [DataSourceProperty] public string MethodTitle => "Method " + MethodName; [DataSourceProperty] public string MethodMissing => M == null || M.MissingFile == "" || ShowFirst ? "" : $"Method {M.Name} can't build yet: its network file is missing. {Path.GetFileName(M.MissingFile)} belongs into the folder networks, see Open Downloaded Models."; [DataSourceProperty] public bool IsMethodMissing => MethodMissing != ""; [DataSourceProperty] public bool CanSwitchMethod => _methods.Count > 1;
        public void ExecuteMethodBack() { _method = (_method + _methods.Count - 1) % _methods.Count; _chosen = M?.Folder; Refresh(); } private static string _chosen; public void ExecuteMethodNext() { _method = (_method + 1) % _methods.Count; _chosen = M?.Folder; Refresh(); }
        public void ExecuteAdd() { var f = _face; if (f != null) Pick.Photos(x => Added(x, f)); }
        internal void Added(string[] x, Face f) { var bad = Pick.Copy(x, f); if (f.Folder == _face?.Folder) { Load(); _photo = Math.Max(0, _photos.Count - 1); Open(In); } Say(bad.Count > 0 ? "Could not be read as a picture: " + string.Join(", ", bad) : $"{x.Length} photo{(x.Length == 1 ? "" : "s")} added."); }
        public void ExecuteRemovePhoto() { if (!CanRemovePhoto) return; var p = _photos[_photo]; var e = Manage.ToBin(p, _face.Inputs); Load(); Say(e ?? Path.GetFileName(p) + " is in the Recycle Bin."); }
        [DataSourceProperty] public bool CanRemovePhoto => Inputs && _head == null && _photos.Count > 0;
        [DataSourceProperty] public bool CanBuild => _face != null && _head == null && !(Building && LiveHere) && (Queued || !Setup.Running && _photos.Count > 0 && M != null); private bool Queued => _face != null && Builder.PlaceOf(_face) > 0; [DataSourceProperty] public string BuildText => Queued ? "Take out of the queue" : Setup.Running && !Building ? Setup.Wiping ? "Removing the downloads" : "Waiting for the download" : CloneText; private string CloneText => _face == null ? "Clone this person" : _face.Female ? "Clone her" : "Clone him";
        [DataSourceProperty] public bool IsBuilding => Building; [DataSourceProperty] public bool NotBuilding => !(Building && LiveHere); [DataSourceProperty] public bool CanEdit => _face != null && _head == null && !(Building && LiveHere);
        public void ExecuteBuild()
        {
            if (!CanBuild) return; if (Queued) { Builder.Remove(_face); FillFaces(); Refresh(); return; } var miss = Setup.Missing(M); if (miss.Count == 1 && miss[0].Kind == "prepared") { Say("The game was updated, so its heads are measured again first. This takes about 1 minute, then press " + CloneText + " again."); Setup.Start(miss); return; }
            if (miss.Count > 0) { InformationManager.ShowInquiry(new InquiryData("Something is still missing", $"The method \"{M.Name}\" needs {miss.Count} more thing{(miss.Count == 1 ? "" : "s")}: {string.Join(", ", miss.Select(x => x.Title))}.", true, true, "Download", "Cancel", ExecuteDownload, null)); return; }
            if (IsMethodMissing) { InformationManager.ShowInquiry(new InquiryData("A file is missing", MethodMissing, true, false, "OK", "", null, null)); return; }
            var first = !Building && Builder.Queue.Count == 0; Builder.Add(_face, M); _follow = true; _live = true; _said = ""; if (first) Open(Making); FillFaces(); Refresh();
        }
        // the photos on the screen are looked at by themselves. What is wrong with one is written at that photo, and it never stops anything
        private PhotoCheck.Result _look;
        private void LookAtPhotos() { _look = PhotoCheck.Of(_face); if (_look != null || PhotoCheck.Running || _face == null || !Inputs || _photos.Count == 0 || IsGuide || IsSheet || NeedsDownload || Setup.Running) return; try { PhotoCheck.Start(_face); } catch (Exception e) { Setup.Log("photo check: " + e.Message); } }
        [DataSourceProperty] public string PhotoWarning => Inputs && _look != null && _photo < _photos.Count && _look.By.TryGetValue(Path.GetFileName(_photos[_photo]), out var w) ? "WARNING: " + w : ""; [DataSourceProperty] public bool HasPhotoWarning => PhotoWarning != "";
        [DataSourceProperty] public string PhotoNotes { get { if (_face == null || _photos.Count == 0) return ""; if (_look == null) return PhotoCheck.Running && PhotoCheck.For.Folder == _face.Folder ? "Looking at the photos..." : ""; var n = _photos.Count(x => _look.By.ContainsKey(Path.GetFileName(x))); return ((n == 0 ? "" : $"{n} of {_photos.Count} photo{(_photos.Count == 1 ? "" : "s")} with a warning, written on the photo under Inputs. You can clone anyway. ") + _look.All).Trim(); } } [DataSourceProperty] public bool HasPhotoNotes => PhotoNotes != "";
        public void ExecuteStop() { Builder.Stop(); }
        private double Since(string k) => Builder.Status?[k] == null ? 0 : Math.Max(0, (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - (double)Builder.Status[k]); private int Step => (int?)Builder.Status?["step"] ?? 0; private int Steps => Math.Max(1, (int?)Builder.Status?["steps"] ?? 1);
        [DataSourceProperty] public string NowTitle => !Building ? "" : Builder.For.Name + (Builder.Total > 1 ? $", {Builder.Number} of {Builder.Total}" : ""); private JToken NowStage => (Builder.Status?["stages"] as JArray)?.LastOrDefault();
        /// <summary>1 line for what is happening right now, with the name of the technique in brackets.</summary>
        [DataSourceProperty] public string NowLine => !Building ? "" : NowStage == null ? "Starting" : (string)NowStage["title"]; [DataSourceProperty] public string NowHow => !Building || NowStage == null || How(NowStage) == "" ? "" : "(" + How(NowStage) + ")"; [DataSourceProperty] public string NowTime => !Building || Step == 0 ? "" : $"{(int)Since("started")} s so far";
        [DataSourceProperty] public float NowBar => !Building ? 0 : 498f * Math.Max(0, Step - 1) / Steps + 8;

        // ---- right: the finished model
        [DataSourceProperty] public bool HasHead => Head != null && !(Building && LiveHere); [DataSourceProperty] public bool CanSee => HasHead && Head.InGame;
        [DataSourceProperty] public string HeadText => Head == null ? "" : (Examples.Is(Head) ? Examples.Text : Head.Info["shared"] == null ? "" : Head.Text("by") == "" ? "A shared model. " : $"Shared by {Head.Text("by")}. ") + $"Made with {Method.Say(Head.Text("method"))} from {Head.Text("photos")} photo{(Head.Text("photos") == "1" ? "" : "s")} in {Head.Text("seconds")} s, {Head.Text("built")}.";
        [DataSourceProperty] public string Notes => !Inputs || Head == null || !(Head.Info["notes"] is JArray n) || n.Count == 0 ? "" : "About these photos:\n" + string.Join("\n", n.Select(x => "- " + (string)x));
        public void ExecuteSee() { if (!CanSee) return; Models.Load(); var m = Models.Find(_face.Folder); if (m != null) FaceScreen.Show(m); }
        public void ExecuteRename() { var f = _face; if (f == null) return; InformationManager.ShowTextInquiry(new TextInquiryData("Rename", "New name for " + f.Name + ":", true, true, "Rename", "Cancel", s => Rename(f, s), null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""), "", f.Name)); }
        /// <summary>How old the person looks. Asked once for a new model, and can be changed or taken away at any time.</summary>
        public void ExecuteAge() => AskAge("Cancel");
        private void AskAge(string no) { var f = _face; if (f == null) return; InformationManager.ShowTextInquiry(new TextInquiryData("Age", $"About how old does {f.Name} look in the photos? You can leave this empty. The final appearance starts with this age. In a campaign, people who get this face keep their own age unless you choose otherwise.", true, true, "Save", no, s => SetAge(f, s), null, false, s => Tuple.Create(Face.AgeProblem(s) == null, Face.AgeProblem(s) ?? ""), "", f.Age == 0 ? "" : f.Age.ToString())); }
        internal void SetAge(Face f, string s) { if (Face.AgeProblem(s) != null) return; var had = f.Age; try { f.SetAge(s); if (f.Age == had) return; Models.Load(); _of = null; Load(); Say(f.Age == 0 ? "The age is taken away." : $"{f.Name} looks about {f.Age}."); } catch (Exception e) { Say("Not saved: " + e.Message); } }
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
        internal void Delete(Face f) { Builder.Remove(f); var e = Manage.ToBin(f.Folder, Paths.Faces); Installer.Sync(); Models.Load(); Load(); Open(Best()); Say(e ?? f.Name + " is in the Recycle Bin."); }

        [DataSourceProperty] public bool IsPhotosFace => HasFace && !IsGuide && !IsSheet; [DataSourceProperty] public bool ShowNobody => NoFace && !IsGuide && !IsSheet;
        [DataSourceProperty] public string TouchState => !CanSee ? "" : File.Exists(Path.Combine(_head.Folder, "look.xml")) ? "Your final appearance is saved in this model." : "This model still looks the way it came out of the photos.";
        public void ExecuteOpenFace() { if (_face != null) Paths.Show(_face.Folder); }
        [DataSourceProperty] public string Said => _said;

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
                var i = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -WindowStyle Hidden -Command \"Wait-Process -Id {p.Id} -Timeout 120 -ErrorAction SilentlyContinue; Start-Sleep 2; foreach($i in 1..50){{ if(-not (Test-Path -LiteralPath {Q(Installer.Packs)}) -or -not (Get-ChildItem -LiteralPath {Q(Installer.Packs)} -Filter 'facelab_*.new')){{ break }}; Start-Sleep -Milliseconds 200 }}; Start-Process -FilePath {Q(exe)} {(a == "" ? "" : "-ArgumentList " + Q(a).Replace("\"", "\\\""))} -WorkingDirectory {Q(Path.GetDirectoryName(exe))}\"") { UseShellExecute = false, CreateNoWindow = true };
                i.EnvironmentVariables["FACELAB_OPEN"] = "1"; if (person != null) i.EnvironmentVariables["FACELAB_PERSON"] = person; System.Diagnostics.Process.Start(i); TaleWorlds.Engine.Utilities.QuitGame();
            }
            catch (Exception e) { InformationManager.DisplayMessage(new InformationMessage("Please restart the game by hand. " + e.Message)); }
        }
    }
}
