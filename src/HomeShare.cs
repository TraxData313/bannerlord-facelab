using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TaleWorlds.Library;

namespace FaceLabClone
{
    /// <summary>The part of the FaceLab screen for sharing: Share, Import a model, Back up all my models. All of them use the same sheet over the middle and the right.</summary>
    public partial class HomeVM
    {
        private string _sheet = "", _sheetTitle = "", _sheetText = "", _sheetNote = "", _sheetPicture = "", _yes = "", _other = "", _file = ""; private Action _doYes, _doOther; private Face _shared; private bool _withPhotos, _withSteps, _withNote, _replace; private List<Sharing.Plan> _plans; private bool _isBackup;
        [DataSourceProperty] public bool IsSheet => _sheet != "" && _tab == 1; [DataSourceProperty] public string SheetTitle => _sheetTitle; [DataSourceProperty] public string SheetText => _sheetText; [DataSourceProperty] public string SheetNote => _sheetNote; [DataSourceProperty] public bool HasSheetNote => _sheetNote != "";
        [DataSourceProperty] public string SheetPicture => _sheetPicture; [DataSourceProperty] public bool HasSheetPicture => _sheetPicture != ""; [DataSourceProperty] public string SheetYes => _yes; [DataSourceProperty] public bool HasSheetYes => _yes != ""; [DataSourceProperty] public string SheetOther => _other; [DataSourceProperty] public bool HasSheetOther => _other != "";
        [DataSourceProperty] public string SheetClose => IsWorking ? "Stop" : _sheet == "done" ? "Close" : "Cancel"; [DataSourceProperty] public bool IsWorking => _sheet == "work"; [DataSourceProperty] public string WorkText => IsWorking ? Work.Text : ""; [DataSourceProperty] public float WorkBar => IsWorking ? 8 + 692 * Math.Min(1, Work.Part) : 0;
        [DataSourceProperty] public MBBindingList<RowVM> Ticks { get; } = new MBBindingList<RowVM>(); [DataSourceProperty] public bool CanShare => HasHead && !Work.Running;

        private void Sheet(string kind, string title, string text, string note = "", string yes = "", Action doYes = null, string other = "", Action doOther = null, string picture = "") { _guide = false; _sheet = kind; _sheetTitle = title; _sheetText = text; _sheetNote = note; _yes = yes; _doYes = doYes; _other = other; _doOther = doOther; _sheetPicture = picture ?? ""; Ticks.Clear(); _tab = 1; }
        private void CloseSheet() { if (_sheet == "" || IsWorking) return; _sheet = ""; Ticks.Clear(); }
        private void Tick(string text, bool on, Action<bool> set) { RowVM r = null; r = new RowVM(text, on ? "Yes" : "No", on, () => { r.IsOn = !r.IsOn; r.Small = r.IsOn ? "Yes" : "No"; set(r.IsOn); }, Who); Ticks.Add(r); }
        public void ExecuteSheetYes() { if (IsSheet && HasSheetYes) _doYes?.Invoke(); } public void ExecuteSheetOther() { if (IsSheet && HasSheetOther) _doOther?.Invoke(); }
        public void ExecuteSheetClose() { if (IsWorking) Work.Stop(); else CloseSheet(); Refresh(); }
        private void Working(string title, Func<Action> work) { Sheet("work", title, "This runs beside the game."); Work.Start("Starting...", work, e => { Sheet("done", "That didn't work", e); _all = Face.All(); FillFaces(); Refresh(); }); Refresh(); }
        private static string Version { get { try { return (string)System.Xml.Linq.XElement.Load(Path.Combine(Paths.Module, "SubModule.xml")).Element("Version").Attribute("value"); } catch (Exception) { return ""; } } }
        private static string Count(int n, string one) => n == 1 ? "1 " + one : n + " " + one + "s";

