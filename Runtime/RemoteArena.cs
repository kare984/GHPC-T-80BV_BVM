using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weapons;
using UnityEngine;
using NativeShotInfo = GHPC.Weapons.ShotInfo;
using System.IO;
using DC = GHPC.Equipment.DestructibleComponent;

namespace Kare.BV
{
    internal sealed class ArenaAnchor
    {
        internal readonly string Model, Bone;
        internal readonly Vector3 Point, Axis;
        internal ArenaAnchor(string m, string b, Vector3 p, Vector3 a)
        {
            Model = m;
            Bone = b;
            Point = p;
            Axis = a;
        }
    }

    [DefaultExecutionOrder(540)]
    internal sealed class ArenaRound : MonoBehaviour
    {
        internal bool Spent;
        Renderer visual;
        Material diagram, paint;

        internal DC Health;
        internal CompositeView View;
        bool? showingDiagram;

        internal void SetPaint(Material finish)
        {
            if (!visual || !finish) return;
            if (!diagram) diagram = visual.sharedMaterial;
            paint = finish;
            showingDiagram = null;
        }

        internal void Restore()
        {
            if (visual && diagram)
            {
                visual.sharedMaterial = diagram;
                visual.receiveShadows = false;
                visual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            paint = null;
            showingDiagram = null;
        }

        void Awake()
        {
            visual = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            Apply();
        }

        internal void Apply()
        {
            if (visual == null)
                visual = GetComponent<Renderer>();
            if (visual == null)
                return;

            bool xray = View != null && View.Inspecting;
            if (!Spent && Health && Health.IsDestroyed)
                Spent = true;
            if (Spent && Health && Health.ComponentCollision && Health.ComponentCollision.enabled)
                Health.ComponentCollision.enabled = false;
            if (showingDiagram != xray && paint && diagram)
            {
                visual.sharedMaterial = xray ? diagram : paint;
                visual.receiveShadows = !xray;
                visual.shadowCastingMode = xray ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                showingDiagram = xray;
            }

            if (visual.enabled == Spent) visual.enabled = !Spent;
            if (visual.forceRenderingOff != Spent) visual.forceRenderingOff = Spent;
            if (!xray && visual.gameObject.layer != 0)
                visual.gameObject.layer = 0;
        }

        internal void Spend()
        {
            Spent = true;
            Apply();
        }
    }

    [DefaultExecutionOrder(550)]
    internal sealed class RemoteArena : MonoBehaviour
    {
        internal sealed class Slot
        {
            internal ArenaAnchor Anchor;
            internal MeshFilter Model;
            internal ArenaRound State;
            internal Transform Launch;
        }

        sealed class Attempt
        {
            internal NativeShotInfo Shot;
            internal bool Success, Pending;
            internal float Launched;
            internal Vector3 Origin, Axis;
        }

