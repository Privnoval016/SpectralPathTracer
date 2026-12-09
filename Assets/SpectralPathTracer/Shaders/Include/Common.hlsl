/**
 * <summary>
 * Constants shared by every include.
 * </summary>
 */

#ifndef SPT_COMMON_INCLUDED
#define SPT_COMMON_INCLUDED

static const float PI = 3.14159265358979323846f;
static const float FAR_DISTANCE = 1e30f; // basically infinity but float math stays happy
static const float4 RGB_WAVELENGTHS = float4(612.0f, 549.0f, 465.0f, 549.0f); // where RGB mode puts red, green and blue, the fourth lane unused

#endif