        // ---- share 1 model
        public void ExecuteShare()
        {
            if (!CanShare) return; var f = _face; _shared = f; _withPhotos = _withSteps = _withNote = false; var n = f.Photos().Count; var from = Head.Info["shared"] != null ? Head.Text("by") : null;
            Sheet("share", "Share " + f.Name, $"This makes 1 file of about 1 MB. Send it to a friend any way you like. They press Import a model and have {f.Name}. They need no graphics card for it and no downloads.\n\nThis is somebody's face. Ask that person first.", "Sharing is only for free: a network FaceLab uses may not be used to earn money. The file holds the head, the skin and the final appearance, and nothing of the game itself.", "Choose where to save it", () => Pick.Save(f.Name + ".facelab", ShareTo), picture: ShownPicture(Sharing.PictureOf(Head)));
            if (n > 0) Tick($"Add the {Count(n, "photo")}, without place and date", false, x => _withPhotos = x); if (File.Exists(Path.Combine(Head.Folder, "stages.json"))) Tick("Add the pictures of the steps. They show the photos too", false, x => _withSteps = x); if (f.Note != "") Tick("Add your note about this model", false, x => _withNote = x);
            if (from == null) { RowVM r = null; r = new RowVM("Your name in the file", Paths.Author == "" ? "no name" : Paths.Author, false, () => InformationManager.ShowTextInquiry(new TextInquiryData("Your name in the file", "Whoever imports the model sees this name. Leave it empty for no name.", true, true, "Use it", "Cancel", s => { s = s.Trim(); Paths.Author = s.Length > 40 ? s.Substring(0, 40) : s; r.Small = Paths.Author == "" ? "no name" : Paths.Author; }, null, false, s => Tuple.Create((s ?? "").Length <= 40, "At most 40 characters."), "", Paths.Author)), Who); Ticks.Add(r); }
            Refresh();
        }
        private static string ShownPicture(string f) { if (f == null) return ""; try { var t = Path.Combine(Path.GetTempPath(), "FaceLab", "share_picture_" + Guid.NewGuid().ToString("N") + ".png"); Thumbs.Convert(f, t, 640); return t; } catch (Exception) { return ""; } }
        internal void ShareTo(string file) { var f = _shared; if (f?.Head() == null || _sheet != "share") return; bool p = _withPhotos, s = _withSteps, n = _withNote; var by = Paths.Author; var v = Version; Working("Sharing " + f.Name, () => { Sharing.Share(f, file, p, s, n, by, v, Work.Say); return () => Saved(f.Name + " is in the file", file); }); }
        private void Saved(string title, string file, string more = "") { Sheet("done", title, $"{file}\n{Paths.Mb(new FileInfo(file).Length)}{more}", "", "Show the file", () => Paths.Show(file)); Refresh(); }

        // ---- back up all
        public void ExecuteBackup()
        {
            if (Work.Running) return; var all = Face.All(); if (all.Count == 0) { Say("There is no model yet."); return; } _withPhotos = true; _withSteps = false; var photos = all.Sum(x => x.Photos().Sum(p => new FileInfo(p).Length)); var heads = all.Count(x => x.Head() != null);
            Sheet("backup", "Back up all my models", $"This puts {Count(all.Count, "model")} into 1 file: about {Paths.Mb(heads * 1000000L)} for the heads, and {Paths.Mb(photos)} for the photos.\n\nTo get them back, also on another computer, press Import a model and choose this file. People in your campaigns who wear a model get it back too.", "Keep this file for yourself: the photos are in it as they are. To give 1 model to a friend, use Share on that model.", "Choose where to save it", () => Pick.Save("My FaceLab models " + DateTime.Now.ToString("yyyy-MM-dd") + ".facelab", BackupTo));
            Tick("Add all photos", true, x => _withPhotos = x); Tick("Add the pictures of the steps, about 40 MB for each model", false, x => _withSteps = x); Refresh();
        }
        internal void BackupTo(string file) { if (_sheet != "backup") return; bool p = _withPhotos, s = _withSteps; var v = Version; Working("Backing up", () => { var n = Sharing.BackUp(file, p, s, v, Work.Say); return () => Saved(Count(n, "model") + (n == 1 ? " is" : " are") + " in the file", file, "\n\nKeep it on another disk too, then it also survives a broken computer."); }); }

