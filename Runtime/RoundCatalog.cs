using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Mission;
using UnityEngine.AddressableAssets;
using System.Collections.Generic;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;

namespace Kare.BV
{
    internal static class RoundCatalog
    {
        // Native codices are read-only. Each new vehicle gets its own ammunition profiles.
        static readonly MethodInfo copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo radius = typeof(AmmoType).GetField("_radius", BindingFlags.Instance | BindingFlags.NonPublic);
        // Missions without Soviet missile tanks may never load their ammo lists.
        // Only request missing codices from game ammo bundles. Do not instantiate
        // extra vehicles or depend on another mod owning those references.
        static readonly Dictionary<string, AssetReference> sources = new Dictionary<string, AssetReference>();
        // AmmoType.Equals uses the designation, not the reference. Never
        // evict stock or peer profiles when destroying an individual vehicle.
        static readonly List<AmmoType> created = new List<AmmoType>();
        internal static void Release()
        {
            foreach (var reference in sources.Values)
                if (reference.IsValid())
                    reference.ReleaseAsset();
            sources.Clear();
            var cache = BallisticComputerRepository._precalculatedComputers;
            foreach (var owned in created)
                if (cache.Keys.Any(key => ReferenceEquals(key, owned)))
                    cache.Remove(owned);
            created.Clear();
        }
        static ILookup<string, AmmoCodexScriptable> Templates() => Resources.FindObjectsOfTypeAll<AmmoCodexScriptable>()
            .Where(c => c && c.AmmoType != null && c.AmmoType.VisualModel && c.AmmoType.ShotVisual && c.AmmoType.Caliber == 125)
            .OrderByDescending(c => c.AmmoType.CachedIndex > 0)
            .ThenByDescending(c => c.GetInstanceID() > 0)
            .ThenBy(c => c.GetInstanceID())
            .ToLookup(c => c.name, StringComparer.Ordinal);
        static void LoadList(string key)
        {
            if (sources.ContainsKey(key))
                return;
            var raw = Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>()
                .Where(t => t && t.AllUnits != null).SelectMany(t => t.AllUnits)
                .FirstOrDefault(m => m?.Name == key)?.BaseAmmoClipsReference;
            if (raw == null || string.IsNullOrEmpty(raw.AssetGUID))
                return;
            var handle = new AssetReference(raw.AssetGUID) { SubObjectName = raw.SubObjectName };
            try
            {
                var list = handle.LoadAssetAsync<VehicleAmmoListScriptable>().WaitForCompletion();
                if (list)
                {
                    sources.Add(key, handle);
                    return;
                }
            }
            catch (Exception e) { MelonLoader.MelonLogger.Warning("[T80BV] ammo assets " + key + " " + e.Message); }
            if (handle.IsValid())
                handle.ReleaseAsset();
        }
        static void ApplyModern(AmmoType ammo, string id)
        {
            // Game balance values. Shared rounds use the B3A profile. The BV
            // family keeps the original MZ magazine and the game's visual pools.
            void Dart(float speed, float rating, float mass, float diameter)
            {
                ammo.Name = id + " APFSDS-T";
                ammo.MuzzleVelocity = speed;
                ammo.RhaPenetration = rating;
                ammo.Mass = mass;
                ammo.SectionalArea = Mathf.PI * diameter * diameter / 4;
                radius.SetValue(ammo, 0f);
            }
            ammo.RangedFuseTime = 0;
            switch (id)
            {
                case "3BM60": Dart(1660, 580, 5.12f, .024f); break;
                case "3BM59": Dart(1660, 600, 5.35f, .024f); break;
                case "3BM46": Dart(1700, 530, 4.85f, .027f); break;
                case "3BM42-2": Dart(1700, 490, 4.85f, .029f); break;
                case "3BM42": Dart(1700, 457, 4.85f, .030f); break;
                case "3BK18M":
                case "3BK29M":
                    ammo.Name = id + " HEAT-FS-T";
                    ammo.Tandem = id == "3BK29M";
                    ammo.MuzzleVelocity = ammo.Tandem ? 915 : 905;
                    ammo.RhaPenetration = ammo.Tandem ? 650 : 550;
                    ammo.Mass = ammo.Tandem ? 18.4f : 19f;
                    ammo.TntEquivalentKg = ammo.Tandem ? 5.4f : 5.2f;
                    break;
                case "3OF26":
                case "3OF26EDKV":
                case "3OF82":
                    ammo.Name = id + (id == "3OF26" ? " HE-FRAG" : " HE-FRAG AB");
                    ammo.MuzzleVelocity = 850;
                    ammo.RhaPenetration = 35;
                    ammo.Mass = id == "3OF82" ? 23.5f : 23;
                    ammo.TntEquivalentKg = id == "3OF82" ? 5.7f : 5.48f;
                    break;
                case "9M119M":
                case "9M119M1":
                    bool upgraded = id == "9M119M1";
                    ammo.Name = id + (upgraded ? " Invar-M" : " Invar");
                    ammo.MuzzleVelocity = 400;
                    ammo.RhaPenetration = upgraded ? 850 : 750;
                    ammo.Mass = 17.2f;
                    ammo.TntEquivalentKg = upgraded ? 5.83f : 5.4f;
                    ammo.Tandem = true;
                    ammo.Guidance = AmmoType.GuidanceType.SACLOS;
                    ammo.Flight = AmmoType.FlightPattern.Direct;
                    ammo.TurnSpeed = 1.2f;
                    ammo.ArmingDistance = 75;
                    ammo.MaximumRange = 5000;
                    ammo.GuidanceLeadDistance = 300;
                    ammo.GuidanceLockoutTime = .08f;
                    ammo.NoLeadCompensation = true;
                    ammo.Coeff = .05f;
                    break;
                default: throw new ArgumentException("Unknown BVM round " + id);
            }
        }

