using System;
using System.IO;
using GHPC.Vehicle;
using NWH.WheelController3D;
using UnityEngine;

namespace Kare.BV
{
    internal sealed class GroundFit
    {
        readonly float[] supports = new float[12];
        readonly Transform body, model;
        float offset;
        bool calibrated;
        public float Offset => offset;
        public int Samples
        {
            get; private set;
        }
        public GroundFit(Transform vehicle, Transform root)
        {
            body = vehicle;
            model = root;
        }
        public void Step(RunningGear left, RunningGear right, float dt)
        {
            int n = left.Sample(body, supports, 0);
            Samples = right.Sample(body, supports, n);
            if (Samples >= 4)
            {
                Array.Sort(supports, 0, Samples);
                float median = (supports[Samples / 2] + supports[(Samples - 1) / 2]) * .5f;
                // Keep the common offset separate from each arm's articulation.
                // Allow the body to heave, but never calibrate from a wheel in free fall.
                float target = Mathf.Clamp(median, -.38f, .28f);
                if (!calibrated)
                {
                    offset = target;
                    calibrated = true;
                }
                else if (dt > 0f)
                    offset = Mathf.Lerp(offset, target, 1f - Mathf.Exp(-3.5f * dt));
                model.localPosition = new Vector3(0, offset, model.localPosition.z);
            }
            left.Step(dt, offset);
            right.Step(dt, offset);
        }
    }

    internal sealed class RunningGear
    {
        static readonly string[] Suffix = { "01", "02", "03", "04", "05", "06", "front", "drive", "top_01", "top_02", "top_03", "top_04", "top_05" };
        static readonly int TextureST = Shader.PropertyToID("_MainTex_ST");
        readonly ExteriorRig.Node[] wheels = new ExteriorRig.Node[13], arms = new ExteriorRig.Node[6];
        readonly Coupler[] links = new Coupler[6];
        readonly Vector3[] centers = new Vector3[13];
        readonly float[] radii = new float[13], angle = new float[13], applied = new float[6],
            longitudinal = new float[6], armAngle = new float[6], stations = new float[6],
            floor = new float[6], ground = new float[6], springRest = new float[6];
        readonly bool[] contact = new bool[6], hasSpring = new bool[6];
        readonly WheelController[] sources = new WheelController[6];
        readonly RaycastHit[] hits = new RaycastHit[12];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        readonly Transform hull;
        readonly int first;
        readonly MeshFilter filter;
        readonly Mesh sourceMesh;
        readonly Renderer renderer;
        readonly Vector3[] initial, vertices;
        readonly Motion.Blend[] weights;
        readonly Vector3 sample;
        Mesh track;
        Vector3 previous;
        float phase;
        public bool Moved
        {
            get; private set;
        }
        public bool Flexed
        {
            get; private set;
        }
        public float WorstGap
        {
            get; private set;
        }
        public float TravelRange
        {
            get; private set;
        }
        public int SourceCount
        {
            get
            {
                int n = 0;
                foreach (var s in sources)
                    if (s != null)
                        n++;
                return n;
            }
        }

