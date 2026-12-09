using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A mesh's triangles in its local space under a BVH built by the binned surface area heuristic.
     * </summary>
     */
    public class MeshBvh
    {
        #region Constants

        private const int BinCount = 16; // candidate split planes per axis
        private const int LeafSize = 4; // triangles a leaf may hold before splitting is weighed
        private const int MaxLeafSize = 16; // past this a run always splits, at the best SAH bin, or at the median only when every centroid coincides
        private const float TraversalCost = 1f; // a box test, in units of one triangle test

        #endregion

        #region Private Fields

        // built trees keyed by mesh so moving other objects never rebuilds one
        private static readonly Dictionary<Mesh, MeshBvh> Cache = new Dictionary<Mesh, MeshBvh>();

        private Vector3[] _centroids;
        private Bounds[] _triangleBounds;

        #endregion

        #region Properties

        public List<GpuBvhNode> Nodes { get; } = new List<GpuBvhNode>();
        public Vector4[] Positions { get; private set; } // local position, and the texture's u in w
        public Vector4[] Normals { get; private set; } // local normal, and the texture's v in w
        public int[] Triangles { get; private set; } // three vertex indices per triangle, in the leaves' order

        #endregion

        /**
         * <summary>
         * Returns a mesh's BVH, building it the first time the mesh is asked for.
         * </summary>
         * <param name="mesh">The mesh, which must be readable.</param>
         * <returns>The mesh's BVH.</returns>
         */
        public static MeshBvh For(Mesh mesh)
        {
            if (!Cache.TryGetValue(mesh, out MeshBvh bvh))
            {
                bvh = new MeshBvh();
                bvh.Build(mesh);
                Cache[mesh] = bvh;
            }


            return bvh;
        }

        #region Helpers

        /**
         * <summary>
         * Reads the mesh and builds its tree.
         * </summary>
         * <param name="mesh">The mesh.</param>
         */
        private void Build(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            int[] indices = mesh.triangles;
            int triangleCount = indices.Length / 3;

            Positions = new Vector4[vertices.Length];
            Normals = new Vector4[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                // texture coords ride in the spare w of the position and the normal
                Vector2 uv = uvs.Length == vertices.Length ? uvs[i] : Vector2.zero;
                Positions[i] = new Vector4(vertices[i].x, vertices[i].y, vertices[i].z, uv.x);
                Normals[i] = normals.Length == vertices.Length ? new Vector4(normals[i].x, normals[i].y, normals[i].z, uv.y) : new Vector4(0f, 0f, 0f, uv.y); // a zero normal asks for the flat one
            }

            _centroids = new Vector3[triangleCount];
            _triangleBounds = new Bounds[triangleCount];
            for (int i = 0; i < triangleCount; i++)
            {
                var bounds = new Bounds(vertices[indices[3 * i]], Vector3.zero);
                bounds.Encapsulate(vertices[indices[3 * i + 1]]);
                bounds.Encapsulate(vertices[indices[3 * i + 2]]);
                _triangleBounds[i] = bounds;
                _centroids[i] = bounds.center;
            }

            var order = new int[triangleCount];
            for (int i = 0; i < triangleCount; i++)
                order[i] = i;

            Nodes.Add(default);
            Split(0, order, 0, triangleCount);

            // leaf order becomes triangle order so a leaf is one run
            Triangles = new int[3 * triangleCount];
            for (int i = 0; i < triangleCount; i++)
            {
                Triangles[3 * i] = indices[3 * order[i]];
                Triangles[3 * i + 1] = indices[3 * order[i] + 1];
                Triangles[3 * i + 2] = indices[3 * order[i] + 2];
            }


            _centroids = null;
            _triangleBounds = null;
        }

        /**
         * <summary>
         * Fills a node over a run of triangles, splitting it in two where SAH says it pays.
         * </summary>
         * <param name="nodeIndex">The node to fill.</param>
         * <param name="order">The triangle order, rearranged in place.</param>
         * <param name="start">The run's first entry.</param>
         * <param name="end">One past the run's last entry.</param>
         */
        private void Split(int nodeIndex, int[] order, int start, int end)
        {
            Bounds bounds = _triangleBounds[order[start]];
            Bounds centroidBounds = new Bounds(_centroids[order[start]], Vector3.zero);
            for (int i = start + 1; i < end; i++)
            {
                bounds.Encapsulate(_triangleBounds[order[i]]);
                centroidBounds.Encapsulate(_centroids[order[i]]);
            }

            int count = end - start;
            int mid = count > LeafSize ? Partition(order, start, end, bounds, centroidBounds) : -1;
            if (mid < 0)
            {
                Nodes[nodeIndex] = new GpuBvhNode { Min = bounds.min, Max = bounds.max, LeftOrFirst = start, Count = count };
                return;
            }

            // children sit side by side so a parent only needs one index
            int left = Nodes.Count;
            Nodes.Add(default);
            Nodes.Add(default);
            Nodes[nodeIndex] = new GpuBvhNode { Min = bounds.min, Max = bounds.max, LeftOrFirst = left, Count = 0 };


            Split(left, order, start, mid);
            Split(left + 1, order, mid, end);
        }

        /**
         * <summary>
         * Finds the cheapest binned split of a run and partitions the run there.
         * </summary>
         * <param name="order">The triangle order, rearranged in place.</param>
         * <param name="start">The run's first entry.</param>
         * <param name="end">One past the run's last entry.</param>
         * <param name="bounds">The run's bounds.</param>
         * <param name="centroidBounds">The bounds of the run's centroids.</param>
         * <returns>The split point, or -1 to keep the run as a leaf.</returns>
         */
        private int Partition(int[] order, int start, int end, Bounds bounds, Bounds centroidBounds)
        {
            int count = end - start;
            float bestCost = float.MaxValue;
            int bestAxis = -1;
            int bestBin = 0;

            for (int axis = 0; axis < 3; axis++)
            {
                float low = centroidBounds.min[axis];
                float extent = centroidBounds.max[axis] - low;
                if (extent <= 0f)
                    continue;

                var binBounds = new Bounds[BinCount];
                var binCounts = new int[BinCount];
                for (int i = start; i < end; i++)
                {
                    int bin = BinOf(_centroids[order[i]][axis], low, extent);
                    binBounds[bin] = binCounts[bin] == 0 ? _triangleBounds[order[i]] : Encapsulated(binBounds[bin], _triangleBounds[order[i]]);
                    binCounts[bin]++;
                }

                // sweeping from each side gives every split's two areas and counts
                var leftArea = new float[BinCount];
                var leftCount = new int[BinCount];
                Bounds sweep = default;
                int seen = 0;
                for (int b = 0; b < BinCount - 1; b++)
                {
                    if (binCounts[b] > 0)
                        sweep = seen == 0 ? binBounds[b] : Encapsulated(sweep, binBounds[b]);
                    seen += binCounts[b];
                    leftArea[b] = seen > 0 ? Area(sweep) : 0f;
                    leftCount[b] = seen;
                }

                seen = 0;
                for (int b = BinCount - 1; b > 0; b--)
                {
                    if (binCounts[b] > 0)
                        sweep = seen == 0 ? binBounds[b] : Encapsulated(sweep, binBounds[b]);
                    seen += binCounts[b];

                    // the left side holds bins below b
                    float cost = TraversalCost + (leftArea[b - 1] * leftCount[b - 1] + Area(sweep) * seen) / Area(bounds);
                    if (leftCount[b - 1] > 0 && seen > 0 && cost < bestCost)
                    {
                        bestCost = cost;
                        bestAxis = axis;
                        bestBin = b;
                    }
                }
            }

            // a leaf costs one test per triangle so a split has to beat that unless the leaf is too big
            if (bestAxis < 0 || (bestCost >= count && count <= MaxLeafSize))
                return bestAxis < 0 && count > MaxLeafSize ? (start + end) / 2 : -1;

            float axisLow = centroidBounds.min[bestAxis];
            float axisExtent = centroidBounds.max[bestAxis] - axisLow;
            int mid = start;
            for (int i = start; i < end; i++)
            {
                if (BinOf(_centroids[order[i]][bestAxis], axisLow, axisExtent) < bestBin)
                {
                    (order[i], order[mid]) = (order[mid], order[i]);
                    mid++;
                }
            }


            return mid;
        }

        // Bounds keeps a center and extents so its min can sit a rounding step above the lowest centroid
        private static int BinOf(float value, float low, float extent) => Mathf.Clamp((int)(BinCount * (value - low) / extent), 0, BinCount - 1);

        private static Bounds Encapsulated(Bounds a, Bounds b)
        {
            a.Encapsulate(b);
            return a;
        }

        private static float Area(Bounds bounds)
        {
            Vector3 size = bounds.size;
            return 2f * (size.x * size.y + size.y * size.z + size.z * size.x);
        }

        #endregion
    }
}
