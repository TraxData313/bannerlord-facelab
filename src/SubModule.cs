using System;
using System.IO;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace FaceLabClone
{
    /// <summary>Adds "FaceLab" to the main menu and a FaceLab button to every person in a campaign.</summary>
    public class SubModule : MBSubModuleBase
    {
        private bool _auto; private float _wait; private Test _test; internal static bool Back;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad(); _auto = Environment.GetEnvironmentVariable("FACELAB_OPEN") == "1"; Environment.SetEnvironmentVariable("FACELAB_OPEN", null);
            try { Installer.ReadLoaded(); Installer.Sync(); Installer.Starting(); Models.Load(); } catch (Exception e) { Setup.Log("start: " + e); }
            Module.CurrentModule.AddInitialStateOption(new InitialStateOption("FaceLabClone", new TextObject("{=!}FaceLab"), 4000, HomeScreen.Open, () => (false, null)));
            var d = Environment.GetEnvironmentVariable("FACELAB_TEST"); if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) { CampaignTest.Protect(); _test = new Test(d, _auto); }
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot() { base.OnBeforeInitialModuleScreenSetAsRoot(); Installer.Started(); }

        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter); if (!(game.GameType is Campaign) || !(starter is CampaignGameStarter s)) return;
            s.AddBehavior(new WearBehavior()); game.EventManager.RegisterEvent<EncyclopediaPageChangedEvent>(WearScreen.PageChanged);
        }
        public override void OnGameEnd(Game game) { base.OnGameEnd(game); WearScreen.Close(); }
        protected override void OnSubModuleUnloaded() { base.OnSubModuleUnloaded(); Builder.Stop(); Setup.Stop(); }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt); if (Builder.Running && ScreenManager.TopScreen is HomeScreen) System.Threading.Thread.Sleep(28);      // about 30 pictures a second in our menu leave the graphics card to the build
            var menu = Game.Current == null && GameStateManager.Current?.ActiveState is InitialState;
            if ((_auto || Back) && menu && (_wait += dt) > (Back ? .3f : 1.5f)) { _auto = Back = false; _wait = 0; HomeScreen.Open(); }
            if (!(ScreenManager.TopScreen is HomeScreen)) Builder.Tick();
            FaceScreen.Tick(); _test?.Tick(dt);
        }
    }
}
