using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>Adds "FaceLab" to the main menu and a FaceLab button to every person in a campaign.</summary>
    public class SubModule : MBSubModuleBase
    {
        private bool _auto; private float _wait; private Test _test;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad(); try { Setup.Log("FaceLab " + (string)System.Xml.Linq.XElement.Load(Path.Combine(Paths.Module, "SubModule.xml")).Element("Version")?.Attribute("value")); } catch (Exception) { } KeepScreenSize(); _auto = Environment.GetEnvironmentVariable("FACELAB_OPEN") == "1"; Environment.SetEnvironmentVariable("FACELAB_OPEN", null); if (_auto) HomeScreen.Person = Environment.GetEnvironmentVariable("FACELAB_PERSON"); Environment.SetEnvironmentVariable("FACELAB_PERSON", null);
            try { Neighbours.GoLast(); } catch (Exception e) { Setup.Log("other mods: " + e); }
            try { Installer.ReadLoaded(); Installer.Sync(); Installer.Starting(); Models.Load(); } catch (Exception e) { Setup.Log("start: " + e); }
            Module.CurrentModule.AddInitialStateOption(new InitialStateOption("FaceLabClone", new TextObject("{=!}FaceLab"), 4000, HomeScreen.Open, () => (false, null)));
            var d = Environment.GetEnvironmentVariable("FACELAB_TEST"); if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) { CampaignTest.Protect(); _test = new Test(d, _auto); }
        }

        // The game doesn't know about the scaling of Windows (125%, 150%), so Windows enlarges it to the full screen. The first picture we load with WPF would tell Windows that this process does
        // the scaling itself: the enlarging stops and the game shrinks into a corner. Fixing the present mode before that keeps it. If it's already fixed, Windows refuses and nothing changes.
        [DllImport("shcore.dll")] private static extern int GetProcessDpiAwareness(IntPtr process, out int mode);
        [DllImport("shcore.dll")] private static extern int SetProcessDpiAwareness(int mode);
        internal static int ScreenMode() => GetProcessDpiAwareness(IntPtr.Zero, out var m) == 0 ? m : -1;
        private static void KeepScreenSize() { try { var m = ScreenMode(); if (m >= 0) Setup.Log($"screen mode {m}, kept: 0x{SetProcessDpiAwareness(m):x}"); } catch (Exception e) { Setup.Log("screen mode: " + e.Message); } }

        protected override void OnBeforeInitialModuleScreenSetAsRoot() { base.OnBeforeInitialModuleScreenSetAsRoot(); Installer.Started(); GuardExit(); try { Examples.Start(); } catch (Exception e) { Setup.Log("examples: " + e); } }

        // the Exit entry of the main menu asks first while something is being built or downloaded, because both end with the game
        private bool _guarded;
        private void GuardExit()
        {
            var o = _guarded ? null : Module.CurrentModule.GetInitialStateOptionWithId("Exit"); if (o == null) return; _guarded = true;
            Module.CurrentModule.OverrideInitialStateOption("Exit", new InitialStateOption("Exit", o.Name, o.OrderIndex, () =>
            {
                if (!Builder.Running && !Setup.Running) { o.DoAction(); return; } var b = Builder.Running;
                InformationManager.ShowInquiry(new InquiryData(b ? Builder.Queue.Count > 0 ? $"{Builder.For.Name} is still being built, and {Builder.Queue.Count} more {(Builder.Queue.Count == 1 ? "is" : "are")} in the queue" : $"{Builder.For.Name} is still being built" : Setup.Wiping ? "The downloads are still being removed" : "The download is still running", b ? "The build stops when the game closes, and starts again from step 1 next time. The queue is forgotten, the photos stay." : Setup.Wiping ? "It stops when the game closes. Press Remove everything again next time." : "The download stops when the game closes. Finished parts are kept, so you can go on later.", true, true, "Exit anyway", "Stay", o.DoAction, null));
            }, o.IsDisabledAndReason, o.EnabledHint, o.IsHidden));
        }

        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter); if (!(game.GameType is Campaign) || !(starter is CampaignGameStarter s)) return;
            s.AddBehavior(new WearBehavior()); game.EventManager.RegisterEvent<EncyclopediaPageChangedEvent>(WearScreen.PageChanged);
        }
        public override void OnGameEnd(Game game) { base.OnGameEnd(game); WearScreen.Close(); }
        protected override void OnSubModuleUnloaded() { base.OnSubModuleUnloaded(); Builder.Stop(); Builder.StopHelper(); Setup.Stop(); try { Installer.Sync(true); if (Installer.Problem != null) Setup.Log("closing: " + Installer.Problem); } catch (Exception e) { Setup.Log("closing: " + e.Message); } }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt); if (Builder.Running && ScreenManager.TopScreen is HomeScreen) System.Threading.Thread.Sleep(28);      // about 30 pictures a second in our menu leave the graphics card to the build
            var menu = Game.Current == null && GameStateManager.Current?.ActiveState is InitialState;
            if (_auto && menu && (_wait += dt) > 1.5f) { _auto = false; _wait = 0; HomeScreen.Open(); }
            if (!(ScreenManager.TopScreen is HomeScreen)) { Examples.Tick(); Builder.Tick(); if (!FaceScreen.FromMenu) Builder.StopHelper(); }
            LoadMenu.Tick(); FaceScreen.Tick(); if (FaceScreen.Open) FaceScreen.Picker?.Tick(); _test?.Tick(dt);
        }
    }
}
