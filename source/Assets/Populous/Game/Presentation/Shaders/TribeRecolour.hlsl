// Tribe colours at draw time (plan F19.4.4). The art is drawn once, in the original's own tribe colours, with a shade mask
// beside it (TribeShadeMask: 0 = not a tribe pixel, else ramp · 8 + shade + 1, as the mask texture's red channel / 255).
// A tribe pixel of an owner 1-8 takes that tribe's colour ramp at its shade from _TribeRamps (8 shades × 8 tribes, row =
// tribe − 1, sRGB, point), which TribeRamps sets for the match; a neutral owner, or no ramps yet, keeps the art's colour.
#ifndef POPULOUS_TRIBE_RECOLOUR_INCLUDED
#define POPULOUS_TRIBE_RECOLOUR_INCLUDED

TEXTURE2D(_TribeRamps);
float _TribeRampsReady;

half3 TribeRecolour(half3 colour, half mask, float tribe)
{
    int m = (int)round(mask * 255.0);
    int t = (int)round(tribe);
    if (m <= 0 || m > 64 || t < 1 || t > 8 || _TribeRampsReady < 0.5)
    {
        return colour;
    }

    int shade = (m - 1) & 7;
    return LOAD_TEXTURE2D(_TribeRamps, int2(shade, t - 1)).rgb;
}

#endif
