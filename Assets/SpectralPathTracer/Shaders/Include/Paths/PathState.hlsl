/**
 * <summary>
 * Reads and writes a path's state and flags so kernels never touch the buffer layout directly.
 * </summary>
 */

#ifndef SPT_PATH_STATE_INCLUDED
#define SPT_PATH_STATE_INCLUDED

#include "../GpuData.hlsl"

/**
 * <summary>
 * Whether a path is still being traced.
 * </summary>
 * <param name="path">The path's state.</param>
 * <returns>True until the path finishes.</returns>
 */
bool IsActive(GpuPathState path)
{
    return (path.Flags & PATHFLAGS_ACTIVE) != 0u;
}

/**
 * <summary>
 * Marks a path finished so later stages skip it.
 * </summary>
 * <param name="path">The path's state, changed in place.</param>
 */
void Finish(inout GpuPathState path)
{
    path.Flags &= ~PATHFLAGS_ACTIVE;
}

/**
 * <summary>
 * Reads a path's state.
 * </summary>
 * <param name="paths">The buffer to read from.</param>
 * <param name="index">The path's index, matching its ray's index.</param>
 * <returns>The path's state.</returns>
 */
GpuPathState LoadPath(StructuredBuffer<GpuPathState> paths, uint index)
{
    return paths[index];
}

/**
 * <summary>
 * Reads a path's state from a buffer the kernel also writes.
 * </summary>
 * <param name="paths">The buffer to read from.</param>
 * <param name="index">The path's index, matching its ray's index.</param>
 * <returns>The path's state.</returns>
 */
GpuPathState LoadPath(RWStructuredBuffer<GpuPathState> paths, uint index)
{
    return paths[index];
}

/**
 * <summary>
 * Writes a path's state.
 * </summary>
 * <param name="paths">The buffer to write to.</param>
 * <param name="index">The path's index, matching its ray's index.</param>
 * <param name="path">The state to write.</param>
 */
void StorePath(RWStructuredBuffer<GpuPathState> paths, uint index, GpuPathState path)
{
    paths[index] = path;
}

/**
 * <summary>
 * Ends every lane but the hero, light already gathered included so the hero alone stands for the sample.
 * </summary>
 * <param name="path">The path.</param>
 */
void KeepHeroOnly(inout GpuPathState path)
{
    path.Radiance.yzw = 0.0f; // the hero's x4 in Resolve already covers the light they gathered so far
    path.Throughput.yzw = 0.0f;
    path.Flags &= ~(PATHFLAGS_LANE1 | PATHFLAGS_LANE2 | PATHFLAGS_LANE3);
}

/**
 * <summary>
 * Whether a path is inside glass, by the flag its crossings flip.
 * </summary>
 * <param name="path">The path.</param>
 * <returns>True inside glass.</returns>
 */
bool InGlass(GpuPathState path)
{
    return (path.Flags & PATHFLAGS_IN_GLASS) != 0u;
}

/**
 * <summary>
 * Flips whether a path is inside glass when its bounce crosses the surface.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="facing">The surface's normal on the side the path arrived from.</param>
 * <param name="direction">The bounce's direction.</param>
 */
void CrossSurface(inout GpuPathState path, float3 facing, float3 direction)
{
    // a bounce to the far side went through the surface
    if (dot(direction, facing) < 0.0f)
        path.Flags ^= PATHFLAGS_IN_GLASS;
}

#endif
