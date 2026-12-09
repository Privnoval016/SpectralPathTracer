/**
 * <summary>
 * Storing the points light paths reach, a fixed run of vertices per slot.
 * </summary>
 */

#ifndef SPT_LIGHT_VERTICES_INCLUDED
#define SPT_LIGHT_VERTICES_INCLUDED

#include "../GpuData.hlsl"
#include "../Trace.hlsl"
#include "../Materials/Bsdf.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"

/**
 * <summary>
 * Stores where a light path is and what it carries, for later connections.
 * </summary>
 * <param name="vertices">The light vertex buffer.</param>
 * <param name="slot">The light path's slot.</param>
 * <param name="depth">The vertex's depth, from 1 at the first hit.</param>
 * <param name="surface">The hit.</param>
 * <param name="hit">The hit's object.</param>
 * <param name="incoming">The direction back toward the previous vertex.</param>
 * <param name="path">The light path arriving at the vertex, its MIS numbers carried across the hit.</param>
 */
void StoreLightVertex(RWStructuredBuffer<GpuLightVertex> vertices, uint slot, uint depth, SurfaceHit surface, GpuHit hit, float3 incoming, GpuPathState path)
{
    GpuLightVertex vertex = (GpuLightVertex)0;
    vertex.Position = surface.Position;
    vertex.ObjectIndex = hit.ObjectIndex;
    vertex.Facing = surface.Facing;
    vertex.Flags = (surface.FrontFace ? LIGHTVERTEXFLAGS_FRONT_FACE : 0u) | (IsDelta(surface.Material) ? LIGHTVERTEXFLAGS_DELTA : 0u);
    vertex.Incoming = incoming;
    vertex.Depth = depth;
    vertex.Uv = surface.Uv;
    vertex.Lanes = path.Flags & ALL_LANES;
    vertex.Throughput = path.Throughput;
    vertex.MisVcm = path.MisVcm;
    vertex.MisVc = path.MisVc;


    // each slot owns its run so no threads share a vertex
    vertices[slot * _MaxLightVertices + depth - 1u] = vertex;
}

/**
 * <summary>
 * Stores a point in fog where a light path scattered, for later connections.
 * </summary>
 * <param name="vertices">The light vertex buffer.</param>
 * <param name="slot">The light path's slot.</param>
 * <param name="depth">The vertex's depth, from 1 at the first hit.</param>
 * <param name="position">The point.</param>
 * <param name="volumeIndex">The fog volume that scattered it.</param>
 * <param name="incoming">The direction back toward the previous vertex.</param>
 * <param name="path">The light path arriving at the vertex, its MIS numbers carried across the segment.</param>
 */
void StoreFogVertex(RWStructuredBuffer<GpuLightVertex> vertices, uint slot, uint depth, float3 position, uint volumeIndex, float3 incoming, GpuPathState path)
{
    GpuLightVertex vertex = (GpuLightVertex)0;
    vertex.Position = position;
    vertex.ObjectIndex = (int)volumeIndex;
    vertex.Flags = LIGHTVERTEXFLAGS_IN_FOG;
    vertex.Incoming = incoming;
    vertex.Depth = depth;
    vertex.Lanes = path.Flags & ALL_LANES;
    vertex.Throughput = path.Throughput;
    vertex.MisVcm = path.MisVcm;
    vertex.MisVc = path.MisVc;


    vertices[slot * _MaxLightVertices + depth - 1u] = vertex;
}

/**
 * <summary>
 * Marks where a light path's run of vertices ends so a vertex left by an earlier wave never counts.
 * </summary>
 * <param name="vertices">The light vertex buffer.</param>
 * <param name="slot">The light path's slot.</param>
 * <param name="depth">The first depth the path didn't reach.</param>
 */
void EndLightVertices(RWStructuredBuffer<GpuLightVertex> vertices, uint slot, uint depth)
{
    // a full run needs no marker
    if (depth <= _MaxLightVertices)
        vertices[slot * _MaxLightVertices + depth - 1u].Depth = 0u;
}

#endif
