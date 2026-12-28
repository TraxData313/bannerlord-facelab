using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Newtonsoft.Json.Linq;
using TaleWorlds.Library;

namespace FaceLabClone
{
    /// <summary>The lashes of method v5.2 for a woman that was built before it, without a new build (generator\lib\lashes.py). Only when the player asks for it. What was there stays beside the head, so it can be taken back.</summary>
    internal static class Lashes
    {
        internal static bool Can => File.Exists(Paths.Python); private static string Before(Head h) => Path.Combine(h.Folder, "lashes_before.npz");
        /// <summary>Methods from v5.2 on make them by themselves. "lashes" in version.json: added later, or found to be there already.</summary>
        internal static bool Has(Head h) => (bool?)h.Info["lashes"] == true || Regex.Match(h.Text("method"), @"^v(\d+)\.(\d+)") is Match m && m.Success && int.Parse(m.Groups[1].Value) * 1000 + int.Parse(m.Groups[2].Value) >= 5002;
        internal static bool Added(Head h) => (bool?)h.Info["lashes"] == true && File.Exists(Before(h));
        /// <summary>Runs beside the game. True = the head is another one now.</summary>
        internal static bool Change(Head h, bool add)
        {
            var f = Path.Combine(h.Folder, "head.tpac"); var e = Builder.Env(); e["FACELAB_PREP"] = Paths.FromGame; string last; int code;
            using (var p = new Proc(Paths.Python, new[] { "-u", Path.Combine(Paths.Generator, "lib", "lashes.py"), add ? "add" : "remove", f }, Path.Combine(Paths.Logs, "lashes.log"), e, Paths.Generator))
            {
                for (var t = 0; !p.Exited; t++) { if (!Work.Say(add ? "Setting the lashes on the edge of the lids" : "Putting the old lashes back", Math.Min(.95f, t / 80f)) || t > 1200) { p.Stop(); throw new ShareError("Stopped. The model is as it was."); } Thread.Sleep(100); }
                code = p.Wait(); last = p.Last;
            }
            Setup.Log("lashes " + h.Of.Name + ": " + last); if (code != 0) throw new ShareError("The lashes of this model can't be changed, so it is as it was. " + last); if (!add && last.StartsWith("nothing")) throw new ShareError("The old lashes of this model aren't there any more.");
            var v = Path.Combine(h.Folder, "version.json"); var j = JObject.Parse(File.ReadAllText(v)); if (add) j["lashes"] = true; else j.Remove("lashes"); File.WriteAllText(v, j.ToString()); if (last.StartsWith("already")) return false;
            foreach (var s in Snap.Files) try { File.Delete(Path.Combine(h.Folder, s)); } catch (Exception) { } return true;      // FaceLab takes new pictures by itself after the restart
        }
    }

    public partial class HomeVM
    {
        private bool OldLashes => HasHead && _face.Female && Lashes.Can && !Lashes.Has(Head); private bool AddedLashes => HasHead && _face.Female && Lashes.Can && Lashes.Added(Head);
        [DataSourceProperty] public bool HasLashes => OldLashes || AddedLashes; [DataSourceProperty] public bool CanLashes => HasLashes && !Work.Running; [DataSourceProperty] public string LashesButton => AddedLashes ? "Old lashes back" : "New lashes";
        [DataSourceProperty] public string LashesText => AddedLashes ? "This model has the new lashes." : OldLashes ? "The lashes start right at the eye, like on new models. Takes a few seconds, and you can undo it." : "";
        public void ExecuteLashes()
        {
            if (!CanLashes) return; var f = _face; var h = Head; var add = OldLashes;
            Working(add ? "New lashes for " + f.Name : "The old lashes of " + f.Name, () =>
            {
                var other = Lashes.Change(h, add); return () =>
                {
                    Installer.Sync(); Models.Load(); Load(); var wait = other && WaitsForRestart;
                    Sheet("done", !other ? f.Name + " has them already" : add ? f.Name + " has new lashes" : f.Name + " has the old lashes again", !other ? "The lashes of this model already start right at the eye. Nothing was changed." : "1 restart of the game is needed to see them, because the game reads heads only while it starts." + (add ? $"\n\nIf you don't like them, press \"Old lashes back\" on the page of {f.Name}." : ""), "", wait ? RestartButton : "", () => { RestartOrWait(); _yes = RestartButton; Refresh(); }); Refresh();
                };
            });
        }
    }
}
