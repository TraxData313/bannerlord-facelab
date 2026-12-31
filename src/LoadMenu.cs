using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using SandBox.GauntletUI;
using SandBox.ViewModelCollection.SaveLoad;
using TaleWorlds.Core;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>The picture of the player's character in the menus for loading and saving. The game writes it into the head of the save file, at a moment when everybody has their own look back (WearBehavior.TakeOff), and with the number of the head, which changes with every new model.
    /// So the face goes beside it, under a name of its own, and is put into the picture while the menu is open. Without FaceLab, or without the model, the menu shows the own look as always. Saves from before have no such entry and stay as they are until they are saved again.</summary>
    internal static class LoadMenu
    {
        private const string Key = "FaceLab_hero"; private const int Head = 4, Look = 11;
        private static ConditionalWeakTable<SavedGameVM, object> _done = new ConditionalWeakTable<SavedGameVM, object>(); private static FieldInfo _source; private static bool _off;

        internal static void Write(List<KeyValuePair<string, string>> save, string race, string look) { save.RemoveAll(x => x.Key == Key); save.Add(new KeyValuePair<string, string>(Key, race + "|" + look)); }

        /// <summary>The game's line for the picture with another head and look, or null when something in it is not as expected.</summary>
        internal static string With(string code, string face, Func<string, int> number)
        {
            var i = (face ?? "").IndexOf('|'); if (i <= 0 || string.IsNullOrEmpty(code)) return null; var c = code.Split('|'); if (c[0] != "4" || c.Length <= Look || !int.TryParse(c[Head], out _) || !c[Look].StartsWith("<BodyProperties")) return null;
            var n = number(face.Substring(0, i)); var look = face.Substring(i + 1); if (n < 0 || look.Contains("|") || !BodyProperties.FromString(look, out _)) return null; c[Head] = n.ToString(); c[Look] = look; return string.Join("|", c);
        }

        internal static void Tick()
        {
            if (_off || !(ScreenManager.TopScreen is GauntletSaveLoadScreen s)) return;
            try
            {
                _source = _source ?? typeof(GauntletSaveLoadScreen).GetField("_dataSource", BindingFlags.Instance | BindingFlags.NonPublic); if (!(_source?.GetValue(s) is SaveLoadVM vm) || vm.SaveGroups == null) return;
                foreach (var g in vm.SaveGroups) foreach (var x in g.SavedGamesList)
                {
                    if (_done.TryGetValue(x, out _)) continue; _done.Add(x, null); if (x.Save?.MetaData == null || !x.Save.MetaData.TryGetValue(Key, out var face)) continue;
                    var code = With(x.MainHeroVisualCode, face, Number); if (code != null) x.MainHeroVisualCode = code;
                }
            }
            catch (Exception e) { _off = true; Setup.Log("faces in the load menu: " + e); }
        }
        /// <summary>For the self-test: chooses a save in the open menu and says what its picture shows.</summary>
        internal static string Pick(string name) { var vm = (SaveLoadVM)_source.GetValue(ScreenManager.TopScreen); foreach (var g in vm.SaveGroups) foreach (var x in g.SavedGamesList) if (x.Save.Name == name) { x.ExecuteSelection(); var c = x.MainHeroVisualCode.Split('|'); return c.Length > Look ? "head " + Foreign.Races[int.Parse(c[Head])] + ", " + c[Look].Substring(0, 60) : "no picture"; } return "NOT THERE"; }
        /// <summary>The number the head has today. When only the older skin is gone, the model itself.</summary>
        private static int Number(string race) { var n = Foreign.Race(race); return n >= 0 ? n : Foreign.Race(Older.Model(race)); }
    }
}
