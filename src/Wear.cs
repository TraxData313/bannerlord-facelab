using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace FaceLabClone
{
    /// <summary>Who wears which face in this campaign. The save file only ever holds everybody's own look plus 1 text of ours, so a save also works without this mod.</summary>
    public class WearBehavior : CampaignBehaviorBase
    {
        private class Worn { public string Race, Own, OwnRace, Look, Model, Id; public double Younger; public CampaignTime Birth; public bool On; }
        private Dictionary<string, Worn> _worn = new Dictionary<string, Worn>(); private bool _off;
        internal static WearBehavior Now => Campaign.Current?.GetCampaignBehavior<WearBehavior>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => PutOn()); CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, TakeOff); CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, (ok, name) => PutOn());
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, Check); CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Check);
            CampaignEvents.CollectMetadataEntriesEvent.AddNonSerializedListener(this, Picture);
            CampaignEvents.HeroCreated.AddNonSerializedListener(this, (h, born) => { if (Ours(h.CharacterObject.Race) && !_worn.ContainsKey(h.StringId)) h.CharacterObject.Race = 0; });      // a child or a double never inherits somebody's photo head
        }
        private const int MostText = 30000; private static string TextName(int i) => i == 0 ? "FaceLab_faces" : "FaceLab_faces_" + (i + 1);
        public override void SyncData(IDataStore d)
        {
            // The game writes a text of more than 32767 bytes without a complaint, and then can't load the save. So the people are spread over several texts, each complete by itself. The first one has the name it always had, for older saves and older versions
            if (d.IsSaving)
            {
                var parts = new List<JObject> { new JObject() }; var size = 2; foreach (var y in _worn.Select(x => new JProperty(x.Key, new JObject { ["race"] = x.Value.Race, ["own"] = x.Value.Own, ["ownRace"] = x.Value.OwnRace, ["look"] = x.Value.Look, ["model"] = x.Value.Model, ["id"] = x.Value.Id, ["younger"] = x.Value.Younger }))) { var n = System.Text.Encoding.UTF8.GetByteCount(y.ToString(Newtonsoft.Json.Formatting.None)) + 1; if (size + n > MostText && size > 2) { parts.Add(new JObject()); size = 2; } parts[parts.Count - 1].Add(y); size += n; }
                for (var i = 0; i < parts.Count; i++) { var t = parts[i].ToString(Newtonsoft.Json.Formatting.None); d.SyncData(TextName(i), ref t); } return;
            }
            if (!d.IsLoading) return; _worn = new Dictionary<string, Worn>();
            for (var i = 0; ; i++)
            {
                var s = ""; d.SyncData(TextName(i), ref s); if (string.IsNullOrEmpty(s)) return;
                try { foreach (var p in JObject.Parse(s).Properties()) _worn[p.Name] = new Worn { Race = (string)p.Value["race"], Own = (string)p.Value["own"], OwnRace = (string)p.Value["ownRace"], Look = (string)p.Value["look"], Model = (string)p.Value["model"], Id = (string)p.Value["id"], Younger = (double?)p.Value["younger"] ?? 0 }; } catch (Exception e) { Setup.Log("campaign faces: " + e.Message); }
            }
        }

        private static string[] Races => Foreign.Races; private static int Index(string r) => Foreign.Race(r); private static string RaceName(int i) { var r = Races; return i >= 0 && i < r.Length ? r[i] : "human"; } private static bool Ours(int i) => RaceName(i).StartsWith("facelab_");
        private static Hero Find(string id) => Hero.FindFirst(x => x.StringId == id);
        private static void Set(Hero h, BodyProperties p, int race)
        {
            if (h == Hero.MainHero) h.CharacterObject.UpdatePlayerCharacterBodyProperties(p, race, h.IsFemale); else { h.StaticBodyProperties = p.StaticProperties; h.Weight = p.Weight; h.Build = p.Build; h.CharacterObject.Race = race; }
            var party = h.PartyBelongedTo; if (party?.LeaderHero == h) party.Party.SetVisualAsDirty();
        }
        /// <summary>Who is in the same town or castle as the player was placed there with a copy of the look. That copy gets the new one, or the person walks around with the old face until the player comes again.</summary>
        private static void Here(Hero h)
        {
            var all = LocationComplex.Current?.GetListOfCharacters(); if (all == null) return; var race = h.CharacterObject.Race;
            foreach (var d in all.Where(x => x?.AgentData != null && x.AgentData.AgentCharacter == h.CharacterObject).Select(x => x.AgentData))
            {
                var id = d.AgentMonster?.StringId ?? ""; var old = RaceName(d.AgentRace); var m = id.StartsWith(old) ? FaceGen.GetMonsterWithSuffix(race, id.Substring(old.Length)) : null;
                if (m != null) d.Monster(m); d.Race(race).IsFemale(h.IsFemale).BodyProperties(h.BodyProperties); if (d.AgeOverriden) d.Age((int)h.Age);
            }
        }

        /// <summary>Gives everybody the face they wear. A face that is not in the game right now is skipped and tried again next time.</summary>
        private void PutOn()
        {
            _off = false; foreach (var x in _worn.ToList())
            {
                var w = x.Value; if (w.On) continue; var h = Find(x.Key); if (Index(w.Race) < 0) w.Race = Models.All.FirstOrDefault(m => m.Head.Text("shared_race") == w.Race)?.Race ?? w.Race; /* the same model, back from a file */ var i = Index(w.Race); if (h == null || i < 0 || !BodyProperties.FromString(w.Look, out var p)) continue; Set(h, p, i); Age(h, w); w.On = true; Grow(h, w); Here(h);
            }
        }
        /// <summary>The skin that fits the age the person has now, when the model has older ones (Older). True = it is another one than before.</summary>
        private static bool Grow(Hero h, Worn w) { var i = Index(Older.Race(w.Race, h.Age)); if (i < 0 || h.CharacterObject.Race == i) return false; h.CharacterObject.Race = i; var party = h.PartyBelongedTo; if (party?.LeaderHero == h) party.Party.SetVisualAsDirty(); return true; }
        /// <summary>Does this person have the head they should wear, at any age?</summary>
        private static bool HasHead(Hero h, Worn w) => Older.Same(w.Race, RaceName(h.CharacterObject.Race));
        /// <summary>Gives everybody their own look back for the moment of saving. What was changed on a photo face since then (hair, beard) is kept with it.</summary>
        private void TakeOff()
        {
            if (_off) return; _off = true; foreach (var x in _worn.ToList())
            {
                var w = x.Value; if (!w.On) continue; var h = Find(x.Key); if (h == null) { _worn.Remove(x.Key); continue; }
                if (!HasHead(h, w))
                {
                    if (WasReset(h, w)) { Setup.Log("campaign faces: another mod took the face off " + h.Name + ", they get it back"); Own(h, w); continue; }
                    Setup.Log("campaign faces: another mod gave " + h.Name + " another head, so they no longer wear " + w.Model); if (w.Younger != 0) h.SetBirthDay(w.Birth); _worn.Remove(x.Key); continue;
                }
                w.Look = h.BodyProperties.ToString(); Own(h, w);
            }
        }
        /// <summary>The player's face for the picture in the load menu. The game asks for it while everybody has their own look.</summary>
        private void Picture(List<KeyValuePair<string, string>> save)
        {
            try { var h = Hero.MainHero; if (h != null && _worn.TryGetValue(h.StringId, out var w) && BodyProperties.FromString(w.Look, out var p)) LoadMenu.Write(save, Older.Race(w.Race, p.Age), w.Look); } catch (Exception e) { Setup.Log("face for the load menu: " + e.Message); }
        }
        /// <summary>Some mods give everybody the look they remember. The head is then the own one again, with the own look or still with the look of the model. Any other look was somebody's choice and stays.</summary>
        private static bool WasReset(Hero h, Worn w)
        {
            if (h.CharacterObject.Race != Math.Max(0, Index(w.OwnRace))) return false; var now = h.BodyProperties.StaticProperties;
            return BodyProperties.FromString(w.Own, out var a) && now.Equals(a.StaticProperties) || BodyProperties.FromString(w.Look, out var b) && now.Equals(b.StaticProperties);
        }
        /// <summary>Once a day, and when a save has finished loading: who was reset gets the face back without waiting for the next save.</summary>
        private void Check()
        {
            if (_off) return; foreach (var x in _worn.ToList()) { var w = x.Value; if (!w.On) continue; var h = Find(x.Key); var i = Index(w.Race); if (h == null || i < 0) continue; if (HasHead(h, w)) { if (Grow(h, w)) { Setup.Log("campaign faces: " + h.Name + " is older now"); Here(h); } continue; } if (!WasReset(h, w) || !BodyProperties.FromString(w.Look, out var p)) continue; Setup.Log("campaign faces: another mod took the face off " + h.Name + ", they get it back"); Set(h, p, i); Grow(h, w); Here(h); }
        }
        // the model's age: the birthday moves by a fixed number of years, so the person still grows older with the game. The save keeps the own birthday
        /// <summary>Does this person count as old as the model, instead of their own age?</summary>
        internal bool TookAge(Hero h) => _worn.TryGetValue(h.StringId, out var w) && w.On && w.Younger != 0;
        private static void Age(Hero h, Worn w) { w.Birth = h.BirthDay; if (w.Younger != 0) h.SetBirthDay(CampaignTime.Years((float)(h.BirthDay.ToYears + w.Younger))); }
        private static void Own(Hero h, Worn w) { if (w.On && w.Younger != 0) h.SetBirthDay(w.Birth); w.On = false; var r = Index(w.OwnRace); if (BodyProperties.FromString(w.Own, out var p)) Set(h, p, r < 0 ? 0 : r); Here(h); }

        internal string OwnLook(Hero h) => _worn[h.StringId].Own; internal int OwnHead(Hero h) => Math.Max(0, Index(_worn[h.StringId].OwnRace)); internal int Count => _worn.Count; internal void DayOver() => Check();      // for the self-test
        internal string Wearing(Hero h) => h != null && _worn.TryGetValue(h.StringId, out var w) ? w.Race : null;
        /// <summary>Models can share a head (Save as a copy), so then the id decides, and in older saves the name.</summary>
        internal bool Wears(Hero h, Model m) => h != null && _worn.TryGetValue(h.StringId, out var w) && w.Race == m.Race && (Models.All.Count(x => x.Race == m.Race) == 1 || (string.IsNullOrEmpty(w.Id) ? w.Model == null || w.Model == m.Label : w.Id == m.Face.Id));
        internal bool Missing(Hero h) { var r = Wearing(h); return r != null && Index(r) < 0; }
        /// <summary>Null = fine, else why this person can't wear a face.</summary>
        internal static string Problem(Hero h) => h == null ? "Nobody is chosen." : h.Age < Models.MinAge ? h.Name + " is younger than 20. The game uses other heads for young people, so FaceLab can't change them yet." : null;
        internal string Give(Hero h, Model m, BodyProperties? look = null, bool age = false)
        {
            var e = Problem(h); if (e != null) return e; if (m.Female != h.IsFemale) return "This model doesn't fit."; var i = Index(m.Race); if (i < 0) return "The game has to be restarted to know this model."; if (!Models.Values(m, out var p)) return "This model can't be read."; if (look != null) p = look.Value;
            if (!_worn.TryGetValue(h.StringId, out var w) || !w.On) _worn[h.StringId] = w = new Worn { Own = h.BodyProperties.ToString(), OwnRace = RaceName(h.CharacterObject.Race) };
            if (w.On && w.Younger != 0) h.SetBirthDay(w.Birth);
            // everybody keeps their own age, unless the player wants the one of the model
            if (look == null && !age) p = Models.Aged(p, h.Age); p = Models.Grown(p); w.Race = m.Race; w.Model = m.Label; try { w.Id = m.Face.NeedId(); } catch (Exception) { w.Id = null; } w.Look = p.ToString(); w.Younger = Math.Abs(h.Age - p.Age) < .05f ? 0 : h.Age - p.Age; Set(h, p, i); Age(h, w); w.On = true; Grow(h, w); Here(h); return null;
        }
        internal string GiveBack(Hero h) { if (h == null || !_worn.TryGetValue(h.StringId, out var w)) return "This is already the own look."; Own(h, w); _worn.Remove(h.StringId); return null; }
    }
}