        static readonly List<RemoteArena> rigs = new List<RemoteArena>();
        static readonly FieldInfo detonated = typeof(LiveRound).GetField("_detonated", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo failed = typeof(LiveRound).GetField("_failedToDetonate", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo impactCount = typeof(LiveRound).GetField("_impactEffectCount", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo nonTerrainFx = typeof(LiveRound).GetField("_didNonTerrainImpactVfx", BindingFlags.Instance | BindingFlags.NonPublic);
        internal Vehicle Owner;
        internal Transform Frame;
        internal readonly List<Slot> Slots = new List<Slot>();
        readonly Dictionary<LiveRound, Attempt> attempts = new Dictionary<LiveRound, Attempt>();
        readonly float[] panelFlashes = new float[29];
        internal readonly List<int>[] Sectors = Enumerable.Range(0, 8).Select(i => new List<int>()).ToArray();
        internal DC Sensor;
        internal bool Fault => faulted || !ready || Owner == null || Owner.Neutralized || !Frame ||
            !Frame.IsChildOf(Owner.transform) || Sensor == null || Sensor.IsDestroyed;
        static float Bearing(Slot slot) => Mathf.Repeat(
            Mathf.Atan2(slot.Anchor.Axis.x, slot.Anchor.Axis.z) * Mathf.Rad2Deg, 360f);

        internal int MagazineMask()
        {
            int result = 0;
            for (int i = 0; i < Slots.Count; i++)
                if (Usable(Slots[i])) result |= 1 << i;
            return result;
        }

        static bool Usable(Slot slot) => slot.State && !slot.State.Spent && slot.State.Health &&
            !slot.State.Health.IsDestroyed && slot.Model && slot.Model.gameObject.activeInHierarchy;

        internal int Recent()
        {
            int result = 0;
            for (int i = 0; i < panelFlashes.Length; i++)
                if (panelFlashes[i] > Time.time) result |= 1 << i;
            return result;
        }
        Vector3 launchCentre;
        const int SleeveCount = 2;
        // Four separate islands keep adjacent covers from duplicating wear.
        static readonly float[] plateCenters = { .97522f, .84582f, .80286f, .67346f };
        readonly Mesh[,] cassettes = new Mesh[SleeveCount, plateCenters.Length];
        float nextClean;
        bool ready, faulted;
        // Project the head, shoulder and sleeve separately onto a painted plate
        // island of the RM turret atlas. The sockets and query vertices never move.
        static Vector2[] CartridgeUvs(Vector3[] points, Vector3[] normals, int patch)
        {
            var uv = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i], n = normals[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y);
                float u = p.x / .192f, v = p.y / .082f;
                if (Mathf.Abs(n.z) >= Mathf.Max(ax, ay))
                {
                    // The narrower raised cover has its own worn perimeter.
                    if (p.z > .04f)
                    {
                        u = p.x / .189f;
                        v = p.y / .063f;
                    }
                }
                else
                {
                    float side = p.z < .002f ? -.43f - p.z * 4.8f : -.43f + p.z * 19f;
                    if (ax > ay) u = side;
                    else v = side;
                }
                // Keep close to the texel density of the rack. Only the
                // shoulder uses the full height of the tapered UV island.
                float t = Mathf.Clamp01(v + .5f);
                if (p.z > .04f && Mathf.Abs(n.z) >= Mathf.Max(ax, ay))
                    t = patch < 2 ? t * .31f : .28f + t * .31f;
                if ((patch & 1) != 0) u = -u;
                float y = (patch & 1) == 0 ? t : 1f - t;
                uv[i] = new Vector2(plateCenters[patch] + u * Mathf.Lerp(.03589f, .04712f, t), .37817f + .05249f * y);
            }
            return uv;
        }

        Mesh Cassette(Vector3[][] points, int[] faces, int sleeve, int style)
        {
            if (cassettes[sleeve, style]) return cassettes[sleeve, style];
            var mesh = cassettes[sleeve, style] = new Mesh {
                name = "BVRM APS cassette " + sleeve + "-" + style,
                vertices = points[sleeve],
                triangles = faces
            };
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.uv = CartridgeUvs(points[sleeve], mesh.normals, style);
            mesh.RecalculateTangents();
            return mesh;
        }

        void LateUpdate()
        {
            ArenaReplay.Ensure();
            ArenaSettings.Refresh();
            if (Time.unscaledTime < nextClean)
                return;
            nextClean = Time.unscaledTime + 2;
            foreach (var key in attempts.Keys.Where(r => r == null || r.Pooled || r.IsDestroyed || r.ShotInfo != attempts[r].Shot).ToArray())
                attempts.Remove(key);
        }


        static Vector3 Vector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        internal void Bind(Vehicle owner, CompositeView view, ThermalSurface surface)
        {
            Owner = owner;
            Frame = view.Frame("Turret");
            var finish = view.ExteriorPaint("ex_era_turret_20");
            if (failed == null || detonated == null || impactCount == null || nonTerrainFx == null)
                throw new MissingFieldException("Native round termination fields unavailable");

            using (var data = typeof(RemoteArena).Assembly.GetManifestResourceStream("T80BVRM.arena.bytes"))
            using (var reader = new BinaryReader(data))
            {
                if (new string(reader.ReadChars(4)) != "ARM2")
                    throw new InvalidDataException("T-80BVRM Arena map");
                int vertices = reader.ReadInt32(), indices = reader.ReadInt32(), count = reader.ReadInt32();
                if (count != 29 || vertices < 3 || indices < 3 || indices % 3 != 0 ||
                    16L + vertices * 24L + indices * 4L + count * 64L != data.Length)
                    throw new InvalidDataException("T-80BVRM Arena cells");
                // The two socket depths share one full-sized head. The local origin is
                // the seat at the lip, so the cap stays above the narrower sleeve.
                var points = new Vector3[SleeveCount][];
                for (int sleeve = 0; sleeve < SleeveCount; sleeve++)
                {
                    points[sleeve] = new Vector3[vertices];
                    for (int i = 0; i < vertices; i++) points[sleeve][i] = Vector(reader);
                }
                var faces = new int[indices];
                for (int i = 0; i < indices; i++)
                {
                    faces[i] = reader.ReadInt32();
                    if ((uint)faces[i] >= (uint)vertices) throw new InvalidDataException("T-80BVRM Arena mesh");
                }
                for (int i = 1; i <= count; i++)
                {
                    string suffix = i.ToString("D2");
                    int sleeve = reader.ReadInt32();
                    var seat = Vector(reader);
                    var normal = Vector(reader).normalized;
                    var up = Vector(reader).normalized;
                    var axis = Vector(reader).normalized;
                    if ((uint)sleeve >= SleeveCount || Vector3.Dot(normal, axis) < .9999f ||
                        up.sqrMagnitude < .99f || Mathf.Abs(Vector3.Dot(normal, up)) > .001f)
                        throw new InvalidDataException("T-80BVRM Arena socket " + suffix);
                    var a = new ArenaAnchor("aps_ammo_" + suffix + "_xray", "bone_rocket_" + suffix, Vector(reader), axis);
                    // UV variants share the original geometry and the same
                    // cooked collider for each of the two sleeve depths.
                    int patch = (i - 1) % plateCenters.Length;
                    var hit = Cassette(points, faces, sleeve, 0);
                    var model = view.Part(a.Model, "Turret", seat, Cassette(points, faces, sleeve, patch), hit, false);
                    model.transform.localRotation = Quaternion.LookRotation(normal, up);
                    var state = model.gameObject.AddComponent<ArenaRound>();
                    state.View = view;
                    state.SetPaint(finish);
                    surface.Track(model.GetComponent<Renderer>(), finish);
                    var launch = new GameObject(a.Bone + "_APS_launch").transform;
                    launch.SetParent(Frame, false);
                    launch.localPosition = a.Point;
                    launchCentre += a.Point;
                    launch.localRotation = Quaternion.LookRotation(axis, up);
                    // The instrument is turret-relative. Use the tube axis, not the
                    // slot's position, the hull heading or the incoming shot.
                    int sector = Mathf.RoundToInt(Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg / 45f);
                    Sectors[(sector + 8) % 8].Add(Slots.Count);
                    Slots.Add(new Slot { Anchor = a, Model = model, State = state, Launch = launch });
                    state.Apply();
                }
            }
            launchCentre /= Slots.Count;
            foreach (var group in Sectors)
                group.Sort((a, b) => Bearing(Slots[a]).CompareTo(Bearing(Slots[b])));
            ready = true;
            rigs.Add(this);
            MelonLoader.MelonLogger.Msg("[BVRM] Arena-M loaded " + Slots.Count + " cells");
        }

        // Rectangular angular envelope about the fixed authored bearing/elevation.
        // Selection never rotates an anchor, even when every other cell is spent.
        internal static bool InEnvelope(Vector3 axis, Vector3 direction, float horizontal, float vertical)
        {
            if (axis.sqrMagnitude < 1e-8f || direction.sqrMagnitude < 1e-8f)
                return false;
            axis.Normalize();
            direction.Normalize();
            float yawA = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg, yawD = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitchA = Mathf.Asin(Mathf.Clamp(axis.y, -1, 1)) * Mathf.Rad2Deg, pitchD = Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(yawA, yawD)) <= horizontal + .0001f && Mathf.Abs(pitchA - pitchD) <= vertical + .0001f;
        }

