using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using SandBox;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Load;

namespace FaceLabClone
{
    /// <summary>The campaign half of the self-test. It can only write and read saves named facelab_test...: every other save of the player is out of its reach.</summary>
    internal static class CampaignTest
    {
        private const string Only = "facelab_test";
        private class Guard : ISaveDriver
        {
            private readonly FileDriver _d = new FileDriver(); private static bool Ok(string n) => n != null && n.StartsWith(Only);
            public Task<SaveResultWithMessage> Save(string n, int v, MetaData m, GameData g) => Ok(n) ? _d.Save(n, v, m, g) : Task.FromResult(new SaveResultWithMessage(SaveResult.GeneralFailure, "FaceLab test: only its own saves"));
            public SaveGameFileInfo[] GetSaveGameFileInfos() => _d.GetSaveGameFileInfos().Where(x => Ok(x.Name)).ToArray(); public string[] GetSaveGameFileNames() => _d.GetSaveGameFileNames().Where(Ok).ToArray(); public MetaData LoadMetaData(string n) => Ok(n) ? _d.LoadMetaData(n) : null; public LoadData Load(string n) => Ok(n) ? _d.Load(n) : throw new InvalidOperationException("not a test save"); public bool Delete(string n) => Ok(n) && _d.Delete(n); public bool IsSaveGameFileExists(string n) => Ok(n) && _d.IsSaveGameFileExists(n); public bool IsWorkingAsync() => _d.IsWorkingAsync();
        }
        internal static void Protect() => MBSaveLoad.SetSaveDriver(new Guard());

