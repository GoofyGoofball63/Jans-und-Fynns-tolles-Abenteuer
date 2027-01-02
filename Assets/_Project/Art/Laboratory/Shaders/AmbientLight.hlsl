#ifndef LABORATORY_AMBIENT_LIGHT_INCLUDED
#define LABORATORY_AMBIENT_LIGHT_INCLUDED

// Light from the surroundings, taken from the three ambient colours of the scene (sky, sides, ground).
// SampleSH is not used: it returns black in play mode for these shaders while the GPU Resident Drawer is on.
half3 AmbientLight(float3 normal)
{
    return lerp(unity_AmbientEquator.rgb, normal.y > 0 ? unity_AmbientSky.rgb : unity_AmbientGround.rgb, abs(normal.y));
}
#endif