        internal int Select(Vector3 point, ArenaMSettings c)
        {
            int selected = -1;
            float best = float.PositiveInfinity;
            Vector3 centre = Frame.TransformPoint(launchCentre);
            var direction = Frame.InverseTransformDirection(point - centre);
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            for (int i = 0; i < Slots.Count; ++i)
            {
                var s = Slots[i];
                if (!Usable(s))
                    continue;
                float bearing = Bearing(s);
                var engagementAxis = Quaternion.Euler(-c.verticalCenterElevation, bearing, 0) * Vector3.forward;
                if (!InEnvelope(engagementAxis, direction, c.horizontalHalfAngle, c.verticalHalfAngle))
                    continue;
                float angle = Mathf.Abs(Mathf.DeltaAngle(bearing, yaw));
                if (angle < best)
                {
                    best = angle;
                    selected = i;
                }
            }

            return selected;
        }

        internal static bool Approach(Vector3 point, Vector3 direction, Vector3 centre, float radius, float miss, out float entry)
        {
            entry = 0;
            if (direction.sqrMagnitude < 1e-8f)
                return false;
            direction.Normalize();
            var delta = centre - point;
            float along = Vector3.Dot(delta, direction);
            if (along <= 0)
                return false;
            float distanceSq = Mathf.Max(0, delta.sqrMagnitude - along * along);
            if (distanceSq > miss * miss || distanceSq > radius * radius)
                return false;
            entry = Mathf.Max(0, along - Mathf.Sqrt(Mathf.Max(0, radius * radius - distanceSq)));
            return true;
        }

