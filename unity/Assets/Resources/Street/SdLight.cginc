// What every picture of the street shares: colours are worked with as light (squared), then a film curve makes them a picture.
#ifndef SD_LIGHT
#define SD_LIGHT
half4 _SdRocket;                     // a rocket high over the street lights everything that sees the sky
half4 _SdFlash, _SdFlashC;            // the flash of a gun: from the eye to it, and 1 / reach squared; colour
half4 _SdHazeA, _SdHazeB;            // the air: its colour, and towards the sunset (a: how thick at most)
float4 _SdHazeK;                     // sunset direction (xz), 1 / distance
half4 _SdLift;                       // a little light everywhere: nothing is black
half _SdLook;                        // how open the eye is
half3 SdFilm(half3 x) { x *= _SdLook; x = (x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14); return sqrt(saturate(x)); }
half4 SdAir(float3 w)                // colour and amount of the air between the eye and w
{
    float3 d = w - _WorldSpaceCameraPos; float l = length(d); half s = saturate(dot(d.xz, _SdHazeK.xy) / max(l, .01) * .5 + .5); half k = _SdHazeA.a * (1 - exp2(-l * _SdHazeK.z)); return half4(lerp(_SdHazeA.rgb, _SdHazeB.rgb, s * s * s), k);
}
half2 SdAir2(float3 w)               // the same in two numbers: how much towards the sunset, how thick
{
    float3 d = w - _WorldSpaceCameraPos; float l = length(d); half s = saturate(dot(d.xz, _SdHazeK.xy) / max(l, .01) * .5 + .5); return half2(s * s * s, _SdHazeA.a * (1 - exp2(-l * _SdHazeK.z)));
}
half3 SdGun(half3 v, half3 n)        // light of the flash on a surface. v: from the surface to the eye
{
    half3 f = _SdFlash.xyz + v; half k = saturate(1 - dot(f, f) * _SdFlash.w); return _SdFlashC.rgb * (k * k * saturate(dot(n, f) * .5 + .3));
}
#endif
