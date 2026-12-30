using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using SandBox.GauntletUI.Encyclopedia;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>The FaceLab button on the encyclopedia page of every person, and the window it opens.</summary>
    internal static class WearScreen
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic; private static GauntletLayer _layer; private static ScreenBase _on; internal static WearVM Vm { get; private set; }

        internal static void PageChanged(EncyclopediaPageChangedEvent e)
        {
            Close(); if (Mission.Current != null || e.NewPage != EncyclopediaPages.Hero) return;
            try
            {
                var view = MapScreen.Instance?.EncyclopediaScreenManager as GauntletMapEncyclopediaView; var data = view?.GetType().GetField("_encyclopediaData", F)?.GetValue(view); var page = data?.GetType().GetField("_activeDatasource", F)?.GetValue(data) as EncyclopediaHeroPageVM; if (!(page?.Obj is Hero h)) return;
                Vm = new WearVM(h); _layer = new GauntletLayer("FaceLabWear", 312); _layer.LoadMovie("FaceLabWear", Vm); _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.MouseButtons | InputUsageMask.MouseWheels); _on = ScreenManager.TopScreen; _on.AddLayer(_layer);
            }
            catch (Exception x) { Setup.Log("encyclopedia button: " + x); Close(); }
        }
        internal static void Close() { if (_layer != null) { try { _on?.RemoveLayer(_layer); } catch (Exception) { } _layer.InputRestrictions.ResetInputRestrictions(); } Vm?.OnFinalize(); _layer = null; _on = null; Vm = null; }
        /// <summary>Opens the same page again, so that the new face shows.</summary>
        internal static void Reload(Hero h) { var m = MapScreen.Instance?.EncyclopediaScreenManager; if (m == null) return; m.CloseEncyclopedia(); Campaign.Current.EncyclopediaManager.GoToLink(h.EncyclopediaLink); }
    }

    public class WearVM : ViewModel
    {
        private readonly Hero _h; private bool _open; private int _at = -1; private string _said = ""; private List<Model> _all = new List<Model>();
        internal WearVM(Hero h) { _h = h; }
        private void Refresh() { foreach (var n in new[] { "IsOpen", "Title", "Picture", "HasPicture", "Said", "CanGive", "CanGiveBack", "IsEmpty", "Hint", "HasAge", "AgeText", "TakesAge" }) OnPropertyChanged(n); }
        [DataSourceProperty] public string Accent => Tint.Accent(_h.IsFemale); [DataSourceProperty] public string Light => Tint.Light(_h.IsFemale);
        [DataSourceProperty] public string ButtonText => "FaceLab"; [DataSourceProperty] public bool IsOpen => _open; [DataSourceProperty] public string Title => "A model for " + _h.Name; [DataSourceProperty] public string Said => _said;
        [DataSourceProperty] public MBBindingList<RowVM> Rows { get; } = new MBBindingList<RowVM>(); [DataSourceProperty] public bool IsEmpty => _all.Count == 0; private Model At => _at >= 0 && _at < _all.Count ? _all[_at] : null;
        [DataSourceProperty] public string Hint => WearBehavior.Problem(_h) ?? (IsEmpty ? $"There are no finished {(_h.IsFemale ? "women" : "men")} yet. Make 1 with FaceLab in the main menu." : WearBehavior.Now?.Missing(_h) == true ? "The model given before is not in the game any more, so the own look shows." : "A model is the whole look: face, hair, body, height and voice. " + "The save keeps everybody's own look, so you can go back at any time.");
        [DataSourceProperty] public string Picture { get { try { if (At == null) return ""; var g = Path.Combine(At.Folder, Snap.Files[0]); if (File.Exists(g)) return g; var s = JArray.Parse(File.ReadAllText(Path.Combine(At.Folder, "stages.json"))); var f = Path.GetFullPath(Path.Combine(At.Folder, (string)s.Last["pictures"][0]["file"])); return Paths.Inside(f, At.Folder) && File.Exists(f) ? f : ""; } catch (Exception) { return ""; } } }
        [DataSourceProperty] public bool HasPicture => Picture != ""; [DataSourceProperty] public bool CanGive => At != null && WearBehavior.Problem(_h) == null; [DataSourceProperty] public bool CanGiveBack => WearBehavior.Now?.Wearing(_h) != null;
        private bool Worn(Model m) => WearBehavior.Now?.Wears(_h, m) == true;
        public void ExecuteOpen() { if (_open) { ExecuteClose(); return; } _open = true; _said = ""; Models.Load(); _all = Models.All.Where(x => x.Female == _h.IsFemale).ToList(); _at = _all.FindIndex(Worn); if (_at < 0 && _all.Count > 0) _at = 0; Fill(); Pick(_at); Refresh(); }
        private void Fill() { Rows.Clear(); for (var i = 0; i < _all.Count; i++) { var n = i; Rows.Add(RowVM.Of(_all[i].Face, Worn(_all[i]) ? "worn now" : "", i == _at, () => Pick(n))); } }
        internal void Pick(int n) { _at = n; _take = At != null && Worn(At) && WearBehavior.Now.TookAge(_h); for (var i = 0; i < Rows.Count; i++) Rows[i].IsOn = i == n; Refresh(); }
        // the age: people keep their own, so that a lord of 40 with children doesn't become 20. Taking over the age of the model is a choice
        private bool _take; private int AgeOf(Model m) => m != null && (m.Face.Age > 0 || Models.OwnAge(m)) && Models.Values(m, out var p) ? (int)Math.Round(p.Age) : 0;
        [DataSourceProperty] public bool HasAge => CanGive && AgeOf(At) > 0; [DataSourceProperty] public bool TakesAge => _take && HasAge;
        [DataSourceProperty] public string AgeText => !HasAge ? "" : TakesAge ? $"Becomes {AgeOf(At)} years old, like the model. Also counts for children and dying of old age" : $"Keeps their own age. Press to make them {AgeOf(At)}, like the model";
        public void ExecuteAge() { if (!HasAge) return; _take = !_take; Refresh(); }
        internal List<Model> All => _all;
        public void ExecuteClose() { _open = false; Refresh(); }
        public void ExecuteGive() { if (!CanGive) return; _said = WearBehavior.Now?.Give(_h, At, null, TakesAge) ?? ""; if (_said == "") WearScreen.Reload(_h); else Refresh(); }
        public void ExecuteGiveBack() { _said = WearBehavior.Now?.GiveBack(_h) ?? ""; if (_said == "") WearScreen.Reload(_h); else Refresh(); }
        /// <summary>The final appearance, here in the campaign: starts from what this person looks like now when they wear the model, else from the model.</summary>
        public void ExecuteTouch()
        {
            var m = At; var h = _h; if (!CanGive || !Models.Values(m, out var p)) return; if (Worn(m) && WearBehavior.Now?.Missing(h) != true) p = h.BodyProperties; else if (!TakesAge) p = Models.Aged(p, h.Age);
            MapScreen.Instance?.EncyclopediaScreenManager?.CloseEncyclopedia(); FaceScreen.ShowFor(h.Name.ToString(), h.CharacterObject, m, p, x => { var e = WearBehavior.Now?.Give(h, Models.Find(m.Id) ?? m, x); if (e != null) InformationManager.DisplayMessage(new InformationMessage(e)); }, () => Campaign.Current?.EncyclopediaManager.GoToLink(h.EncyclopediaLink));
        }
    }
}