        public RunningGear(ExteriorRig rig, string side)
        {
            hull = rig.root;
            first = side == "l" ? 0 : 6;
            for (int i = 0; i < 13; ++i)
            {
                string id = side + "_" + Suffix[i];
                string key = "wheel_" + id;
                var wheel = wheels[i] = rig[i < 6 ? "bone_" + key : key];
                centers[i] = wheel.pivot;
                var ext = rig.Mesh(key).GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                radii[i] = (ext.y + ext.z) * .5f;
                if (!Motion.Finite(radii[i]) || radii[i] < .04f)
                    throw new InvalidDataException("Bad wheel bounds " + id);
                if (i >= 6)
                    continue;
                stations[i] = centers[i].z;
                string stem = "bone_suspension_" + id;
                arms[i] = rig[stem];
                if (i == 0 || i == 1 || i == 5)
                {
                    var top = rig[stem + "_01"];
                    var lower = rig[stem + "_02"];
                    links[i] = new Coupler(top, lower, arms[i]);
                }
            }
            sample = new Vector3(centers[0].x, 0f, 0f);
            previous = hull.TransformPoint(sample);
            string beltName = "track_" + side;
            var belt = rig.Mesh(beltName);
            filter = belt.GetComponent<MeshFilter>();
            renderer = belt.GetComponent<MeshRenderer>();
            sourceMesh = filter.sharedMesh;
            initial = sourceMesh.vertices;
            vertices = (Vector3[])initial.Clone();
            weights = new Motion.Blend[initial.Length];
            for (int j = 0; j < 6; j++)
                floor[j] = float.PositiveInfinity;
            for (int i = 0; i < initial.Length; ++i)
            {
                Vector3 p = initial[i] + rig[beltName].pivot;
                weights[i] = Motion.TrackBlend(p.y, p.z, stations, centers[6].z, centers[7].z);
                for (int j = 0; j < 6; j++)
                    if (Mathf.Abs(p.z - stations[j]) < .16f)
                        floor[j] = Mathf.Min(floor[j], p.y);
            }
            for (int j = 0; j < 6; j++)
                if (!Motion.Finite(floor[j]))
                    throw new InvalidDataException("Missing track sole " + side + j);
        }
        public void Bind(WheelController[] controllers, Vehicle owner)
        {
            // Prefer named visuals, then use the local station for differently named rigs.
            for (int pass = 0; pass < 2; ++pass)
                foreach (var c in controllers)
                {
                    if (c == null || c.wheel == null || c.GetComponentInParent<Vehicle>(true) != owner)
                        continue;
                    int index = Motion.Station(c.wheel.visual != null ? c.wheel.visual.name : null);
                    if (index < 0)
                        index = Motion.Station(c.name);
                    if ((index < 0) != (pass == 1))
                        continue;
                    if (index < 0)
                    {
                        Vector3 p = hull.InverseTransformPoint(c.wheel.worldPosition);
                        if (!Plausible(p))
                            continue;
                        float best = .50f;
                        for (int j = 0; j < 6; ++j)
                        {
                            float d = Mathf.Abs(p.z - stations[j]);
                            if (d < best)
                            {
                                best = d;
                                index = first + j;
                            }
                        }
                    }
                    int slot = index - first;
                    if (slot < 0 || slot >= 6 || sources[slot] == c)
                        continue;
                    if (sources[slot] != null && (pass == 1 || sources[slot].isActiveAndEnabled))
                        continue;
                    if (Array.IndexOf(sources, c) >= 0)
                        continue;
                    sources[slot] = c;
                    hasSpring[slot] = false;
                }
        }
        bool Plausible(Vector3 p) => Mathf.Abs(p.x - sample.x) < .85f && Mathf.Abs(p.y - .43f) < .85f && Mathf.Abs(p.z) < 4f;


        // Sample along the local suspension direction, independent of native renderer state.
        public int Sample(Transform body, float[] supports, int n)
        {
            Vector3 up = body.up;
            int surfaceMask = (1 << GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN) | 1;
            for (int i = 0; i < 6; ++i)
            {
                var c = sources[i];
                var hit = (c != null && c.isGrounded) ? c.wheelHit : null;
                int mask = surfaceMask;
                if (hit != null && hit.valid && hit.raycastHit.collider != null)
                    mask |= 1 << hit.raycastHit.collider.gameObject.layer;
                Vector3 point = body.TransformPoint(new Vector3(centers[i].x, .58f, centers[i].z + longitudinal[i] + hull.localPosition.z));
                int count = Physics.RaycastNonAlloc(point, -up, hits, 1.21f, mask, QueryTriggerInteraction.Ignore);
                float y = float.NegativeInfinity;
                for (int j = 0; j < count; ++j)
                {
                    var h = hits[j];
                    if (h.collider == null || h.collider.transform.IsChildOf(body) || Vector3.Dot(h.normal, up) < .35f)
                        continue;
                    float local = body.InverseTransformPoint(h.point).y;
                    if (local < .4f && local > y)
                        y = local;
                }
                if (!Motion.Finite(y) && hit != null && hit.valid)
                {
                    Vector3 p = body.InverseTransformPoint(hit.groundPoint);
                    if (Mathf.Abs(p.x - sample.x) < .75f && Mathf.Abs(p.z - stations[i] - hull.localPosition.z) < .75f && Mathf.Abs(p.y) < .55f)
                        y = p.y;
                }
                contact[i] = Motion.Finite(y);
                if (!contact[i])
                    continue;
                ground[i] = y - floor[i];
                // Do not pull the model down while the physics vehicle is airborne.
                if (ground[i] > -.39f && ground[i] < .28f && (c == null || c.isGrounded || ground[i] > -.22f))
                    supports[n++] = ground[i];
                if (c != null && c.spring != null && c.isGrounded && !hasSpring[i])
                {
                    springRest[i] = c.spring.length;
                    hasSpring[i] = true;
                }
            }
            return n;
        }

