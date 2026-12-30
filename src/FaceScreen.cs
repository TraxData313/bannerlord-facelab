using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SandBox.GauntletUI.Map;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.CustomBattle;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>Customize final appearance: the game's own face screen with our tabs and photos around it. From the main menu it runs on top of Custom Battle (no campaign, no save) and leaves back to FaceLab, which then stays on top of it too, so it can show characters live. In a campaign it opens over the map.
    /// Its Done button is called Save here and writes into the model.</summary>
    internal static class FaceScreen
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; private const float MinAge = Models.MinAge;
        private static Model _want; private static bool _fresh, _session, _map, _changed; private static float _age; private static object _ready; private static string _opened; private static Action<BodyProperties> _give; private static Action _after;
        internal static Model Shown { get; private set; } internal static PickerVM Picker { get; private set; } internal static GauntletLayer Layer { get; private set; } internal static bool InCampaign => _map; internal static string Whom { get; private set; }
        internal static bool Open => ScreenManager.TopScreen is IFaceGeneratorScreen;
        internal static object View => ScreenManager.TopScreen?.GetType().GetField("_facegenLayer", F)?.GetValue(ScreenManager.TopScreen);
        internal static FaceGenVM Sliders(object v) => v?.GetType().GetProperty("DataSource", F)?.GetValue(v) as FaceGenVM;
        internal static BodyProperties Current(object v) { var g = v.GetType().GetProperty("BodyGen", F).GetValue(v); return (BodyProperties)g.GetType().GetField("CurrentBodyProperties", F).GetValue(g); }
        internal static bool Changed { get { var v = View; return v != null && _ready == v && (_changed || Current(v).ToString() != _opened); } }

        /// <summary>Opens a model from the main menu. fresh: with the look the method made, without what was changed here.</summary>
        internal static void Show(Model m, bool fresh = false) { if (m == null) return; _want = m; _fresh = fresh; _session = true; _map = _end = false; if (Game.Current == null) MBGameManager.StartNewGame(new LiveGame()); }

        /// <summary>Takes the pictures of finished models that have none yet, 1 after the other, and comes back to the same page. A key or a mouse button stops it after the current one.</summary>
        internal static void TakePictures() { var m = PictureNext(); if (m == null) return; _back = HomeScreen.Person; _auto = true; _took = new List<string>(); Try(m); }
        private static List<string> _took; private static void Try(Model m) { _tries.TryGetValue(m.Folder, out var n); _tries[m.Folder] = n + 1; _took.Add(m.Label); Show(m); }
        private static bool _auto; private static string _back; private static readonly Dictionary<string, int> _tries = new Dictionary<string, int>();
        internal static bool TakingPictures => _auto;
        /// <summary>The next model without a picture from the game. One that failed twice is left alone.</summary>
        internal static Model PictureNext() => Models.All.FirstOrDefault(m => (!_tries.TryGetValue(m.Folder, out var n) || n < 2) && !Snap.Files.Take(1).Concat(new[] { "picture.jpg" /* came with a shared model */ }).Any(x => System.IO.File.Exists(System.IO.Path.Combine(m.Folder, x))));
        private static void Auto()
        {
            if (Snap.Running || _ready == null || _ready != View) return; 
            Snap.Start(View, Shown.Folder, () => { var next = Idle.Seconds < 2 ? null : PictureNext(); if (next != null) Try(next); else Close(); }, true);
        }

        /// <summary>FaceLab from the main menu, with the game's characters and clothes loaded.</summary>
        internal static bool Loaded => _session && Game.Current != null; internal static bool FromMenu => _session; private static bool _end;
        /// <summary>Loads them. FaceLab opens again by itself, at the same model.</summary>
        internal static void LoadLive() { if (_session || Game.Current != null) return; _want = null; _session = true; _map = _end = false; MBGameManager.StartNewGame(new LiveGame()); }
        /// <summary>Closes FaceLab: back to the main menu.</summary>
        internal static void End() { _want = null; _end = true; }
        /// <summary>The character a model is shown on: its own one from facelab_models.xml. Big mods can delete all characters they don't know, or bring other clothes: then anybody of the game who is dressed. Null: it can't be shown, and setup.log says why.</summary>
        private static BasicCharacterObject Template(Model m)
        {
            bool Dressed(BasicCharacterObject x) { try { return x?.Equipment != null && x.Equipment[EquipmentIndex.Body].Item != null; } catch (Exception) { return false; } }
            var own = Game.Current.ObjectManager.GetObject<BasicCharacterObject>("model_" + m.Race); var races = Foreign.Races; var known = Foreign.Race(m.Race) >= 0; if (known && Dressed(own)) return own;
            var all = Game.Current.ObjectManager.GetObjectTypeList<BasicCharacterObject>(); var other = !known ? null : all.FirstOrDefault(x => x.Race == 0 && x.IsFemale == m.Female && Dressed(x)) ?? all.FirstOrDefault(x => x.Race == 0 && Dressed(x)) ?? all.FirstOrDefault(Dressed);
            Setup.Log($"{m.Race}: {(known ? "the head is there" : "THE HEAD IS MISSING")} ({races.Length} heads), {(own == null ? "its character is missing" : Dressed(own) ? "its character is there" : "its character has no clothes")} ({all.Count} characters), shown on {other?.StringId ?? "nobody"}. Mods: {string.Join(", ", TaleWorlds.Engine.Utilities.GetModulesNames())}");
            if (!known) HomeScreen.Say = m.Label + " can't be shown: another mod removed the heads of FaceLab. Move FaceLab to the very end of the list in the launcher and start the game again. More is in " + System.IO.Path.Combine(Paths.Logs, "setup.log");
            else if (other == null) HomeScreen.Say = m.Label + " can't be shown here, probably because of another mod. The reason is in " + System.IO.Path.Combine(Paths.Logs, "setup.log"); return other;
        }
        /// <summary>Says and logs why the final appearance didn't open.</summary>
        private static void Failed(Model m, string why) { Setup.Log($"{m?.Race}: the final appearance didn't open: {why}"); HomeScreen.Say = (m?.Label ?? "This model") + " can't be shown here, probably because of another mod. The reason is in " + System.IO.Path.Combine(Paths.Logs, "setup.log"); }
        /// <summary>A model as 1 text for FaceLabCharacterWidget: race, sex, clothes, look.</summary>
        internal static string Describe(Model m)
        {
            if (!Loaded || m == null || !Models.Values(m, out var p)) return ""; var c = Template(m); if (c == null) return ""; var race = Foreign.Race(m.Race);
            var e = c.Equipment.Clone(false); for (var i = 0; i < 12; i++) if (i < 6 || i > 9) e[(EquipmentIndex)i] = EquipmentElement.Invalid; return string.Join("\n", race, m.Female ? 1 : 0, e.CalculateEquipmentCode(), Models.Grown(p).ToString());
        }

        /// <summary>Opens a model for somebody in a campaign, over the map. give: what else happens with a saved look; after: when the screen is closed.</summary>
        internal static void ShowFor(string whom, BasicCharacterObject c, Model m, BodyProperties p, Action<BodyProperties> give, Action after)
        {
            if (Open) return; if (!Sleep()) { InformationManager.DisplayMessage(new InformationMessage("Please open the encyclopedia from the map for this.")); after?.Invoke(); return; }
            try { var s = ViewCreator.CreateMBFaceGeneratorScreen(Models.Character(m, c, Models.Grown(p), Pressed)); Shown = m; Whom = whom; _give = give; _after = after; _map = true; _changed = _fresh = false; _age = Models.Grown(p).Age; ScreenManager.PushScreen(s); } catch (Exception) { Wake(); throw; }
        }

        // The bar at the bottom of the map listens for its own keys (clan, party, inventory...) on whatever screen is on top while one of those panels is open below. The face screen doesn't know these keys, and the game crashes.
        // So the bar gets no panels to look after while the face screen is open: it then sleeps, the same way as when the face screen is opened from the map
        private static readonly FieldInfo Panels = typeof(GauntletMapBarGlobalLayer).GetField("_mapNavigationHandler", F); private static object _bar, _panels;
        private static bool Sleep()
        {
            Wake(); var all = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as System.Collections.IEnumerable; _bar = all?.OfType<GauntletMapBarGlobalLayer>().FirstOrDefault();
            if (_bar == null || Panels == null) { _bar = null; return ScreenManager.TopScreen is SandBox.View.Map.MapScreen; }
            _panels = Panels.GetValue(_bar); Panels.SetValue(_bar, null); return true;
        }
        private static void Wake() { if (_bar != null && Panels.GetValue(_bar) == null) Panels.SetValue(_bar, _panels); _bar = _panels = null; }

        // the game calls this when Save (its Done button) is pressed. Right after it, it throws the character away and closes the screen. The character is kept for the pictures, and the screen closes after them
        private static void Pressed(BodyProperties p) { if (!Snap.Running) Write(p); Hide(); }
        private static void Saved() { if (!Snap.Running) Snap.Start(View, Shown.Folder, Close); }
        private static void Write(BodyProperties p)
        {
            if (!Changed) { HomeScreen.Say = "Nothing was changed."; if (_map) _give?.Invoke(p); return; }
            try { Models.SaveLook(Shown.Folder, ToSave(p)); Shown = Models.Find(Shown.Id) ?? Shown; HomeScreen.Say = "Saved in " + Shown.Label + "."; _opened = p.ToString(); _changed = _fresh = false; _age = p.Age; } catch (Exception e) { HomeScreen.Say = "Not saved: " + e.Message; InformationManager.DisplayMessage(new InformationMessage(HomeScreen.Say)); }
            if (_map) _give?.Invoke(p);
        }
        internal static BodyProperties ToSave(BodyProperties p) => Models.ToSave(Shown, p, _age, _fresh);
        internal static void SaveNow() { var v = View; if (v != null) Write(Current(v)); }

        /// <summary>A new model has no picture from the game yet. Its first visit here takes it on the way out, for the lists.</summary>
        private static bool NoPicture { get { try { return !InCampaign && View != null && !System.IO.File.Exists(System.IO.Path.Combine(Shown.Folder, Snap.Files[0])); } catch (Exception) { return false; } } }

        /// <summary>Asks first when there are touches that are not saved.</summary>
        internal static void Ask(Action go)
        {
            if (Snap.Running) return; if (!Changed) { if (NoPicture) Snap.Start(View, Shown.Folder, go); else go(); return; }
            if (InformationManager.IsAnyInquiryActive()) return; InformationManager.ShowInquiry(new InquiryData("Save this appearance?", $"You changed {Shown.Label}. Without saving, the changes are lost.", true, true, "Save", "Don't save", () => { SaveNow(); Snap.Start(View, Shown.Folder, go); }, go));
        }
        // The arrow and the Escape key. The game throws the character away right after this, also the one it is just redrawing after a slider was moved, and crashes if the screen then stays open.
        // So while the question is open, all of that is hidden from it for this 1 moment and put back in the next frame
        private static readonly string[] Parts = { "_visualToShow", "_nextVisualToShow", "_visualsBeingPrepared", "_refreshCharacterEntityNextFrame" }; private static object[] _kept; private static object _keptOf;
        private static void Cancelled()
        {
            if (Snap.Running) { Hide(); return; } if (!Changed && !NoPicture) { Close(); return; }
            Hide(); if (!InformationManager.IsAnyInquiryActive()) Ask(Close);
        }
        private static void Hide()
        {
            var v = View; if (v != null && _kept == null) { _kept = Parts.Select(x => v.GetType().GetField(x, F).GetValue(v)).ToArray(); _keptOf = v; foreach (var x in Parts) { var f = v.GetType().GetField(x, F); f.SetValue(v, f.FieldType == typeof(bool) ? false : x == "_visualsBeingPrepared" ? Activator.CreateInstance(f.FieldType) : null); } }
        }
        private static void PutBack() { if (_kept == null) return; var v = View; if (v != null && v == _keptOf) for (var i = 0; i < Parts.Length; i++) { var f = v.GetType().GetField(Parts[i], F); f.SetValue(v, _kept[i] is bool b ? b || (bool)f.GetValue(v) : _kept[i]); } _kept = null; _keptOf = null; }
        private static void Close() { if (Open) ScreenManager.PopScreen(); }

        /// <summary>Back to the page of the model.</summary>
        internal static void Leave() => Ask(Close);

        internal static void Tick()
        {
            if (Game.Current == null) { Wake(); return; } PutBack(); Snap.Tick();
            if (_map) { if (Open) Prepare(); else { _map = false; _ready = null; Wake(); if (!(ScreenManager.TopScreen is SandBox.View.Map.MapScreen)) LoadingWindow.DisableGlobalLoadingWindow(); /* the inventory would keep the loading picture forever */ var a = _after; _after = null; a?.Invoke(); } return; }
            if (!_session) return;
            if (Open) { if (_want != null) { ScreenManager.PopScreen(); return; } Prepare(); if (_auto) Auto(); return; }
            if (ScreenManager.TopScreen is HomeScreen) { if (_want != null || _end) ScreenManager.PopScreen(); return; }
            if (!(ScreenManager.TopScreen is CustomBattleScreen)) return;
            if (_end) { _end = _session = false; Game.Current.GameStateManager.PopState(); return; }
            var m = _want; _want = null; BasicCharacterObject c = null;
            if (m != null && Models.Values(m, out var p, _fresh)) { c = Models.Character(m, Template(m), Models.Grown(p), Pressed); } else if (m != null) Failed(m, "its version.json can't be read");
            if (c != null) { Shown = m; Whom = null; _age = c.Age; _changed = _fresh && m.Look != null; HomeScreen.Person = m.Id; try { Foreign.Calm(); ScreenManager.PushScreen(ViewCreator.CreateMBFaceGeneratorScreen(c)); if (!Open) Setup.Log(m.Race + ": instead of the face screen of the game there is " + ScreenManager.TopScreen?.GetType().FullName); } catch (Exception e) { Failed(m, e.ToString()); while (ScreenManager.TopScreen != null && !(ScreenManager.TopScreen is CustomBattleScreen)) ScreenManager.PopScreen(); } }
            else { if (_auto) { _auto = false; HomeScreen.Person = _back; HomeScreen.Say = (_took.Count == 1 ? _took[0] + " is" : $"{_took.Count} models are") + " finished, with pictures from the game."; } ScreenManager.PushScreen(new HomeScreen()); LoadingWindow.DisableGlobalLoadingWindow(); /* Custom Battle would only do it once it is on top for a while */ }
        }

        // real people: always clothed here, without weapons and helmet (it would hide the hair), never younger than MinAge (below that the game swaps in its own child heads)
        // The clothes button switches between the outfit and simple clothes with an open neck, so the join between our head and the body of the game can be seen, and the shape of the body. Not the underwear of the game: the faces are of real people
        internal static bool Thin; private static Equipment _outfit; internal static string[] ThinBody, ThinWoman = { "laced_dress", "light_tunic" }, ThinMan = { "bandit_envelope_dress_v2", "light_tunic" }, ThinLeg = { "leather_shoes", "strapped_shoes" };
        private static EquipmentElement ThinItem(EquipmentIndex i) { var o = (i == EquipmentIndex.Body ? ThinBody ?? (Shown.Female ? ThinWoman : ThinMan) : i == EquipmentIndex.Leg ? ThinLeg : new string[0]).Select(x => Game.Current.ObjectManager.GetObject<ItemObject>(x)).FirstOrDefault(x => x != null); return o != null ? new EquipmentElement(o) : i == EquipmentIndex.Body || i == EquipmentIndex.Leg ? _outfit[i] : EquipmentElement.Invalid; }
        private static void Prepare()
        {
            var v = View; var vm = Sliders(v); var dressed = v?.GetType().GetField("IsDressed", F); if (vm == null || dressed == null) { Failed(Shown, $"the face screen {ScreenManager.TopScreen?.GetType().FullName} with {v?.GetType().FullName ?? "nothing"} in it isn't the one FaceLab knows"); ScreenManager.PopScreen(); return; }
            var first = _ready != v;
            var worn = v.GetType().GetField("_dressedEquipment", F)?.GetValue(v) as Equipment; if (first && worn != null) { for (var i = 0; i < 6; i++) worn[(EquipmentIndex)i] = EquipmentElement.Invalid; _outfit = worn.Clone(false); Thin = false; }
            var press = !first && vm.IsDressed && worn != null; if (press) { Thin = !Thin; for (var i = 6; i < 10; i++) worn[(EquipmentIndex)i] = Thin ? ThinItem((EquipmentIndex)i) : _outfit[(EquipmentIndex)i]; }
            if (first || press || !(bool)dressed.GetValue(v)) { dressed.SetValue(v, true); (v as IFaceGeneratorHandler)?.RefreshCharacterEntity(); }
            if (vm.IsDressed) vm.IsDressed = false;      // the clothes button of the game then always means "dress", so a press can be seen here
            foreach (var p in vm.BodyProperties) if (p.KeyNo == -11 && p.Min < MinAge) p.Min = MinAge;
            if (!first) return;
            _ready = v; vm.ClothHint = new TaleWorlds.Core.ViewModelCollection.Information.HintViewModel(new TaleWorlds.Localization.TextObject("{=!}Outfit or simple clothes, to see the neck and the shape of the body")); vm.CanChangeRace = false; vm.CanChangeGender = false; vm.Tab = 1; vm.DoneBtnLbl = "Save";
            var no = v.GetType().GetField("_negativeAction", F); no?.SetValue(v, Delegate.CreateDelegate(no.FieldType, typeof(FaceScreen).GetMethod(nameof(Cancelled), BindingFlags.Static | BindingFlags.NonPublic)));
            var yes = v.GetType().GetField("_affirmativeAction", F); yes?.SetValue(v, Delegate.CreateDelegate(yes.FieldType, typeof(FaceScreen).GetMethod(nameof(Saved), BindingFlags.Static | BindingFlags.NonPublic)));
            // the game has an age slider but only builds it in its debug mode: switch that on for this one rebuild of the sliders
            var dbg = typeof(FaceGenVM).GetField("_showDebugValues", F); if (dbg != null) { dbg.SetValue(vm, true); try { vm.Refresh(true); } finally { dbg.SetValue(vm, false); } foreach (var p in vm.BodyProperties) if (p.KeyNo == -11) p.Min = MinAge; }
            if (vm.EyebrowTypes != null) vm.EyebrowTypes.Max = 0;      // the photo skin already has the person's own eyebrows: the game's strips would sit on top as a 2nd pair
            _opened = Current(v).ToString(); Picker = new PickerVM(); Layer = new GauntletLayer("FaceLabPicker", 20); Layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Mouse); /* false: never ask for a visible cursor here. The face screen hides and pins it during a drag, and a 2nd layer asking for it makes the drag jump */ Layer.LoadMovie("FaceLabPicker", Picker); ScreenManager.TopScreen.AddLayer(Layer);
        }
    }

    /// <summary>The tabs above the face screen and the panel on its left.</summary>
    public class PickerVM : ViewModel
    {
        private bool _open; private readonly List<string> _photos; private int _photo; private string _said = "";
        internal PickerVM() { _photos = Now.Face.Photos(); if (!FaceScreen.InCampaign) foreach (var m in Models.All) { var x = m; Items.Add(RowVM.Of(m.Face, m.Female ? "woman" : "man", m.Id == Now.Id, () => Go(x))); } }
        [DataSourceProperty] public string Accent => Tint.Accent(Now.Female); [DataSourceProperty] public string Light => Tint.Light(Now.Female);
        private static Model Now => FaceScreen.Shown;
        [DataSourceProperty] public bool HasTabs => !FaceScreen.InCampaign;
        [DataSourceProperty] public string Title => FaceScreen.InCampaign ? "Final appearance of " + FaceScreen.Whom : "Customize final appearance";
        [DataSourceProperty] public string Current => Now.Label + (HasTabs ? IsOpen ? "   ^" : "   v" : "");
        [DataSourceProperty] public bool IsOpen { get => _open; set { if (value != _open) { _open = value; OnPropertyChangedWithValue(value, "IsOpen"); OnPropertyChanged("Current"); } } }
        [DataSourceProperty] public string Hint => "Hair, beard, body, height, age, voice and face, all with the controls on the right. " + (FaceScreen.InCampaign ? $"Save keeps it in the model {Now.Label} and on {FaceScreen.Whom}." : "Save keeps everything in this model.");
        [DataSourceProperty] public string Said { get => _said; set { if (value != _said) { _said = value; OnPropertyChangedWithValue(value, "Said"); } } }
        [DataSourceProperty] public string Photo => _photos.Count == 0 ? "" : Thumbs.Of(_photos[_photo]) is var t && t != "?" ? t : "";
        [DataSourceProperty] public string PhotoText => _photos.Count == 0 ? "" : $"Photo {_photo + 1} of {_photos.Count}";
        [DataSourceProperty] public bool HasPhotos => _photos.Count > 0; [DataSourceProperty] public bool CanTurn => _photos.Count > 1;
        [DataSourceProperty] public string PathText => "The model is here:\n" + Now.Id;
        [DataSourceProperty] public MBBindingList<RowVM> Items { get; } = new MBBindingList<RowVM>();
        internal void Tick() { if (_shown != Photo) { _shown = Photo; OnPropertyChanged("Photo"); } } private string _shown;
        public void ExecuteToggle() { if (HasTabs) IsOpen = !IsOpen; }
        private void Turn(int d) { if (_photos.Count == 0) return; _photo = (_photo + d + _photos.Count) % _photos.Count; OnPropertyChanged("Photo"); OnPropertyChanged("PhotoText"); }
        public void ExecutePrevious() => Turn(-1); public void ExecuteNext() => Turn(1);
        internal void Go(Model m) { IsOpen = false; if (m.Id != Now.Id) FaceScreen.Ask(() => FaceScreen.Show(Models.Find(m.Id))); }
        [DataSourceProperty] public string BackText => "<   Back to " + Now.Label; public void ExecuteBack() => FaceScreen.Leave();
        public void ExecuteFresh() => InformationManager.ShowInquiry(new InquiryData("Go back to the first appearance?", $"{Now.Label} is shown again the way it came out of the photos. It is only kept when you press Save.", true, true, "Show it", "Cancel", () => FaceScreen.Show(Now, true), null));
        public void ExecuteCopy() => InformationManager.ShowTextInquiry(new TextInquiryData("Save as a copy", $"A new model with the same photos, the same head and what you see now. {Now.Label} stays as it was last saved.", true, true, "Save the copy", "Cancel", Copy, null, false, s => Tuple.Create(Face.NameProblem(s) == null, Face.NameProblem(s) ?? ""), "", Now.Face.NextName()));
        internal void Copy(string s)
        {
            var v = FaceScreen.View; if (v == null || Face.NameProblem(s) != null) return;
            try { var f = Models.Copy(Now, s, FaceScreen.ToSave(FaceScreen.Current(v))); Models.Load(); FaceScreen.Show(Models.Find(f.Folder)); } catch (Exception e) { Said = "Not copied: " + e.Message; }
        }
    }
}