        private static Hero Who(string s) => s == "me" ? Hero.MainHero : s.StartsWith("name=") ? Hero.FindFirst(x => x.IsAlive && x.Name.ToString().IndexOf(s.Substring(5), StringComparison.OrdinalIgnoreCase) >= 0) : s.Contains(":") /* woman:3 = the 4th lady */ ? Hero.FindAll(x => x.IsAlive && x.IsLord && x.IsFemale == s.StartsWith("woman") && x.Age > 25 && x != Hero.MainHero).ElementAt(int.Parse(s.Split(':')[1])) : Hero.FindFirst(x => x.StringId == s) ?? (s == "woman" ? Hero.FindFirst(x => x.IsAlive && x.IsLord && x.IsFemale && x.Age > 25) : s == "man" ? Hero.FindFirst(x => x.IsAlive && x.IsLord && !x.IsFemale && x.Age > 25 && x != Hero.MainHero) : s == "child" ? Hero.FindFirst(x => x.IsAlive && x.Age < 15) : null);
        private static string Show(Hero h) => $"{h.Name} ({h.StringId}) race {h.CharacterObject.Race} {Foreign.Races[h.CharacterObject.Race]} age {h.Age:0.0} wears {WearBehavior.Now?.Wearing(h) ?? "-"} look {h.BodyProperties.ToString().GetHashCode():x8} weight {h.Weight:0.00} build {h.Build:0.00}";
        internal static void Do(Test t, string[] a)
        {
            switch (a[0])
            {
                case "newgame": MBGameManager.StartNewGame(new SandBoxGameManager(() => new Campaign(CampaignGameMode.Campaign, SandBox.AdvancedStartOptions.AdvancedStartOptionsManager.CreateCampaignStartOptions().GetChangedOptions()))); t._need = 5; return;
                case "loadgame": { if (!a[1].StartsWith(Only)) { t.Log("REFUSED " + a[1]); return; } LoadResult r = MBSaveLoad.LoadSaveGameData(a[1]); t.Log("load " + a[1] + " " + (r == null ? "null" : r.Successful.ToString())); MBGameManager.StartNewGame(new SandBoxGameManager(r)); t._need = 5; return; }
                case "skipvideo": if (GameStateManager.Current.ActiveState is CharacterCreationState) { t.Log("the video was already over"); return; } typeof(SandBoxGameManager).GetMethod("LaunchSandboxCharacterCreation", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(MBGameManager.Current, null); t.Log("video skipped"); t._need = 4; return;
                case "created":      // character creation, all choices skipped
                {
                    var s = (CharacterCreationState)GameStateManager.Current.ActiveState; var m = s.CharacterCreationManager; m.CharacterCreationContent.SetSelectedCulture(m.CharacterCreationContent.GetCultures().First(), m); typeof(CharacterCreationManager).GetField("_stageIndex", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m, m.GetTotalStagesCount() - 1); m.NextStage(); t.Log("character created"); t._need = 6; return;
                }
                case "c.wait": t.Log("on the map"); return;
                case "c.who": t.Log(Show(Who(a[1]))); return;
                case "c.page": Campaign.Current.EncyclopediaManager.GoToLink(Who(a[1]).EncyclopediaLink); t._need = 3; return;
                case "c.panel":      // the panels of the bottom bar: a page of the encyclopedia can be opened on top of each of them
                {
                    var n = MapScreen.Instance.NavigationHandler; switch (a[1]) { case "clan": n.OpenClan(); break; case "party": n.OpenParty(); break; case "inventory": n.OpenInventory(); break; case "character": n.OpenCharacterDeveloper(); break; case "quests": n.OpenQuests(); break; case "kingdom": n.OpenKingdom(); break; }
                    t._need = 3; return;
                }
                case "c.top": t.Log("on top: " + TaleWorlds.ScreenSystem.ScreenManager.TopScreen?.GetType().Name + ", state " + GameStateManager.Current.ActiveState?.GetType().Name + ", loading " + TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive + ", page " + MapScreen.Instance.EncyclopediaScreenManager.IsEncyclopediaOpen); return;
                case "c.poppanel": Game.Current.GameStateManager.PopState(); t._need = 3; return;
                case "c.closepage": MapScreen.Instance.EncyclopediaScreenManager.CloseEncyclopedia(); return;
                case "c.open": if (WearScreen.Vm == null) { t.Log("NO BUTTON"); return; } WearScreen.Vm.ExecuteOpen(); t.Log("open: " + string.Join("; ", WearScreen.Vm.Rows.Select(x => x.Text + " " + x.Small)) + " | " + WearScreen.Vm.Hint); t._need = 1.5f; return;
                case "c.pick": WearScreen.Vm.Pick(int.Parse(a[1])); t._need = 1; return;
                case "c.age": WearScreen.Vm.ExecuteAge(); t.Log("age: " + WearScreen.Vm.AgeText); t._need = 1; return;
                case "c.give": { var h = Who(a[1]); WearScreen.Vm.ExecuteGive(); t.Log("give: " + WearScreen.Vm?.Said + " " + Show(h)); t._need = 4; return; }
                case "c.back": { var h = Who(a[1]); WearScreen.Vm.ExecuteGiveBack(); t.Log("back: " + WearScreen.Vm?.Said + " " + Show(h)); t._need = 4; return; }
                case "c.touch": WearScreen.Vm.ExecuteTouch(); t.Log("final appearance"); t._need = 5; return;
                case "c.save": if (!a[1].StartsWith(Only)) return; Campaign.Current.SaveHandler.SaveAs(a[1]); t.Log("save " + a[1]); t._need = 12; return;
                case "c.saved": t.Log("file there: " + new FileDriver().IsSaveGameFileExists(a[1]) + " saving: " + Campaign.Current.SaveHandler.IsSaving); return;
                case "c.party": { var p = Hero.MainHero.PartyBelongedTo; MapScreen.Instance.FastMoveCameraToMainParty(); t.Log("camera to the party of " + p?.Name); t._need = 4; return; }
                case "c.reset":      // c.reset <who> [race]: what another mod does when it gives everybody the look it remembers, or with "race" only the head
                {
                    var h = Who(a[1]); if (a.Length < 3) { BodyProperties.FromString(WearBehavior.Now.OwnLook(h), out var p); h.StaticBodyProperties = p.StaticProperties; h.Weight = p.Weight; h.Build = p.Build; } h.CharacterObject.Race = a.Length < 3 ? WearBehavior.Now.OwnHead(h) : 0; t.Log("another mod reset " + Show(h)); return;
                }
                case "c.years": { var h = Who(a[1]); h.SetBirthDay(CampaignTime.YearsFromNow(-float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture))); t.Log("now " + Show(h)); return; }      // c.years <who> <age>
                case "c.many": { var n = int.Parse(a[1]); foreach (var h in Hero.FindAll(x => x.IsAlive && x.IsLord && x.Age > 25 && x != Hero.MainHero).Take(n).ToList()) { var m = Models.All.Where(x => x.Female == h.IsFemale).ElementAt(n-- % 20); WearBehavior.Now.Give(h, m); } t.Log("faces given, now worn by " + WearBehavior.Now.Count); return; }      // c.many <people>
                case "c.count": t.Log("worn by " + WearBehavior.Now.Count + ", in the game " + Hero.FindAll(x => x.IsAlive && Foreign.Races[x.CharacterObject.Race].StartsWith("facelab_")).Count()); return;
                case "c.day": WearBehavior.Now.DayOver(); t.Log("the check of a new day"); return;
                case "c.inherit": { var h = Who(a[1]); var k = HeroCreator.CreateSpecialHero(h.CharacterObject.OriginalCharacter ?? h.CharacterObject, null, null, null, 22); t.Log("new hero from " + h.Name + ": " + Show(k)); return; }
                case "c.givedirect": { var h = Who(a[1]); var m = Models.All.Where(x => x.Female == h.IsFemale).ElementAt(int.Parse(a[2])); t.Log("give " + m.Label + ": " + WearBehavior.Now.Give(h, m) + " " + Show(h)); return; }
                case "c.talk": { var h = Who(a[1]); TaleWorlds.CampaignSystem.Conversation.CampaignMapConversation.OpenConversation(new TaleWorlds.CampaignSystem.Conversation.ConversationCharacterData(CharacterObject.PlayerCharacter), new TaleWorlds.CampaignSystem.Conversation.ConversationCharacterData(h.CharacterObject, isCivilianEquipmentRequiredForLeader: true, noHorse: true)); t.Log("talking to " + h.Name); t._need = 5; return; }
                case "c.endtalk": Campaign.Current.ConversationManager.EndConversation(); t._need = 3; return;
                case "c.town": EncounterManager.StartSettlementEncounter(TaleWorlds.CampaignSystem.Party.MobileParty.MainParty, TaleWorlds.CampaignSystem.Settlements.Settlement.All.First(x => x.IsTown)); t.Log("in town"); t._need = 4; return;
                case "c.center": TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.LocationEncounter.CreateAndOpenMissionController(TaleWorlds.CampaignSystem.Settlements.Locations.LocationComplex.Current.GetLocationWithId("center")); t.Log("opening the town"); t._need = 5; return;
                case "c.here":      // who is with the player, and where
                {
                    var p = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty; t.Log("at " + (p.CurrentSettlement?.Name?.ToString() ?? "no settlement") + ", " + GameStateManager.Current.ActiveState?.GetType().Name + ", menu " + Campaign.Current.CurrentMenuContext?.GameMenu?.StringId); foreach (var h in Clan.PlayerClan.Heroes.Where(x => x.IsAlive)) t.Log("  " + Show(h)); return;
                }
                case "c.model": { var h = Who(a[1]); var w = string.Join(" ", a.Skip(2)); var m = Models.All.First(x => x.Female == h.IsFemale && x.Label == w); t.Log("give " + m.Label + ": " + WearBehavior.Now.Give(h, m) + " " + Show(h)); return; }
                case "c.place": { var l = TaleWorlds.CampaignSystem.Settlements.Locations.LocationComplex.Current.GetLocationWithId(a[1]); TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.LocationEncounter.CreateAndOpenMissionController(l); t.Log("opening " + a[1]); t._need = 6; return; }
                case "c.follow": { var h = Who(a[1]); TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.LocationEncounter.AddAccompanyingCharacter(TaleWorlds.CampaignSystem.Settlements.Locations.LocationComplex.Current.GetLocationCharacterOfHero(h), true); t.Log(h.Name + " comes along"); return; }
                case "m.agents": foreach (var g in Mission.Current.Agents.Where(x => x.IsHuman)) t.Log($"  {g.Name} race {g.Character?.Race} hero {g.Character?.IsHero} at {g.Position}"); return;
                case "m.walk": { var g = Agent.Main; var d = g.LookDirection; d.z = 0; d.Normalize(); var to = new TaleWorlds.Engine.WorldPosition(Mission.Current.Scene, g.Position + d * float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)); g.SetScriptedPosition(ref to, false); g.Controller = AgentControllerType.AI; t.Log("walking from " + g.Position); return; }
                case "m.face":      // m.face <metres> [who] [degrees]: camera in front of a face, the player's without a name
                {
                    var ci = System.Globalization.CultureInfo.InvariantCulture; var g = a.Length < 3 ? Agent.Main : Mission.Current.Agents.FirstOrDefault(x => x.Character == Who(a[2]).CharacterObject); if (g == null) { t.Log("NOT HERE " + a[2]); return; }
                    var eye = g.GetEyeGlobalPosition(); var d = g.LookDirection; d.z = 0; d.Normalize(); if (a.Length > 3) d.RotateAboutZ(float.Parse(a[3], ci) * (float)Math.PI / 180f); var c = TaleWorlds.Engine.Camera.CreateCamera(); c.LookAt(eye + d * float.Parse(a[1], ci), eye, Vec3.Up); c.SetFovVertical(.6f, TaleWorlds.Engine.Screen.AspectRatio, .05f, 5000f); ((TaleWorlds.MountAndBlade.View.Screens.MissionScreen)TaleWorlds.ScreenSystem.ScreenManager.TopScreen).CustomCamera = c; t.Log("camera at " + g.Name + " race " + g.Character.Race + " monster " + g.Monster.StringId); t._need = .3f; return;
                }
                case "m.free": ((TaleWorlds.MountAndBlade.View.Screens.MissionScreen)TaleWorlds.ScreenSystem.ScreenManager.TopScreen).CustomCamera = null; t._need = 1; return;
                case "m.end": Mission.Current.EndMission(); t._need = 6; return;
                case "c.leave": MBGameManager.EndGame(); t._need = 8; return;
            }
            t.Log("UNKNOWN " + a[0]);
        }
    }
}