        bool ClearPath(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < .0001f)
                return true;
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || SosnaTargetBox.ResolveOwner(hit.collider) == Owner)
                    continue;
                // Ignore presentation-only meshes; terrain, buildings and other armor block LOS.
                if (hit.collider.gameObject.layer == 15)
                    continue;
                return false;
            }

            return true;
        }

        internal static float SpeedOf(LiveRound round) => round.Guided && round.Info != null ? round.Info.MuzzleVelocity : round.CurrentSpeed;
        internal static Vector3 StepDirection(LiveRound round, float dt)
        {
            var forward = round.transform.forward;
            // Guided DoUpdate moves at Info.MuzzleVelocity and turns its displacement
            // toward GoalVector. CurrentSpeed belongs to the ballistic state branch.
            if (round.Guided && round.Info != null && round.GoalVector.sqrMagnitude > 1e-8f)
                return Vector3.RotateTowards(forward, round.GoalVector, Mathf.Max(0, round.Info.TurnSpeed) * dt, 0).normalized;
            return forward;
        }

        internal static float TargetCaliber(LiveRound round)
        {
            var c = round.Info.Caliber;
            return c > 0 && ArenaMSettings.Finite(c) ? c : round.Info.Radius * 2000f;
        }

        internal bool Observe(LiveRound round, float dt)
        {
            var c = ArenaSettings.Current;
            if (!c.enabled || Fault || Owner.Destroyed || round.Info == null || round.ShotInfo == null || round.IsSpall || round.Shooter == Owner || ReferenceEquals(round.ShotInfo.Shooter, Owner))
                return false;
            float speed = SpeedOf(round);
            if (!ArenaMSettings.Finite(speed) || speed <= 0)
                return false;
            var point = round.transform.position;
            var direction = StepDirection(round, dt);
            float size = TargetCaliber(round);
            // Use the mean authored launch location, so the detection sphere follows the
            // real turret and cannot inherit the old stock turret's displaced origin.
            Vector3 centre = Frame.TransformPoint(launchCentre);
            // Swept entry preserves detection even when a high-speed round crosses both
            // configured radii in one update.
            if ((point - centre).sqrMagnitude > c.detectionRadius * c.detectionRadius && (!Approach(point, direction, centre, c.detectionRadius, c.maximumMissDistance, out var detectedAt) || detectedAt > speed * dt))
                return false;
            bool approach = Approach(point, direction, centre, c.interceptRadius, c.maximumMissDistance, out var entry);
            if (attempts.TryGetValue(round, out var attempt) && attempt.Shot != round.ShotInfo)
            {
                attempts.Remove(round);
                attempt = null;
            }

            if (attempt != null)
            {
                if (!attempt.Pending)
                    return false;
                if (Time.time - attempt.Launched > .4f)
                {
                    attempt.Pending = false;
                    return false;
                }

                if (!approach || entry > speed * dt)
                    return false;
                attempt.Pending = false;
                var contact = point + direction.normalized * entry;
                if (c.effects)
                {
                    ArenaEffects.Countermeasure(round.Info, attempt.Origin, attempt.Axis, contact);
                    if (attempt.Success)
                        ArenaEffects.Burst(round.Info, contact, direction);
                }

                if (!attempt.Success)
                    return false;
                Finish(round, contact, Owner);
                return true;
            }

            float chance = c.Chance(speed);
            if (chance <= 0)
                return false;
            if (!ArenaMSettings.Finite(size) || size < c.minimumCaliberMm)
                return false;
            if (!approach)
                return false;
            if (entry > speed * (dt + c.launchLeadSeconds))
                return false;
            var intercept = point + direction.normalized * entry;
            int index = Select(intercept, c);
            if (index < 0)
                return false;
            var slot = Slots[index];
            if (!ClearPath(point, intercept) || !ClearPath(slot.Launch.position, intercept))
                return false;
            bool success = chance >= 1 || UnityEngine.Random.value < chance;
            attempt = new Attempt
            {
                Shot = round.ShotInfo,
                Pending = true,
                Success = success,
                Launched = Time.time,
                Origin = slot.Launch.position,
                Axis = slot.Launch.forward
            };
            attempts[round] = attempt;
            // Every launched round is physically spent, including a failed interception.
            if (c.effects)
                ArenaEffects.Launch(slot.Model, slot.Launch.position, slot.Launch.forward, round.Info);
            round.Story?.TryAddStoryEvent("Arena-M countermeasure: " + slot.Anchor.Bone);
            slot.State.Spend();
            panelFlashes[index] = Time.time + 1.5f;
            MelonLoader.MelonLogger.Msg("[ARENA_M_LAUNCH] " + slot.Anchor.Model + " bone=" + slot.Anchor.Bone + " speed=" + speed.ToString("F0") + " mode=" + c.mode + " chance=" + (chance * 100).ToString("F1") + " success=" + success + " remaining=" + Slots.Count(s => !s.State.Spent));
            if (entry > speed * dt)
                return false;
            attempt.Pending = false;
            if (c.effects)
            {
                ArenaEffects.Countermeasure(round.Info, attempt.Origin, attempt.Axis, intercept);
                if (success)
                    ArenaEffects.Burst(round.Info, intercept, direction);
            }

            if (!success)
                return false;
            Finish(round, intercept, Owner);
            return true;
        }

        internal static void RegisterInAfterActionReport(LiveRound rd)
        {
            if (rd == null)
                return;
            if (rd.ShotInfo != null)
            {
                rd.ShotInfo.IsHit = true;
                rd.ShotInfo.StopPosition = rd.transform.position;
                rd.ShotInfo.Story = rd.Story;
            }

            var addEvent = typeof(LiveRound).GetMethod("AddEvent", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
            if (addEvent != null)
                addEvent.Invoke(rd, new object[] { "T-80BVRM interception" });
        }
        internal static void Finish(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            round.transform.position = contact;
            // Like the community Trophy implementation, defeat the incoming warhead
            // without invoking its damaging HE blast; effects are independent particles.
            failed.SetValue(round, true);
            impactCount.SetValue(round, 1);
            nonTerrainFx.SetValue(round, true);
            try
            {
                RecordInterception(round, contact, protectedVehicle);
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Msg("[ARENA_M] replay frame unavailable: " + e);
            }

            try
            {
                round.Detonate();
            }
            finally
            {
                round.ForceDestroy();
            }

            MelonLoader.MelonLogger.Msg("[ARENA_M_INTERCEPT] stopped at " + contact.ToString("F2") + " nativeTermination=1 damagingWarheadBlast=0");
        }

        internal static void RecordInterception(LiveRound round, Vector3 contact, Vehicle protectedVehicle)
        {
            var shot = round.ShotInfo;
            if (shot == null)
                return;
            RegisterInAfterActionReport(round);
            // An APS stops the round before penCheck creates a terminal frame. AAR needs
            // that frame and the protected unit for its hit/player filters and poses.
            // This is a non-damaging interception record, with no armor penetration.
            var parent = protectedVehicle != null ? protectedVehicle.transform : null;
            // The shot-camera replay requires an approach leg before its terminal leg.
            if (shot.AllShotFrames.Count == 0)
                shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(shot.StartPosition, shot.StartPosition, round.transform.forward, null, null, null, false));
            // Use the native serializable frame directly, without NotifyStruck: APS
            // metadata must not generate an artificial physical hit/AI damage response.
            shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(contact) : contact, contact, round.transform.forward, parent, null, protectedVehicle, false));
            // Visual-only disrupted HEAT jet. Native serializable frames survive AAR
            // reload, but never invoke HeatJet, penetration, blast or NotifyStruck.
            if (round.Info.Category == AmmoType.AmmoCategory.ShapedCharge)
            {
                var direction = round.transform.forward.normalized;
                var side = Vector3.Cross(direction, Vector3.up).normalized;
                for (int i = 1; i <= 6; i++)
                {
                    var point = contact + direction * (i * .85f) + side * (i % 2 == 0 ? -.10f : .08f) * i;
                    shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(point) : point, point, direction, parent, null, null, true));
                }
            }

            if (protectedVehicle != null)
            {
                shot.RegisterUnitToStatusList(protectedVehicle, false);
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == protectedVehicle)
                {
                    shot.HitPlayerUnit = true;
                    shot.HitPlayerUnitFirst = shot.HitUnits.Count == 1;
                }
            }

            shot.StopPosition = contact;
            shot.Distance = Vector3.Distance(shot.StartPosition, contact);
            shot.ForceUnitPoses();
            shot.TempUnitPoses = false;
            MelonLoader.MelonLogger.Msg("[ARENA_M_AAR] terminalFrames=" + shot.AllShotFrames.Count + " poses=" + shot.UnitPoses.Count + " protectedUnit=" + (protectedVehicle != null ? protectedVehicle.UniqueName : "none") + " hitPlayer=" + shot.HitPlayerUnit + " damaging=" + shot.IsDamagingShot);
        }

        public static bool BeforeRound(LiveRound __instance, float dt)
        {
            if (rigs.Count == 0 || __instance == null || __instance.Pooled || __instance.IsDestroyed || __instance.IsSpall || !ArenaMSettings.Finite(dt) || dt <= 0 || Time.timeScale == 0 || (detonated != null && (bool)detonated.GetValue(__instance)))
                return true;
            for (int i = 0; i < rigs.Count; i++)
            {
                var rig = rigs[i];
                if (rig == null || !rig.isActiveAndEnabled || rig.faulted)
                    continue;
                try
                {
                    if (rig.Observe(__instance, dt))
                        return false;
                }
                catch (Exception e)
                {
                    rig.faulted = true;
                    MelonLoader.MelonLogger.Msg("[ARENA_M] interception stopped on this vehicle: " + e);
                }
            }

            return true;
        }

        void OnDestroy()
        {
            rigs.Remove(this);
            foreach (var slot in Slots)
                if (slot.State) slot.State.Restore();

            foreach (var cassette in cassettes)
                if (cassette) Destroy(cassette);
            attempts.Clear();
        }
    }
}