        // ---- import
        public void ExecuteImport() { if (!Work.Running) Pick.Model(OpenFile); }
        internal void OpenFile(string file)
        {
            if (Work.Running) return; Working("Looking into the file", () => { var l = Sharing.Look(file, out var b); var p = b ? null : Sharing.PreviewFile(l[0].M); return () => { _file = file; _plans = l; _isBackup = b; if (b) AskBackup(); else AskOne(p); Refresh(); }; });
        }
        private void AskOne(string picture)
        {
            var p = _plans[0]; var m = p.M; var extra = new[] { m.Photos > 0 ? Count(m.Photos, "photo") : null, m.Steps > 0 ? "the pictures of the steps" : null }.Where(x => x != null).ToList(); var by = m.By == "" ? "The file doesn't say who made it." : "Made by " + m.By + ".";
            var t = $"A {(m.Female ? "woman" : "man")}, {(m.HasHead ? "made with " + (m.Method == "" ? "an unknown method" : m.Method) : "only photos, no finished head")}. {by}\n{(extra.Count > 0 ? "With " + string.Join(" and ", extra) + "." : "Without photos.")}\n\n"; var note = "This is somebody's face, so treat it with respect. A file can't run anything on your computer: FaceLab builds the head from your own game.";
            if (p.Here == null) Sheet("import", m.Name, t + $"Add {m.Name} to your models?", note, "Add " + (m.Female ? "her" : "him"), () => Import(Sharing.Twice.Both), picture: picture);
            else Sheet("import", m.Name, t + $"You already have this model{(p.Here.Name.Equals(m.Name, StringComparison.OrdinalIgnoreCase) ? "" : " under the name " + p.Here.Name)}. Keep both, or replace yours with the one in the file? Yours then goes to the Windows Recycle Bin, with its photos.", note, "Keep both", () => Import(Sharing.Twice.Both), "Replace mine", () => Import(Sharing.Twice.Replace), picture);
        }
        private void AskBackup()
        {
            var here = _plans.Count(x => x.Here != null); var add = _plans.Count - here; _replace = false; var names = string.Join(", ", _plans.Take(60).Select(x => x.M.Name)) + (_plans.Count > 60 ? " ..." : "");
            Sheet("import", "A backup with " + Count(_plans.Count, "model"), (here == 0 ? "None of them is in your list now." : add == 0 ? "All of them are already in your list." : $"{Count(add, "model")} {(add == 1 ? "is" : "are")} not in your list now, {here} {(here == 1 ? "is" : "are")} already there.") + $"\n\n{names}", "FaceLab builds the heads from your own game. This takes about 2 seconds for each.", add > 0 ? "Add " + Count(add, "model") : "", () => Import(_replace ? Sharing.Twice.Replace : Sharing.Twice.Skip));
            if (here > 0) Tick($"Also replace the {here} you have. Yours go to the Recycle Bin", false, x => { _replace = x; _yes = x ? "Add and replace " + Count(_plans.Count, "model") : add > 0 ? "Add " + Count(add, "model") : ""; Refresh(); });
        }
        internal void Import(Sharing.Twice twice)
        {
            var l = _plans; var b = _isBackup; if (l == null || _sheet != "import") return; if (Building && twice == Sharing.Twice.Replace && l.Any(x => x.Here?.Folder == Builder.For.Folder)) { _sheetNote = Builder.For.Name + " is being built right now, so it can't be replaced. Wait for the end, or keep both."; Refresh(); return; }
            foreach (var p in l) p.Do = twice; var bad = new List<string>(); Working(b ? "Adding the models" : "Adding " + l[0].M.Name, () => { try { var r = Sharing.Import(l, b, Work.Say, bad); return () => Imported(r, bad); } catch (Exception e) { var s = e is ShareError ? e.Message : "It stopped: " + e.Message; Setup.Log("import: " + e); return () => { Installer.Sync(); Models.Load(); _all = Face.All(); FillFaces(); Sheet("done", "That didn't work", s); Refresh(); }; } });
        }
        private void Imported(List<string> added, List<string> bad)
        {
            Installer.Sync(); Models.Load(); var f = Face.All().FirstOrDefault(x => x.Folder == added.LastOrDefault()); if (f != null) { _face = f; _female = f.Female; _photo = 0; } _said = ""; _follow = true; Load(); _outputs = _head != null; LoadShots(); var wait = _waiting.Count > 0; var one = added.Count == 1 && bad.Count == 0;
            var t = (added.Count == 0 ? "No model was added." : one ? $"{f?.Name} is in your list now." : Count(added.Count, "model") + (added.Count == 1 ? " is" : " are") + " in your list now.") + (wait ? " The game reads new models only while it starts, so 1 restart is needed." : "") + (Installer.Problem != null ? "\n\n" + Installer.Problem : "") + (bad.Count > 0 ? "\n\nNot added:\n" + string.Join("\n", bad.Take(12)) : "");
            Sheet("done", added.Count == 0 ? "Nothing was added" : "Done", t, "", wait ? RestartButton : "", () => { RestartOrWait(); _yes = RestartButton; Refresh(); }, "Import another one", ExecuteImport); Refresh();
        }
    }
}
