using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Byte offsets of each queue's count and of the shadow dispatch, shared by the stages and the kernels.
     * </summary>
     */
    [GenerateHLSL]
    public enum QueueOffsets
    {
        QueueA = 0, // queue A's count in the counter buffer
        QueueB = 4, // queue B's count
        ShadowQueue = 8, // the shadow queue's count
        ShadowArgs = 12, // the Shadow kernel's group counts in the args buffer, after the bounce's three
        ShadowCount = 24 // the shadow count copied beside them so the counter can start over
    }
}