        internal static void SetFuze(LiveRound __instance)
        {
            var shot = __instance;
            if (shot.Info == null || shot.IsSpall || shot.Shooter == null ||
                (shot.Info.Name != "3OF26EDKV HE-FRAG AB" && shot.Info.Name != "3OF82 HE-FRAG AB"))
                return;
            var magazine = shot.Shooter.GetComponent<MainMagazine>();
            if (!magazine || !magazine.Gun || !magazine.Gun.FCS || VehicleVariant.Find(magazine.Gun.GetComponentInParent<GHPC.Vehicle.Vehicle>()?.UniqueName)?.Modern != true)
                return;
            float range = magazine.Gun.FCS.CurrentRange;
            var info = (AmmoType)copy.Invoke(shot.Info, null);
            info.RangedFuseTime = range >= 25 && range <= 5000 ?
                BallisticComputerRepository.Instance.GetOrRegister(info).GetFlightTime(range - 5) : 0;
            shot.Info = info;
        }
        internal static AmmoClipCodexScriptable[] Create(string[] ids, LoadoutManager manager, string vehicleKey)
        {
            // Scene bundles and runtime clones can all have the original codex
            // name. Some clones have lost both cached impact references (index 0).
            // Prefer initialized assets and the game's own earlier loaded copy.
            // Never take a variant supplied under the same name by a different mod.
            var all = Templates();
            bool modern = VehicleVariant.Find(vehicleKey)?.Modern == true;
            string Basis(string id)
            {
                if (modern)
                {
                    if (id.StartsWith("3BM", StringComparison.Ordinal)) return "3BM32";
                    if (id.StartsWith("3OF", StringComparison.Ordinal)) return "3OF26";
                    if (id.StartsWith("9M", StringComparison.Ordinal)) return "9M112M";
                }
                return id == "3BM42" ? "3BM32" : id.StartsWith("3BK", StringComparison.Ordinal) ? "3BK18M" : id;
            }
            bool Missing() => ids.Any(id => !all.Contains("ammo_" + Basis(id)));
            if (Missing())
                foreach (var key in new[] { "T64B", "T80B", "T64B81", "T64A84", "T72M1" })
                {
                    LoadList(key);
                    all = Templates();
                    if (!Missing())
                        break;
                }
            AmmoType Find(string name) => all["ammo_" + name].FirstOrDefault()?.AmmoType;
            var compatibility = manager.LoadedAmmoList.AmmoClips.First(c => c).CompatibleWeaponSystems;
            return ids.Select(id =>
            {
                bool missile = id.StartsWith("9M", StringComparison.Ordinal);
                var native = id == "3BM32" || id == "3BM26" || id == "3BM22" || id == "3BK18M" || id == "3OF26" || missile
                    ? Find(id) : null;
                var source = (modern ? Find(Basis(id)) : native) ?? (missile ? Find("9M112") :
                    id.StartsWith("3BM", StringComparison.Ordinal) ? Find("3BM32") ?? Find("3BM22") ?? Find("3BM15") :
                    id.StartsWith("3OF", StringComparison.Ordinal) ? null : Find("3BK18M") ?? Find("3BK14M"));
                if (source == null)
                    throw new InvalidOperationException("Missing game template for " + id);
                var ammo = (AmmoType)copy.Invoke(source, null);
                // The game shares one index between the impact particle and
                // decal tables. Preserve the source entry for BOTH tables.
                ammo.CachedIndex = source.CachedIndex;
                if (modern)
                    ApplyModern(ammo, id);
                else if (native == null)
                {
                    // Shared visual prefabs supply the damage and fire components only.
                    // Projectile/charge positions and visible shapes come from our own slots.
                    if (id == "3BM42")
                    {
                        ammo.Name = id + " APFSDS-T";
                        ammo.MuzzleVelocity = 1700;
                        ammo.RhaPenetration = 457;
                        ammo.Mass = 4.85f;
                        ammo.SectionalArea = Mathf.PI * .03f * .03f / 4;
                        radius.SetValue(ammo, 0f);
                    }
                    else
                    {
                        ammo.Name = id + " HEAT-FS-T";
                        ammo.RhaPenetration = id == "3BK21B" ? 575 : id == "3BK25" ? 610 : 650;
                        ammo.Tandem = id == "3BK29";
                    }
                }
                if (!ammo.ShotVisual || !ammo.VisualModel || (missile && ammo.Guidance == AmmoType.GuidanceType.Unguided))
                    throw new InvalidOperationException("Incomplete game template for " + id);
                var entry = ScriptableObject.CreateInstance<AmmoCodexScriptable>();
                entry.name = vehicleKey + " " + id;
                entry.AmmoType = ammo;
                var clip = ScriptableObject.CreateInstance<AmmoClipCodexScriptable>();
                clip.name = entry.name + " clip";
                clip.CompatibleWeaponSystems = compatibility;
                clip.ClipType = new AmmoType.AmmoClip { Name = ammo.Name, Capacity = 1, MinimalPattern = new[] { entry } };
                if (!BallisticComputerRepository._precalculatedComputers.ContainsKey(ammo))
                {
                    BallisticComputerRepository.Instance.RegisterAmmoType(ammo);
                    created.Add(ammo);
                }
                return clip;
            }).ToArray();
        }
    }
}
