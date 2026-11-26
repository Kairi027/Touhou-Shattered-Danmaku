using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    // World XY holds the original map coordinates. Height extends along negative Z.
    public sealed class LakeMesh : MonoBehaviour
    {
        static Material solid, water;
        Mesh mesh;
        void OnDestroy()
        {
            if (mesh)
                Destroy(mesh);
        }

        internal sealed class Shape
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();
            readonly bool flatColor;
            internal Shape(bool flatColor = false) => this.flatColor = flatColor;
            static readonly Vector3 Light = new Vector3(-.45f, .85f, -.3f).normalized;
            void Face(Vector3 a, Vector3 b, Vector3 c, Color color, float shade)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                var tone = .75f + Mathf.Max(0, Vector3.Dot(normal, Light)) * .27f;
                if (!flatColor)
                    color *= tone * shade;
                color.a = 1;
                int index = vertices.Count;
                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);
                Add(a, color);
                Add(b, color);
                Add(c, color);
            }

            void Add(Vector3 p, Color color)
            {
                vertices.Add(new Vector3(p.x, p.z, -p.y));
                colors.Add(color);
            }

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float shade = 1)
            {
                Face(a, b, c, color, shade);
                Face(a, c, d, color, shade);
            }

            internal void Ring(Vector2[] outline, Vector2 center, float bottom, float top, float bottomScale, float topScale, Color upper, Color sides, float peak = 0)
            {
                for (int i = 0; i < outline.Length; i++)
                {
                    var a = outline[i] - center;
                    var b = outline[(i + 1) % outline.Length] - center;
                    var aTop = Point(center + a * topScale, top);
                    var bTop = Point(center + b * topScale, top);
                    Quad(Point(center + a * bottomScale, bottom), Point(center + b * bottomScale, bottom), bTop, aTop, sides, .86f + (i % 4) * .046f);
                    Face(aTop, bTop, Point(center, top + peak), upper, .94f + (i % 5) * .018f);
                }
            }

            internal static Vector3 Point(Vector2 p, float height) => new Vector3(p.x, height, p.y);
            internal void Frustum(float x, float z, float bottom, float top, float rx, float rz, float taper, Color color, int sides = 8, float angle = 0, float peak = 0)
            {
                var center = new Vector2(x, z);
                var ring = new Vector2[sides];
                for (int i = 0; i < sides; i++)
                {
                    float phase = angle - i * Mathf.PI * 2 / sides;
                    ring[i] = center + new Vector2(Mathf.Cos(phase) * rx, Mathf.Sin(phase) * rz);
                }

                Ring(ring, center, bottom, top, 1, taper, color, color, peak);
            }

            internal void Box(float x, float z, float bottom, float top, float width, float length, Color color)
            {
                float w = width * .5f, l = length * .5f;
                var outline = new[]{new Vector2(x - w, z - l), new Vector2(x - w, z + l), new Vector2(x + w, z + l), new Vector2(x + w, z - l)};
                Ring(outline, new Vector2(x, z), bottom, top, 1, 1, color, color);
            }

            internal void Imported(float[] positions, int[] indices, Vector3 size, Vector3 offset, float yaw, Color color)
            {
                var rotate = Quaternion.AngleAxis(yaw, Vector3.up);
                Vector3 PointAt(int index)
                {
                    int i = index * 3;
                    return offset + rotate * Vector3.Scale(new Vector3(positions[i], positions[i + 1], positions[i + 2]), size);
                }

                for (int i = 0; i < indices.Length; i += 3)
                    Face(PointAt(indices[i]), PointAt(indices[i + 1]), PointAt(indices[i + 2]), color, .96f + (i % 13) * .006f);
            }

            internal MeshRenderer AddTo(Transform parent, string name, int order, bool animateWater = false)
            {
                var child = new GameObject(name);
                child.transform.SetParent(parent, false);
                var resource = child.AddComponent<LakeMesh>();
                resource.mesh = new Mesh{name = name};
                if (vertices.Count > ushort.MaxValue)
                    resource.mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                resource.mesh.SetVertices(vertices);
                resource.mesh.SetColors(colors);
                resource.mesh.SetTriangles(triangles, 0);
                resource.mesh.RecalculateBounds();
                child.AddComponent<MeshFilter>().sharedMesh = resource.mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                if (!solid)
                {
                    var shader = Resources.Load<Shader>("关卡地图/LakeVolume");
                    solid = new Material(shader)
                    {name = "雾之湖 · 景物"};
                    water = new Material(shader)
                    {name = "雾之湖 · 流水"};
                    water.SetFloat("_Water", 1);
                }

                renderer.sharedMaterial = animateWater ? water : solid;
                renderer.sortingOrder = order;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return renderer;
            }
        }
    }
}
