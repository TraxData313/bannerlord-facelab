using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TaleWorlds.Library;

namespace FaceLabClone
{
    internal static partial class Older
    {
        internal static bool Can(Head h) => File.Exists(Paths.Python) && For(h.Of).Length > 0;
        /// <summary>The head somebody of this age wears, of those the running game knows.</summary>
        internal static string Race(string race, float age) { foreach (var a in Ages.Reverse()) if (age >= (a == 65 ? From65 : From45) && Foreign.Race(Id(race, a)) >= 0) return Id(race, a); return race; }
        /// <summary>Runs beside the game. Everything is made in a folder of its own first, so a stop leaves the model as it was.</summary>
        internal static void Make(Head h)
        {
            var part = Of(h) + ".part"; if (Directory.Exists(part)) Directory.Delete(part, true); Directory.CreateDirectory(part);
            try
            {
                var ages = For(h.Of); if (Paths.Free(h.Folder) < 300000000) throw new ShareError("There is not enough free space for this."); Say(.03f); var game = new GamePack(Sharing.Game); var file = Path.Combine(part, "head.facelab");
                ShareFile.Write(file, new List<ShareFile.Source> { new ShareFile.Source { Name = "older", Made = "", Female = h.Of.Female, Head = h.Folder } }, false, "", "", game, null, null, _ => true); var m = ShareFile.Open(file, out _)[0];
                for (var i = 0; i < ages.Length; i++)
                {
                    float at(float x) => .1f + .9f * (i + x) / ages.Length; Say(at(0)); var t = Path.Combine(part, "make" + ages[i]); Directory.CreateDirectory(t); ShareFile.Make(m, t, Id(h.Race, ages[i]), null, game); var made = Path.Combine(t, "versions", "version 1"); var to = Path.Combine(part, "older", ages[i].ToString()); Directory.CreateDirectory(to);
                    foreach (var x in new[] { "race.xml", "monsters.xml" }) File.Move(Path.Combine(made, x), Path.Combine(to, x)); Say(at(.4f)); Skin(Path.Combine(made, "head.tpac"), h.Of, ages[i], Path.Combine(to, "head.tpac"), x => at(.4f + .6f * x)); Directory.Delete(t, true);
                }
                Remove(h); Directory.Move(Path.Combine(part, "older"), Of(h));
            }
            finally { try { Directory.Delete(part, true); } catch (Exception) { } }
        }
        private static void Say(float x) { if (!Work.Say("Making the older skins", x)) throw new ShareError("Stopped. The model is as it was."); }
        private static void Skin(string from, Face f, int age, string to, Func<float, float> at)
        {
            using (var p = new Proc(Paths.Python, new[] { "-u", Path.Combine(Paths.Generator, "lib", "older.py"), from, f.Female ? "female" : "male", (f.Age > 0 ? f.Age : Unknown).ToString(), age.ToString(), to }, Path.Combine(Paths.Logs, "older.log"), Builder.Env(), Paths.Generator))
            {
                for (var t = 0; !p.Exited; t++) { try { Say(at(Math.Min(.95f, t / 100f))); } catch (ShareError) { p.Stop(); throw; } if (t > 1800) { p.Stop(); throw new ShareError("The older skin took too long, so the model is as it was."); } Thread.Sleep(100); }
                var code = p.Wait(); Setup.Log($"older {f.Name} {age}: {p.Last}"); if (code != 0 || !File.Exists(to)) throw new ShareError("The older skins of this model can't be made, so it is as it was. " + p.Last);
            }
        }
        /// <summary>The head itself got other eyes or lashes, so the older ones are made again from it. If that fails they go: 2 different faces for 1 person would be worse.</summary>
        internal static void Follow(Head h) { if (!Has(h)) return; try { Make(h); } catch (Exception e) { Setup.Log("older skins of " + h.Of.Name + " are gone: " + e.Message); Remove(h); } }
    }

    public partial class HomeVM
    {
        private bool Aged => HasHead && Older.Has(Head);
        [DataSourceProperty] public bool HasOlder => HasHead && (Older.Has(Head) || Older.Can(Head)); [DataSourceProperty] public bool CanOlder => HasOlder && !Work.Running; [DataSourceProperty] public string OlderButton => Aged ? "Remove the older skins" : "Let this model grow old";
        [DataSourceProperty] public string OlderText => !HasOlder ? "" : Aged ? "In a campaign, people with this face get wrinkles as they grow old." : "Makes older skins with wrinkles. In a campaign, people with this face change over as they grow old. Takes about half a minute and 3 times the space, and you can undo it.";
        public void ExecuteOlder()
        {
            if (!CanOlder) return; var f = _face; var h = Head; if (!Aged && f.Age == 0) { AskAge("Cancel"); _said = "Say how old the model looks, then press the button again."; Refresh(); return; }
            var add = !Aged; Working(add ? "Older skins for " + f.Name : "Removing the older skins of " + f.Name, () =>
            {
                if (add) Older.Make(h); else Older.Remove(h); return () =>
                {
                    Installer.Sync(); Models.Load(); Load();
                    Sheet("done", add ? f.Name + " can grow old" : f.Name + " no longer grows old", add ? "1 restart of the game is needed, because the game reads heads only while it starts. After it, people in a campaign who have this face get the older skin at about 36 and 55. The hair gets grey by itself." : "People with this face keep the same skin at every age, from the next start of the game on.", "", add ? RestartButton : "", () => { RestartOrWait(); _yes = RestartButton; Refresh(); }); Refresh();
                };
            });
        }
    }
}
