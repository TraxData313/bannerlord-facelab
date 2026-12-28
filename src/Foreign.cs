using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection.FaceGenerator;

namespace FaceLabClone
{
    /// <summary>What other mods change in the game while it runs, and how FaceLab gets along with it.</summary>
    internal static class Foreign
    {
        private static string[] _races = new string[0];
        /// <summary>The ids of all heads as the engine has them. FaceGen.GetRaceNames() is not safe to compare with: a mod may make the names prettier for the player there (Realm of Thrones writes them with a capital letter), and then none of our heads is found.</summary>
        internal static string[] Races { get { if (_races.Length == 0 || _races.Length != TaleWorlds.Core.FaceGen.GetRaceCount()) _races = MBBodyProperties.GetRaceIds(); return _races; } }
        internal static int Race(string id) => Array.IndexOf(Races, id);

        private static readonly HashSet<MethodBase> _calmed = new HashSet<MethodBase>(); private static readonly HashSet<string> _told = new HashSet<string>();
        /// <summary>FaceLab opens the face screen from the main menu, where there is no campaign and no main hero. A mod that has put its own code into that screen may count on them, and its error would close the screen. Here such an error is only logged, and the screen goes on without that code.
        /// Harmony is only used when a mod has brought it, so FaceLab doesn't need it.</summary>
        internal static void Calm() { try { Calm(typeof(FaceGenVM), "FaceGenerator", "BodyGenerator"); } catch (Exception e) { Setup.Log("other mods on the face screen: " + (e.InnerException ?? e).Message); } }
        internal static void Calm(Type known, params string[] places)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance; var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "0Harmony"); var type = a?.GetType("HarmonyLib.Harmony"); var way = a?.GetType("HarmonyLib.HarmonyMethod"); if (type == null || way == null) return;
            bool Here(MethodBase m) => m?.DeclaringType != null && (m.DeclaringType == known || places.Any(p => (m.DeclaringType.FullName ?? "").Contains("." + p + "."))); object harmony = null; var patch = type.GetMethods().First(m => m.Name == "Patch" && m.GetParameters().Length == 5);
            foreach (var m in ((IEnumerable)type.GetMethod("GetAllPatchedMethods").Invoke(null, null)).Cast<MethodBase>().Where(Here).ToList())
            {
                var info = type.GetMethod("GetPatchInfo").Invoke(null, new object[] { m }); if (info == null) continue; var some = false;
                foreach (var kind in new[] { "Prefixes", "Postfixes" }) foreach (var p in (IEnumerable)info.GetType().GetField(kind).GetValue(info))
                {
                    var code = (MethodInfo)p.GetType().GetProperty("PatchMethod").GetValue(p); if (code == null || code.DeclaringType == typeof(Foreign) || _calmed.Contains(code) || code.ReturnType != typeof(void) && code.ReturnType != typeof(bool)) continue; _calmed.Add(code);
                    try { harmony = harmony ?? Activator.CreateInstance(type, "FaceLabClone"); var mine = typeof(Foreign).GetMethod(code.ReturnType == typeof(bool) ? nameof(EndedBool) : nameof(Ended), all); patch.Invoke(harmony, new[] { code, null, null, null, Activator.CreateInstance(way, mine) }); some = true; Setup.Log($"another mod works on the face screen: {code.DeclaringType?.FullName}.{code.Name} in {m.Name}"); }
                    catch (Exception e) { Setup.Log($"{code.DeclaringType?.FullName}.{code.Name}: {(e.InnerException ?? e).Message}"); }
                }
                // .NET may have copied a short piece of the other mod right into the game's method. With one more patch the method is put together again, now with the calmed piece
                if (some) try { patch.Invoke(harmony, new[] { m, null, Activator.CreateInstance(way, typeof(Foreign).GetMethod(nameof(Nothing), all)), null, null }); } catch (Exception e) { Setup.Log($"{m.Name}: {(e.InnerException ?? e).Message}"); }
            }
        }
        // Harmony finds the parameters by these names. In a campaign nothing changes: the error belongs to the other mod there
        private static Exception Ended(Exception __exception, MethodBase __originalMethod) => Quiet(__exception, __originalMethod);
        private static Exception EndedBool(Exception __exception, MethodBase __originalMethod, ref bool __result) { if (__exception == null) return null; var e = Quiet(__exception, __originalMethod); if (e == null) __result = true; /* the game's own code still runs */ return e; }
        private static void Nothing() { }
        internal static Func<bool> Alone = () => FaceScreen.FromMenu;
        private static Exception Quiet(Exception e, MethodBase m) { if (e == null || !Alone()) return e; var n = $"{m?.DeclaringType?.FullName}.{m?.Name}"; if (_told.Add(n)) Setup.Log($"{n} of another mod doesn't work without a campaign, so it is left out here: {e.GetType().Name}, {e.Message}"); return null; }
    }
}
