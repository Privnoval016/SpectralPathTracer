using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A round brilliant cut, table up along local +y, as the convex solid inside its 73 facet planes.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedGem : TracedConvex
    {
        #region Constants

        private const int Mains = 8; // bezel and pavilion main facets around the stone
        private const int GirdleSides = 16; // upright faces standing in for the round girdle
        private const float StarAngle = 21f; // degrees the star facets tilt, shallower than the crown
        private const float UpperGirdleAngle = 42f; // degrees, steeper than the crown so they trim the girdle corners
        private const float LowerGirdleAngle = 42f; // degrees, steeper than the pavilion mains

        #endregion

        #region Inspector Fields

        [field: Tooltip("The girdle's diameter in meters.")]
        [field: Min(0.001f)]
        [field: SerializeField] public float Diameter { get; private set; } = 0.1f;

        [field: Tooltip("The table's width as a fraction of the diameter, 0.53 in Tolkowsky's cut.")]
        [field: Range(0.3f, 0.8f)]
        [field: SerializeField] public float TableRatio { get; private set; } = 0.53f;

        [field: Tooltip("Degrees the crown's bezel facets tilt from the girdle plane, 34.5 in Tolkowsky's cut.")]
        [field: Range(20f, 45f)]
        [field: SerializeField] public float CrownAngle { get; private set; } = 34.5f;

        [field: Tooltip("Degrees the pavilion's main facets tilt from the girdle plane, 40.75 in Tolkowsky's cut.")]
        [field: Range(35f, 50f)]
        [field: SerializeField] public float PavilionAngle { get; private set; } = 40.75f;

        [field: Tooltip("The girdle's thickness as a fraction of the diameter.")]
        [field: Range(0f, 0.1f)]
        [field: SerializeField] public float GirdleThickness { get; private set; } = 0.02f;

        #endregion

        protected override Vector4[] LocalPlanes()
        {
            float radius = Diameter * 0.5f;
            float girdle = GirdleThickness * Diameter * 0.5f; // half the girdle above and half below y = 0
            float crownHeight = (radius - TableRatio * radius) * Mathf.Tan(CrownAngle * Mathf.Deg2Rad);
            float tableHeight = girdle + crownHeight;

            var planes = new List<Vector4> { new Vector4(0f, 1f, 0f, tableHeight) };

            // crown facets lean in from the girdle and stars from the table
            AddRing(planes, Mains, 0f, CrownAngle, radius, girdle, true);
            AddRing(planes, Mains, 180f / Mains, StarAngle, TableRatio * radius, tableHeight, true);
            AddRing(planes, 2 * Mains, 90f / Mains, UpperGirdleAngle, radius, girdle, true);

            AddRing(planes, GirdleSides, 0f, 90f, radius, 0f, true);

            // pavilion mains meet at the culet with lower girdle facets between
            AddRing(planes, Mains, 0f, PavilionAngle, radius, girdle, false);
            AddRing(planes, 2 * Mains, 90f / Mains, LowerGirdleAngle, radius, girdle, false);


            return planes.ToArray();
        }

        #region Helpers

        /**
         * <summary>
         * Adds a ring of facets evenly around the stone, each through one point at its azimuth.
         * </summary>
         * <param name="planes">The list to add to.</param>
         * <param name="count">How many facets the ring has.</param>
         * <param name="offset">The first facet's azimuth in degrees.</param>
         * <param name="tilt">Degrees each facet tilts from the girdle plane, 90 for an upright one.</param>
         * <param name="radius">How far from the axis the facet's point lies.</param>
         * <param name="height">How far from the girdle plane the facet's point lies.</param>
         * <param name="crown">True above the girdle, false below it.</param>
         */
        private static void AddRing(List<Vector4> planes, int count, float offset, float tilt, float radius, float height, bool crown)
        {
            float sinTilt = Mathf.Sin(tilt * Mathf.Deg2Rad);
            float cosTilt = Mathf.Cos(tilt * Mathf.Deg2Rad);
            float up = crown ? 1f : -1f;

            for (int i = 0; i < count; i++)
            {
                float azimuth = (offset + i * 360f / count) * Mathf.Deg2Rad;
                var normal = new Vector3(sinTilt * Mathf.Cos(azimuth), up * cosTilt, sinTilt * Mathf.Sin(azimuth));
                var point = new Vector3(radius * Mathf.Cos(azimuth), up * height, radius * Mathf.Sin(azimuth));
                planes.Add(new Vector4(normal.x, normal.y, normal.z, Vector3.Dot(normal, point)));
            }
        }

        #endregion
    }
}
