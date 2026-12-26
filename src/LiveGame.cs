using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.CustomBattle;
using Module = TaleWorlds.MountAndBlade.Module;

namespace FaceLabClone
{
    /// <summary>The Custom Battle under FaceLab. The game runs the start code of every mod in it, and 1 mod that only knows campaigns (it casts the BasicGameStarter to a CampaignGameStarter) would crash the game.
    /// Here every mod is called on its own. One that fails is written into setup.log and left out until this game ends. It works again in a campaign.</summary>
    internal sealed class LiveGame : CustomGameManager
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; private static readonly FieldInfo Bases = typeof(Module).GetField("_subModuleBases", F);
        private readonly HashSet<object> _failed = new HashSet<object>();

        /// <summary>Calls 1 method of every mod, then what the game itself does at this point. The mods are hidden from the game meanwhile, or it would call them again.</summary>
        private void Each(string method, Action game, params object[] with)
        {
            var call = typeof(MBSubModuleBase).GetMethod(method, F); if (call == null || !(Bases?.GetValue(Module.CurrentModule) is IDictionary)) { game(); return; }
            foreach (var m in Module.CurrentModule.CollectSubModules().Where(x => !_failed.Contains(x)))
                try { call.Invoke(m, with); }
                catch (TargetInvocationException e)
                {
                    var name = m.GetType().Assembly.GetName().Name; if (m is SubModule || new[] { "TaleWorlds.", "SandBox", "StoryMode", "NavalDLC" }.Any(name.StartsWith)) ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                    _failed.Add(m); Setup.Log($"another mod failed in {method} and is left out while FaceLab shows characters: {name}, {m.GetType().FullName}: {e.InnerException}");
                }
            Hiding(_ => true, game);
        }

        private static void Hiding(Func<object, bool> which, Action game)
        {
            var all = Bases?.GetValue(Module.CurrentModule) as IDictionary; if (all == null) { game(); return; }
            var rest = (IDictionary)Activator.CreateInstance(all.GetType()); foreach (DictionaryEntry x in all) if (!which(x.Value)) rest.Add(x.Key, x.Value);
            Bases.SetValue(Module.CurrentModule, rest); try { game(); } finally { Bases.SetValue(Module.CurrentModule, all); }
        }

        public override void InitializeGameStarter(Game g, IGameStarter s) => Each("InitializeGameStarter", () => base.InitializeGameStarter(g, s), g, s);
        public override void OnGameStart(Game g, IGameStarter s) { Game.Current.MonsterMissionDataCreator = new MonsterMissionDataCreator(); /* the game has it before the mods */ Each("OnGameStart", () => base.OnGameStart(g, s), g, s); }
        public override void BeginGameStart(Game g) => Each("BeginGameStart", () => base.BeginGameStart(g), g);
        public override void OnNewCampaignStart(Game g, object s) => Each("OnCampaignStart", () => base.OnNewCampaignStart(g, s), g, s);
        public override void RegisterSubModuleTypes() => Each("RegisterSubModuleTypes", () => base.RegisterSubModuleTypes());
        public override void RegisterSubModuleObjects(bool saved) => Each("RegisterSubModuleObjects", () => base.RegisterSubModuleObjects(saved), saved);
        public override void AfterRegisterSubModuleObjects(bool saved) => Each("AfterRegisterSubModuleObjects", () => base.AfterRegisterSubModuleObjects(saved), saved);
        public override void InitializeSubModuleGameObjects(Game g) => Each("InitializeSubModuleGameObjects", () => base.InitializeSubModuleGameObjects(g), g);
        public override void OnGameInitializationFinished(Game g) => Each("OnGameInitializationFinished", () => base.OnGameInitializationFinished(g), g);
        public override void OnAfterGameInitializationFinished(Game g, object s) => Each("OnAfterGameInitializationFinished", () => base.OnAfterGameInitializationFinished(g, s), g, s);
        /// <summary>A mod that never started isn't told about the end either. The game also switches mods on again here, so the others stay visible.</summary>
        public override void OnGameEnd(Game g) => Hiding(_failed.Contains, () => base.OnGameEnd(g));
    }
}
