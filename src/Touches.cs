using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Newtonsoft.Json.Linq;
using TaleWorlds.Library;

namespace FaceLabClone
{
    /// <summary>1 improvement of a newer method for a model that was built before it, without a new build (a script in generator\lib). Only when the player asks for it. What was there stays beside the head, so it can be taken back.</summary>
    internal class Touch
    {
        internal static readonly Touch Lashes = new Touch { Key = "lashes", Script = "lashes.py", Before = "lashes_before.npz", Since = 5002, Women = true, Doing = "Setting the lashes on the edge of the lids", Undoing = "Putting the old lashes back" },
            Eyes = new Touch { Key = "eyes", Script = "gaze.py", Before = "eyes_before.npz", Since = 5003, Doing = "Straightening the eyes", Undoing = "Putting the old eyes back" };
        internal string Key, Script, Before, Doing, Undoing; internal int Since; internal bool Women;

        /// <summary>Methods from "Since" on (5002 = v5.2) do it by themselves. The key in version.json: added later, or found to be there already.</summary>
        internal bool Has(Head h) => (bool?)h.Info[Key] == true || Regex.Match(h.Text("method"), @"^v(\d+)\.(\d+)") is Match m && m.Success && int.Parse(m.Groups[1].Value) * 1000 + int.Parse(m.Groups[2].Value) >= Since;
        internal bool Added(Head h) => (bool?)h.Info[Key] == true && File.Exists(Path.Combine(h.Folder, Before));
        internal bool For(Head h) => (h.Of.Female || !Women) && File.Exists(Paths.Python);
        /// <summary>Runs beside the game. True = the head is another one now.</summary>
        internal bool Change(Head h, bool add)
        {
            var f = Path.Combine(h.Folder, "head.tpac"); var e = Builder.Env(); e["FACELAB_PREP"] = Paths.FromGame; string last; int code;
            using (var p = new Proc(Paths.Python, new[] { "-u", Path.Combine(Paths.Generator, "lib", Script), add ? "add" : "remove", f }, Path.Combine(Paths.Logs, Key + ".log"), e, Paths.Generator))
            {
                for (var t = 0; !p.Exited; t++) { if (!Work.Say(add ? Doing : Undoing, Math.Min(.95f, t / 80f)) || t > 1200) { p.Stop(); throw new ShareError("Stopped. The model is as it was."); } Thread.Sleep(100); }
                code = p.Wait(); last = p.Last;
            }
            Setup.Log(Key + " " + h.Of.Name + ": " + last); if (code != 0) throw new ShareError($"The {Key} of this model can't be changed, so it is as it was. " + last); if (!add && last.StartsWith("nothing")) throw new ShareError($"The old {Key} of this model aren't there any more.");
            var v = Path.Combine(h.Folder, "version.json"); var j = JObject.Parse(File.ReadAllText(v)); if (add) j[Key] = true; else j.Remove(Key); File.WriteAllText(v, j.ToString()); if (last.StartsWith("already")) return false;
            Older.Follow(h); foreach (var s in Snap.Files) try { File.Delete(Path.Combine(h.Folder, s)); } catch (Exception) { } return true;      // FaceLab takes new pictures by itself after the restart
        }
    }

    public partial class HomeVM
    {
        private bool Old(Touch t) => HasHead && t.For(Head) && !t.Has(Head); private bool Added(Touch t) => HasHead && t.For(Head) && t.Added(Head);
        [DataSourceProperty] public bool HasLashes => Old(Touch.Lashes) || Added(Touch.Lashes); [DataSourceProperty] public bool CanLashes => HasLashes && !Work.Running; [DataSourceProperty] public string LashesButton => Added(Touch.Lashes) ? "Old lashes back" : "New lashes";
        [DataSourceProperty] public string LashesText => Added(Touch.Lashes) ? "This model has the new lashes." : Old(Touch.Lashes) ? "The lashes start right at the eye, like on new models. Takes a few seconds, and you can undo it." : "";
        [DataSourceProperty] public bool HasEyes => Old(Touch.Eyes) || Added(Touch.Eyes); [DataSourceProperty] public bool CanEyes => HasEyes && !Work.Running; [DataSourceProperty] public string EyesButton => Added(Touch.Eyes) ? "Old eyes back" : "Straighten the eyes";
        [DataSourceProperty] public string EyesText => Added(Touch.Eyes) ? "This model has straight eyes." : Old(Touch.Eyes) ? "The eyes no longer look a little crossed, like on new models. Takes a few seconds, and you can undo it." : "";
        public void ExecuteLashes() { if (CanLashes) Do(Touch.Lashes, "New lashes for ", "has new lashes", "The lashes of this model already start right at the eye.", "Old lashes back"); }
        public void ExecuteEyes() { if (CanEyes) Do(Touch.Eyes, "Straight eyes for ", "has straight eyes", "The eyes of this model already look straight.", "Old eyes back"); }
        private void Do(Touch t, string title, string has, string already, string back)
        {
            var f = _face; var h = Head; var add = Old(t);
            Working(add ? title + f.Name : $"The old {t.Key} of {f.Name}", () =>
            {
                var other = t.Change(h, add); return () =>
                {
                    Installer.Sync(); Models.Load(); Load(); var wait = other && WaitsForRestart;
                    Sheet("done", !other ? f.Name + " has them already" : add ? f.Name + " " + has : $"{f.Name} has the old {t.Key} again", !other ? already + " Nothing was changed." : "1 restart of the game is needed to see them, because the game reads heads only while it starts." + (add ? $"\n\nIf you don't like them, press \"{back}\" on the page of {f.Name}." : ""), "", wait ? RestartButton : "", () => { RestartOrWait(); _yes = RestartButton; Refresh(); }); Refresh();
                };
            });
        }
    }
}