        public void Step(float dt, float offset)
        {
            Vector3 now = hull.TransformPoint(sample);
            float delta = Vector3.Dot(now - previous, hull.forward);
            previous = now;
            if (dt <= 0f)
                return;
            float speed = 0;
            int n = 0;
            bool dirty = false;
            WorstGap = 0;
            float lo = 1f, hi = -1f;
            for (int i = 0; i < 6; ++i)
            {
                var c = sources[i];
                if (c != null && c.wheel != null && c.isActiveAndEnabled)
                {
                    float v = c.wheel.rpm * c.wheel.tireRadius * (2f * Mathf.PI / 60f);
                    if (Mathf.Abs(v) < 50f)
                    {
                        speed += v;
                        ++n;
                    }
                }
                float lift = contact[i] ? ground[i] - offset : 0f;
                if (!contact[i] && hasSpring[i] && c != null && c.spring != null)
                    lift = springRest[i] - c.spring.length;
                if (!Motion.Finite(lift))
                    lift = 0;
                // The axle moves on an arc about its own bone. Road wheel and
                // lower shock are children of the arm in the original armature.
                Vector3 radius = centers[i] - arms[i].pivot;
                float desired = Motion.ArmDegrees(radius.y, radius.z, lift);
                float a = Mathf.Lerp(armAngle[i], desired, 1f - Mathf.Exp(-60f * dt));
                if (Mathf.Abs(a - armAngle[i]) > .015f)
                {
                    dirty = true;
                    armAngle[i] = a;
                    arms[i].Pitch(a);
                    Vector3 shift = Quaternion.AngleAxis(a, Vector3.right) * radius - radius;
                    applied[i] = shift.y;
                    longitudinal[i] = shift.z;
                    links[i]?.Update(shift, a);
                }
                lo = Mathf.Min(lo, applied[i]);
                hi = Mathf.Max(hi, applied[i]);
                if (contact[i])
                    WorstGap = Mathf.Max(WorstGap, Mathf.Abs(offset + applied[i] - ground[i]));
            }
            TravelRange = hi - lo;
            if (TravelRange > .008f)
                Flexed = true;
            if (dirty)
            {
                if (track == null)
                {
                    track = UnityEngine.Object.Instantiate(sourceMesh);
                    track.MarkDynamic();
                    filter.sharedMesh = track;
                }
                for (int i = 0; i < vertices.Length; ++i)
                {
                    vertices[i].y = initial[i].y + weights[i].Offset(applied);
                    vertices[i].z = initial[i].z + weights[i].Offset(longitudinal);
                }
                track.vertices = vertices;
                track.RecalculateBounds();
                UpdateBelt();
            }
            float distance = Motion.Travel(delta, n == 0 ? 0f : speed / n, dt);
            if (distance == 0f && !dirty)
                return;
            if (Mathf.Abs(distance) > .0005f)
                Moved = true;
            for (int i = 0; i < wheels.Length; ++i)
            {
                angle[i] = Mathf.Repeat(angle[i] + Motion.Roll(distance, radii[i]), 360f);
                wheels[i].Pitch(angle[i] - (i < 6 ? armAngle[i] : 0f));
            }
            if (distance == 0f)
                return;
            phase = Motion.Phase(phase, distance);
            renderer.GetPropertyBlock(properties);
            properties.SetVector(TextureST, new Vector4(1f, 1f, 0f, phase));
            renderer.SetPropertyBlock(properties);
        }


        // The collision belt is a closed strip with one station per authored
        // edge. Share the axle interpolation with the tread vertices. Ignore
        // sub-centimetre residuals so a parked vehicle never recooks at rest.
        MeshCollider beltHit;
        Mesh beltMesh;
        Vector3[] beltRest, beltPose;
        Motion.Blend[] beltWeights;
        float[] lastHeight, lastTravel;

        internal void AttachBelt(MeshCollider value)
        {
            beltHit = value;
            beltMesh = value.sharedMesh;
            beltRest = beltMesh.vertices;
            beltPose = (Vector3[])beltRest.Clone();
            beltWeights = new Motion.Blend[beltRest.Length];
            lastHeight = new float[applied.Length];
            lastTravel = new float[applied.Length];
            int axleCount = applied.Length;
            for (int i = 0; i < beltRest.Length; ++i)
            {
                var v = beltRest[i];
                beltWeights[i] = Motion.TrackBlend(v.y, v.z, stations, centers[axleCount].z, centers[axleCount + 1].z);
            }
            beltHit.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
        }

        void UpdateBelt()
        {
            if (!beltHit || !beltMesh)
                return;
            bool moved = false;
            for (int j = 0; j < applied.Length; ++j)
            {
                float dy = applied[j] - lastHeight[j], dz = longitudinal[j] - lastTravel[j];
                if (dy * dy + dz * dz > .008f * .008f)
                    moved = true;
            }
            if (!moved)
                return;
            for (int j = 0; j < applied.Length; ++j)
            {
                lastHeight[j] = applied[j];
                lastTravel[j] = longitudinal[j];
            }
            for (int j = 0; j < beltPose.Length; ++j)
            {
                beltPose[j].y = beltRest[j].y + beltWeights[j].Offset(applied);
                beltPose[j].z = beltRest[j].z + beltWeights[j].Offset(longitudinal);
            }
            beltMesh.vertices = beltPose;
            beltMesh.RecalculateBounds();
            beltHit.sharedMesh = beltMesh;
        }

        public void Release()
        {
            if (track == null)
                return;
            if (filter != null)
                filter.sharedMesh = sourceMesh;
            UnityEngine.Object.Destroy(track);
        }
    }
}
