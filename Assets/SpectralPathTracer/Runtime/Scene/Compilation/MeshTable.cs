using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every mesh's vertices, triangles and BVH nodes, concatenated into four tables.
     * </summary>
     */
    public class MeshTable
    {
        #region Private Fields

        private readonly List<GpuBvhNode> _nodeData = new List<GpuBvhNode>();
        private readonly List<Vector4> _triangleData = new List<Vector4>(); // vertex indices as floats are exact below 2^24
        private readonly List<Vector4> _positionData = new List<Vector4>();
        private readonly List<Vector4> _normalData = new List<Vector4>();

        private readonly GrowableBuffer<GpuBvhNode> _nodes = new GrowableBuffer<GpuBvhNode>("PathTracerMeshNodes");
        private readonly GrowableBuffer<Vector4> _triangles = new GrowableBuffer<Vector4>("PathTracerMeshTriangles");
        private readonly GrowableBuffer<Vector4> _positions = new GrowableBuffer<Vector4>("PathTracerMeshPositions");
        private readonly GrowableBuffer<Vector4> _normals = new GrowableBuffer<Vector4>("PathTracerMeshNormals");

        #endregion

        public void Clear()
        {
            _nodeData.Clear();
            _triangleData.Clear();
            _positionData.Clear();
            _normalData.Clear();
        }

        /**
         * <summary>
         * Adds a mesh's tree and geometry, shifting its indices past everything already added.
         * </summary>
         * <param name="mesh">The mesh, which must be readable.</param>
         * <returns>The mesh's root node in the node table.</returns>
         */
        public int Add(Mesh mesh)
        {
            MeshBvh bvh = MeshBvh.For(mesh);
            int nodeBase = _nodeData.Count;
            int triangleBase = _triangleData.Count;
            int vertexBase = _positionData.Count;

            foreach (GpuBvhNode node in bvh.Nodes)
            {
                GpuBvhNode shifted = node;
                shifted.LeftOrFirst += node.Count > 0 ? triangleBase : nodeBase;
                _nodeData.Add(shifted);
            }

            for (int i = 0; i < bvh.Triangles.Length; i += 3)
                _triangleData.Add(new Vector4(vertexBase + bvh.Triangles[i], vertexBase + bvh.Triangles[i + 1], vertexBase + bvh.Triangles[i + 2], 0f));

            _positionData.AddRange(bvh.Positions);
            _normalData.AddRange(bvh.Normals);


            return nodeBase;
        }

        public void Upload()
        {
            // empty tables still get one record so the buffers always bind
            _nodes.Upload(_nodeData);
            _triangles.Upload(_triangleData);
            _positions.Upload(_positionData);
            _normals.Upload(_normalData);
        }

        public BufferHandle ImportNodes(RenderGraph renderGraph) => _nodes.Import(renderGraph);
        public BufferHandle ImportTriangles(RenderGraph renderGraph) => _triangles.Import(renderGraph);
        public BufferHandle ImportPositions(RenderGraph renderGraph) => _positions.Import(renderGraph);
        public BufferHandle ImportNormals(RenderGraph renderGraph) => _normals.Import(renderGraph);

        public void Dispose()
        {
            _nodes.Dispose();
            _triangles.Dispose();
            _positions.Dispose();
            _normals.Dispose();
        }
    }
}
