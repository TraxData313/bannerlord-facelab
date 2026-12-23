using TaleWorlds.InputSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.CustomBattle;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>The game's own face screen with our model list beside it. Runs on top of Custom Battle: no campaign, no save. Leaving goes back to the main menu.</summary>
    internal static class FaceScreen
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; private const float MinAge = Models.MinAge;
        private static string _want; private static bool _session; private static object _ready; private static bool _female;
        internal static string Shown { get; private set; } internal static PickerVM Picker { get; private set; } internal static GauntletLayer Layer { get; private set; }
        internal static bool Open => ScreenManager.TopScreen is IFaceGeneratorScreen;
        internal static object View => ScreenManager.TopScreen?.GetType().GetField("_facegenLayer", F)?.GetValue(ScreenManager.TopScreen);
        internal static FaceGenVM Sliders(object v) => v?.GetType().GetProperty("DataSource", F)?.GetValue(v) as FaceGenVM;

        internal static BodyProperties Current(object v) { var g = v.GetType().GetProperty("BodyGen", F).GetValue(v); return (BodyProperties)g.GetType().GetField("CurrentBodyProperties", F).GetValue(g); }
        private static string _opened;

        /// <summary>Saves the sliders as a new version and marks it in the list. Returns what to tell the player.</summary>
        internal static string Save()
        {
            var v = View; if (v == null) return ""; var now = Current(v); if (now.ToString() == _opened) return "Nothing has changed yet, so nothing was saved.";
            try { var m = Models.SaveLook(Shown, now); if (m == null) return "The new version was written, but it could not be read back."; Shown = m.Id; _opened = now.ToString(); return "Saved as " + m.Label + "."; }
            catch (Exception e) { return "Not saved: " + e.Message; }
        }

        /// <summary>Writes the sliders over the saved look that is shown. On a generated face it makes a new version instead.</summary>
        internal static string SaveSame()
        {
            var v = View; var m = Models.Find(Shown); if (v == null || m == null) return ""; if (m.Look == null) { var r = Save(); return r.StartsWith("Saved") ? r + " The generated face stays as it was." : r; }
            var now = Current(v); if (now.ToString() == _opened) return "Nothing has changed yet, so nothing was saved.";
            try { Manage.Overwrite(m, now); _opened = now.ToString(); return "Saved in " + m.Label + "."; } catch (Exception e) { return "Not saved: " + e.Message; }
        }

        internal static void Show(string id) { if (id == null) return; _want = id; _session = true; if (Game.Current == null) MBGameManager.StartNewGame(new CustomGameManager()); }


        /// <summary>Back to the FaceLab screen, on a page of it: 0 faces, 1 downloads.</summary>
        internal static void Leave(string tab) { if (!Open) return; HomeScreen.OpenTab = tab; _want = null; ScreenManager.PopScreen(); }

        internal static void Tick()
        {
            if (Game.Current == null || !_session) return;
            if (Open) { if (_want != null) { ScreenManager.PopScreen(); return; } Prepare(); return; }
            if (!(ScreenManager.TopScreen is CustomBattleScreen)) return;
            var c = Models.Character(_want); if (_want != null) { Shown = _want; _want = null; }
            if (c != null) ScreenManager.PushScreen(ViewCreator.CreateMBFaceGeneratorScreen(c)); else { _session = false; SubModule.Back = true; Game.Current.GameStateManager.PopState(); }
        }

        // real people: always clothed here, never younger than MinAge (below that the game swaps in its own child heads)
        private static void Prepare()
        {
            var v = View; var vm = Sliders(v); var dressed = v?.GetType().GetField("IsDressed", F); if (vm == null || dressed == null) { ScreenManager.PopScreen(); return; }
            var first = _ready != v; if (!first && (vm.SelectedGender != 0) != _female) { Show(Models.All.First(x => x.Built && Manage.IsFemale(x) != _female).Id); return; }      // the game's male / female switch opens a model of that sex
            if (first && v.GetType().GetField("_dressedEquipment", F)?.GetValue(v) is Equipment e) for (var i = 0; i < 5; i++) e[(EquipmentIndex)i] = EquipmentElement.Invalid;
            if (first || !(bool)dressed.GetValue(v)) { dressed.SetValue(v, true); (v as IFaceGeneratorHandler)?.RefreshCharacterEntity(); }
            if (vm.IsDressed) vm.IsDressed = false;      // the clothes button then always means "dress"
            foreach (var p in vm.BodyProperties) if (p.KeyNo == -11 && p.Min < MinAge) p.Min = MinAge;
            if (!first) return;
            _ready = v; vm.CanChangeRace = false; vm.CanChangeGender = Models.All.Any(x => x.Built && Manage.IsFemale(x)) && Models.All.Any(x => x.Built && !Manage.IsFemale(x)); _female = vm.SelectedGender != 0; vm.Tab = 1;
            // the game has an age slider but only builds it in its debug mode: switch that on for this one rebuild of the sliders
            var dbg = typeof(FaceGenVM).GetField("_showDebugValues", F); if (dbg != null) { dbg.SetValue(vm, true); try { vm.Refresh(true); } finally { dbg.SetValue(vm, false); } foreach (var p in vm.BodyProperties) if (p.KeyNo == -11) p.Min = MinAge; }
            if (vm.EyebrowTypes != null) vm.EyebrowTypes.Max = 0;      // the photo skin already has the person's own eyebrows: the game's strips would sit on top as a 2nd pair
            _opened = Current(v).ToString(); Picker = new PickerVM(); Layer = new GauntletLayer("FaceLabPicker", 20); Layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Mouse); /* false: never ask for a visible cursor here. The face screen hides and pins it during a drag, and a 2nd layer asking for it makes the drag jump */ Layer.LoadMovie("FaceLabPicker", Picker); ScreenManager.TopScreen.AddLayer(Layer);
        }
    }

    public class PickerVM : ViewModel
    {
        private string _saved = ""; private bool _open; private List<string> _photos = new List<string>(); private int _photo;
        internal PickerVM() { long n = 0; try { n = Paths.Size(Paths.Networks); } catch (Exception) { } Path = "Your faces: " + Models.Folder + "\nNeural networks: " + Paths.Networks + (n > 0 ? "  (" + Paths.Mb(n) + ")" : "  (not downloaded)"); Fill(); }
        private Model Now => Models.Find(FaceScreen.Shown);
        private void Fill()
        {
            Items.Clear(); var f = Manage.IsFemale(Now); foreach (var m in Models.All.Where(x => Manage.IsFemale(x) == f)) Items.Add(new PickerItemVM(m, m.Id != null && m.Id == FaceScreen.Shown));
            _photos = Now == null ? new List<string>() : Manage.Photos(Now); _photo = Math.Min(_photo, Math.Max(0, _photos.Count - 1)); foreach (var n in new[] { "Current", "Photo", "PhotoText", "HasPhotos", "CanTurn" }) OnPropertyChanged(n);
        }
        [DataSourceProperty] public string Path { get; }
        [DataSourceProperty] public string Title => "Faces in 3D";
        [DataSourceProperty] public string Current => (Now?.Label ?? "Pick a model") + (IsOpen ? "  ^" : "  v");
        [DataSourceProperty] public bool IsOpen { get => _open; set { if (value != _open) { _open = value; OnPropertyChangedWithValue(value, "IsOpen"); OnPropertyChanged("Current"); } } }
        [DataSourceProperty] public string SaveText => "Save";
        [DataSourceProperty] public string SaveNewText => "Save as new";
        [DataSourceProperty] public string RenameText => "Rename";
        [DataSourceProperty] public string DeleteText => "Delete";
        [DataSourceProperty] public string ResetText => "Back to the generated face";
        [DataSourceProperty] public string Saved { get => _saved; set { if (value != _saved) { _saved = value; OnPropertyChangedWithValue(value, "Saved"); } } }
        [DataSourceProperty] public string PhotosButton => "Add photos"; [DataSourceProperty] public string StoreButton => "Downloads";
        public void ExecuteGoPhotos() => FaceScreen.Leave("0"); public void ExecuteGoStore() => FaceScreen.Leave("1");
        [DataSourceProperty] public string Note => "Changes you don't save are lost when you pick another model or leave.";
        [DataSourceProperty] public string Photo => _photos.Count == 0 ? "" : _photos[_photo];
        [DataSourceProperty] public string PhotoText => _photos.Count == 0 ? "" : $"Photo {_photo + 1} of {_photos.Count}";
        [DataSourceProperty] public bool HasPhotos => _photos.Count > 0;
        [DataSourceProperty] public bool CanTurn => _photos.Count > 1;
        [DataSourceProperty] public MBBindingList<PickerItemVM> Items { get; } = new MBBindingList<PickerItemVM>();
        public void ExecuteToggle() => IsOpen = !IsOpen;
        private void Turn(int d) { if (_photos.Count == 0) return; _photo = (_photo + d + _photos.Count) % _photos.Count; OnPropertyChanged("Photo"); OnPropertyChanged("PhotoText"); }
        public void ExecutePrevious() => Turn(-1);
        public void ExecuteNext() => Turn(1);
        public void ExecuteBackToOriginal() => FaceScreen.Show(Now?.Head);
        public void ExecuteSave() { Saved = FaceScreen.SaveSame(); Fill(); }
        public void ExecuteSaveNew() { Saved = FaceScreen.Save(); Fill(); }
        public void ExecuteRename()
        {
            var m = Now; if (m == null) return;
            InformationManager.ShowTextInquiry(new TextInquiryData("Rename", "New name for " + m.Label + ":", true, true, "Rename", "Cancel", s => DoRename(m, s), null, false, s => Tuple.Create(Manage.NameProblem(s) == null, Manage.NameProblem(s) ?? ""), "", m.Label.StartsWith(m.Name + " - ") ? m.Label.Substring(m.Name.Length + 3) : m.Label));
        }
        internal void DoRename(Model m, string s) { try { Manage.Rename(m, s); Saved = "Renamed to " + Models.Find(m.Id)?.Label + "."; } catch (Exception e) { Saved = "Not renamed: " + e.Message; } Fill(); }
        public void ExecuteDelete()
        {
            var m = Now; if (m == null) return; var n = Manage.On(m).Count;
            InformationManager.ShowInquiry(new InquiryData("Delete " + m.Label + "?", "It goes to the Windows Recycle Bin, so you can still bring it back from there. The photos stay." + (n > 0 ? $"\n\nThis is a generated face: the {n} version{(n > 1 ? "s" : "")} you saved on it go{(n > 1 ? "" : "es")} with it." : ""), true, true, "Delete", "Cancel", () => DoDelete(m), null));
        }
        internal void DoDelete(Model m)
        {
            var f = Manage.IsFemale(m); if (Models.All.Count(x => x.Built && x.Id != m.Id && !Manage.On(m).Contains(x)) == 0) { Saved = "This is the last model, so it stays."; return; }
            var bad = Manage.Recycle(m); if (bad != null) { Saved = "Not deleted: " + bad; Fill(); return; }
            var next = Models.Find(m.Look != null ? m.Head : null) ?? Models.All.Where(x => x.Built).OrderBy(x => x.Name == m.Name ? 0 : Manage.IsFemale(x) == f ? 1 : 2).First(); FaceScreen.Show(next.Id);
        }
    }

    public class PickerItemVM : ViewModel
    {
        private readonly Model _m; private readonly bool _on;
        internal PickerItemVM(Model m, bool on) { _m = m; _on = on; }
        [DataSourceProperty] public string Text => (_on ? "> " : "") + _m.Label + (_m.Built ? "" : " (not built yet)");
        [DataSourceProperty] public bool CanPick => _m.Built;
        public void ExecutePick() { if (_m.Built) FaceScreen.Show(_m.Id); }
    }
}
