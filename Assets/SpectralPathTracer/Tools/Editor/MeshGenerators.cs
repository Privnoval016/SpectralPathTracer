using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Menu items that build the generated meshes the scenes use, so every one can be rebuilt from code.
     * </summary>
     */
    public static class MeshGenerators
    {
        #region Constants

        private const string Folder = "Assets/SpectralPathTracer/Meshes/";
        private const int Segments = 128; // slices around a solid of revolution, smooth at 1080p
        private const float CreaseCos = 0.77f; // profile corners sharper than about 40 degrees keep hard edges

        #endregion

        [MenuItem("Tools/Spectral Path Tracer/Meshes/Compact Disc")]
        public static void CompactDisc()
        {
            // a flat ring 12 cm across with the 15 mm hole, facing up
            const float inner = 0.0075f;
            const float outer = 0.06f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < Segments; i++)
            {
                float angle = 2f * Mathf.PI * i / Segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(direction * inner);
                vertices.Add(direction * outer);
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);

                int j = (i + 1) % Segments;
                triangles.AddRange(new[] { 2 * i, 2 * j, 2 * i + 1, 2 * j, 2 * j + 1, 2 * i + 1 });
            }


            Save("CompactDisc", vertices, normals, triangles);
        }

        [MenuItem("Tools/Spectral Path Tracer/Meshes/Tumbler And Water")]
        public static void TumblerAndWater()
        {
            // a drinking glass as a closed profile in (radius, height), walked so the glass is on its left
            var glass = new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0.0305f, 0f),
                new Vector2(0.032f, 0.0015f), // the base's rounded edge
                new Vector2(0.036f, 0.1f), // the outer wall flares toward the top
                new Vector2(0.0358f, 0.1009f),
                new Vector2(0.0348f, 0.1014f), // the rounded rim
                new Vector2(0.0338f, 0.1009f),
                new Vector2(0.0336f, 0.1f),
                new Vector2(0.0298f, 0.0085f), // the inner wall down to the thick base
                new Vector2(0.0292f, 0.008f),
                new Vector2(0f, 0.008f)
            };

            // the water stands half a millimeter off the glass since glass touching water would be glass inside glass
            var water = new List<Vector2>
            {
                new Vector2(0f, 0.0085f),
                new Vector2(0.0289f, 0.0085f),
                new Vector2(0.0315f, 0.07f),
                new Vector2(0f, 0.07f)
            };

            Save("Tumbler", Lathe(glass));
            Save("TumblerWater", Lathe(water));
        }

        #region Helpers

        /**
         * <summary>
         * Spins a closed profile around the y axis into a solid, smooth around and creased at sharp profile corners.
         * </summary>
         * <param name="profile">Points in (radius, height), walked with the solid on the left, starting and ending on the axis.</param>
         * <returns>The vertices, normals and triangles.</returns>
         */
        private static (List<Vector3>, List<Vector3>, List<int>) Lathe(List<Vector2> profile)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            // the last edge runs along the axis so it never spins into a surface
            for (int e = 0; e < profile.Count - 1; e++)
            {
                Vector2 a = profile[e];
                Vector2 b = profile[e + 1];
                Vector2 normalA = ProfileNormal(profile, e, true);
                Vector2 normalB = ProfileNormal(profile, e + 1, false);

                int start = vertices.Count;
                for (int i = 0; i <= Segments; i++)
                {
                    float angle = 2f * Mathf.PI * i / Segments;
                    float c = Mathf.Cos(angle);
                    float s = Mathf.Sin(angle);
                    vertices.Add(new Vector3(a.x * c, a.y, a.x * s));
                    vertices.Add(new Vector3(b.x * c, b.y, b.x * s));
                    normals.Add(new Vector3(normalA.x * c, normalA.y, normalA.x * s).normalized);
                    normals.Add(new Vector3(normalB.x * c, normalB.y, normalB.x * s).normalized);
                }

                for (int i = 0; i < Segments; i++)
                {
                    int v = start + 2 * i;
                    triangles.AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
                }
            }


            return (vertices, normals, triangles);
        }

        /**
         * <summary>
         * The outward normal at one end of a profile edge, blended with the neighbor edge unless the corner is sharp.
         * </summary>
         * <param name="profile">The closed profile.</param>
         * <param name="index">The point.</param>
         * <param name="edgeStartsHere">True for the edge that starts at the point, false for the one ending there.</param>
         * <returns>The unit normal in (radius, height).</returns>
         */
        private static Vector2 ProfileNormal(List<Vector2> profile, int index, bool edgeStartsHere)
        {
            Vector2 own = edgeStartsHere ? EdgeNormal(profile, index) : EdgeNormal(profile, index - 1);
            int neighborEdge = edgeStartsHere ? index - 1 : index;
            if (neighborEdge < 0 || neighborEdge >= profile.Count - 2)
                return own;

            // a gentle bend shares one normal so curves shade smooth
            Vector2 neighbor = EdgeNormal(profile, neighborEdge);
            return Vector2.Dot(own, neighbor) > CreaseCos ? (own + neighbor).normalized : own;
        }

        private static Vector2 EdgeNormal(List<Vector2> profile, int edge)
        {
            Vector2 along = profile[edge + 1] - profile[edge];
            return new Vector2(along.y, -along.x).normalized; // right of the walk, away from the solid
        }

        private static void Save(string name, (List<Vector3> vertices, List<Vector3> normals, List<int> triangles) data)
        {
            Save(name, data.vertices, data.normals, data.triangles);
        }

        /**
         * <summary>
         * Writes a mesh asset, reusing an existing one so scenes that point at it keep their link.
         * </summary>
         * <param name="name">The asset's name in the Meshes folder.</param>
         * <param name="vertices">The positions.</param>
         * <param name="normals">The normals.</param>
         * <param name="triangles">Three indices per triangle.</param>
         */
        private static void Save(string name, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            string path = Folder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created)
                mesh = new Mesh { name = name };

            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            if (created)
                AssetDatabase.CreateAsset(mesh, path);
            else
                EditorUtility.SetDirty(mesh);

            AssetDatabase.SaveAssets();
            Debug.Log($"Meshes: {name}, {triangles.Count / 3} triangles");
        }

        #endregion
    }
}
