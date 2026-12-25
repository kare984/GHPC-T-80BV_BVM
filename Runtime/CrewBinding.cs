using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.PhysicsHelpers;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        // Segment the four supplied inspection meshes in their model frame.
        // Keep the original game body-part identities and injury events.
        sealed class Body
        {
            internal string role;
            internal Vector3 head, chest, hips;
            internal Vector3[] elbow, palm, knee, ankle, toe;
        }
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        Body Person(string role)
        {
            var art = view.InteriorArt[role.ToLowerInvariant() + "_xray"];
            var bounds = art.sharedMesh.bounds;
            var center = bounds.center + art.transform.localPosition;
            var high = center.y + bounds.extents.y;
            bool driver = role == "Driver";
            var verts = art.sharedMesh.vertices;
            Vector3 head = Vector3.zero;
            int count = 0;
            for (int i = 0; i < verts.Length / 2; i++)
            {
                var p = verts[i] + art.transform.localPosition;
                if (p.y < high - .19f)
                    continue;
                head += p;
                count++;
            }
            head /= Mathf.Max(1, count);
            head.y = high - .122f;
            var forward = Vector3.forward;
            var right = Vector3.right;
            var body = new Body
            {
                role = role,
                head = head,
                chest = head - Vector3.up * (driver ? .22f : .29f) + forward * (driver ? .125f : .028f),
                hips = head - Vector3.up * (driver ? .46f : .62f) + forward * (driver ? .25f : .02f),
                elbow = new Vector3[2],
                palm = new Vector3[2],
                knee = new Vector3[2],
                ankle = new Vector3[2],
                toe = new Vector3[2]
            };
            for (int i = 0; i < 2; i++)
            {
                Vector3 outboard = right * (i == 0 ? -1 : 1);
                body.elbow[i] = body.chest + outboard * .235f - Vector3.up * .163f + forward * .064f;
                body.palm[i] = body.chest + outboard * .23f - Vector3.up * .127f + forward * .318f;
                body.knee[i] = body.hips + outboard * .142f + forward * .397f - Vector3.up * (driver ? .018f : .063f);
                body.ankle[i] = body.knee[i] + forward * (driver ? .297f : .037f) - Vector3.up * (driver ? .152f : .365f);
                body.toe[i] = body.ankle[i] + forward * .14f - Vector3.up * .056f;
            }
            return body;
        }
        int crewCount;
        sealed class Segment
        {
            internal string name;
            internal Vector3 start, axis;
            internal float inv, radius;
            internal readonly List<int> indices = new List<int>();
            internal float Distance(Vector3 p)
            {
                var v = p - start;
                return (v - axis * Mathf.Clamp01(Vector3.Dot(v, axis) * inv)).magnitude - radius;
            }
        }
        void BindCrew(NativeHitMask mask, RaycastColliderGroup[] groups)
        {
            foreach (var person in new[] { Person("Driver"), Person("Commander"), Person("Gunner") })
            {
                var role = person.role;
                var group = groups.Single(g => g.name == role);
                var body = mask.Members(group).Where(c => c && c.name.StartsWith("hitzone ", StringComparison.Ordinal))
                    .ToDictionary(c => c.name.Substring(8), c => c.GetComponent<DC>());
                if (body.Count != 33 || body.Values.Any(d => !d || d.Unit != owner))
                    throw new InvalidDataException(role + " crew health");
                var art = view.InteriorArt[role.ToLowerInvariant() + "_xray"];
                var parent = art.transform.parent;
                var segments = new List<Segment>();
                void Surface(string name, Vector3 a, Vector3 b, float radius)
                {
                    segments.Add(new Segment { name = name, start = a, axis = b - a, inv = 1f / Mathf.Max(1e-8f, (b - a).sqrMagnitude), radius = radius });
                }
                void Inside(string name, Vector3 a, Vector3 b, float radius)
                {
                    var go = Location(parent, role + " " + name);
                    go.transform.localPosition = (a + b) * .5f;
                    go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                    var hit = go.AddComponent<CapsuleCollider>();
                    hit.radius = radius;
                    hit.height = Vector3.Distance(a, b) + radius * 2;
                    Connect(hit, body[name]);
                    crewCount++;
                }
                var head = person.head;
                var chest = person.chest;
                var hips = person.hips;
                var neck = Vector3.Lerp(head, chest, .49f);
                var waist = Vector3.Lerp(chest, hips, .55f);
                var shoulder = Vector3.Lerp(chest, neck, .47f);
                Surface("head", head, head + Vector3.up * .065f, .09f);
                Surface("jaw", head + P(0, -.072f, .065f), head + P(0, -.047f, .045f), .059f);
                Surface("neck", neck, neck + Vector3.up * .038f, .076f);
                Surface("spine2 (torso)", Vector3.Lerp(chest, neck, .22f), chest, .136f);
                Surface("spine1", Vector3.Lerp(chest, waist, .54f), waist, .136f);
                Surface("hips", Vector3.Lerp(hips, waist, .34f), hips, .141f);
                for (int i = 0; i < 2; i++)
                {
                    string side = i == 0 ? "left " : "right ";
                    float sign = i == 0 ? -1 : 1;
                    var offset = Vector3.right * sign;
                    var sh = shoulder + offset * .19f;
                    var elbow = person.elbow[i];
                    var palm = person.palm[i];
                    var hip = hips + offset * .105f;
                    var knee = person.knee[i];
                    var ankle = person.ankle[i];
                    var toe = person.toe[i];
                    Surface(side + "shoulder", sh, sh - Vector3.up * .034f, .088f);
                    Surface(side + "arm", sh, elbow, .068f);
                    Surface(side + "forearm", elbow, palm, .055f);
                    Surface(side + "hand", palm, palm + (palm - elbow).normalized * .054f, .062f);
                    Surface(side + "upleg", hip, knee, .102f);
                    Surface(side + "leg", knee, ankle, .078f);
                    Surface(side + "foot", ankle, toe, .079f);
                    var eye = head + offset * .031f + P(0, .013f, .069f);
                    Inside(side + "eye", eye, eye + Vector3.forward * .01f, .012f);
                    var lung = chest + offset * .069f;
                    Inside(i == 0 ? "lung L" : "lung R", lung - Vector3.up * .061f, lung + Vector3.up * .035f, .045f);
                }
                Inside("brain", head + P(0, .016f, -.015f), head + P(0, .06f, -.015f), .057f);
                Inside("brainstem", head + P(0, -.051f, -.03f), head + P(0, -.023f, -.03f), .018f);
                Inside("heart", chest + P(-.031f, -.048f, .035f), chest + P(-.019f, -.009f, .033f), .036f);
                Inside("guts", waist, Vector3.Lerp(waist, hips, .4f), .086f);
                string[] spine = { "spinal 1 (spine above arms)", "spinal 2", "spinal 3 (spine below arms)", "spinal 4", "spinal 5" };
                for (int i = 0; i < spine.Length; i++)
                {
                    var z = Vector3.back * .052f;
                    Inside(spine[i], Vector3.Lerp(neck, hips, i * .2f) + z, Vector3.Lerp(neck, hips, (i + .84f) * .2f) + z, .017f);
                }
                var vertices = art.sharedMesh.vertices;
                var faces = art.sharedMesh.triangles;
                int n = vertices.Length / 2;
                Array.Resize(ref vertices, n);
                for (int i = 0; i < n; i++)
                    vertices[i] += art.transform.localPosition;
                for (int i = 0; i < faces.Length / 2; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    var p = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                    Segment best = null;
                    float least = float.PositiveInfinity;
                    foreach (var candidate in segments)
                    {
                        float f = candidate.Distance(p);
                        if (f < least)
                        {
                            least = f;
                            best = candidate;
                        }
                    }
                    best.indices.Add(a);
                    best.indices.Add(b);
                    best.indices.Add(c);
                }
                foreach (var s in segments)
                {
                    if (s.indices.Count == 0)
                    {
                        Inside(s.name, s.start, s.start + s.axis, s.radius * .65f);
                        continue;
                    }
                    var go = Location(parent, role + " " + s.name);
                    var hit = go.AddComponent<MeshCollider>();
                    hit.sharedMesh = Section(go.name, vertices, s.indices);
                    Connect(hit, body[s.name]);
                    crewCount++;
                }
            }
            if (crewCount != 99)
                throw new InvalidDataException("Incomplete crew");
        }
    }
}
