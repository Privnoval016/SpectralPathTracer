# Tests

EditMode tests in `Tests/EditMode`, run through the Test Runner. They dispatch real compute shaders and read the results
back, so they need a GPU. The furnaces and Tools menu checks cover the renderer itself (see `Tools/README.md`).

| Test | Covers |
|---|---|
| `CameraRayMirrorTests` | The Generate kernel's ray directions equal `PinholeCamera`'s on the CPU, and a jittered ray stays inside its pixel. |
| `DisplayTests` | The Display kernel divides sums by the sample count, applies exposure in stops and clamps, lets AOVs skip exposure and draws the gray ramp. |
| `SamplerStatisticsTests` | The GPU sampler's values lie in [0, 1) and have the right mean, variance and histogram, and are uncorrelated across dimensions and samples. |
| `WarpStatisticsTests` | The cosine and uniform hemisphere warps give unit directions on the normal's side with the right angle distribution, around seven awkward normals. |
| `TestFrameConstants` | Not a test. A helper that uploads `FrameConstants` and binds them to a shader for direct dispatches. |

## Test kernels

`Tests/EditMode/Kernels` holds compute shaders that exist only for the tests, so the sampling includes can be driven without
the wavefront.

| Kernel | Does |
|---|---|
| `SamplerTest.compute` (`SampleGrid`) | Writes one sampler value per grid cell for a given dimension and sample index. |
| `WarpTest.compute` (`SampleDirections`) | Writes one cosine or uniform hemisphere direction around a normal per grid cell. |
