// Written by CarTools/export.py from the FIN table in detail.py. Do not edit by hand.
#ifndef CAR_FINISH
#define CAR_FINISH
#define FIN_COUNT 33
static const half4 FinColor[FIN_COUNT] = { // linear colour, metal
    half4(0.35, 0.01, 0.015, 0.4), // 0 paint
    half4(0.008, 0.008, 0.009, 0), // 1 gloss
    half4(0.022, 0.022, 0.024, 0), // 2 plastic
    half4(0.03, 0.03, 0.033, 0.2), // 3 carbon
    half4(0.75, 0.76, 0.78, 1), // 4 chrome
    half4(0.16, 0.165, 0.175, 1), // 5 metal
    half4(0.42, 0.42, 0.43, 1), // 6 steel
    half4(0.002, 0.002, 0.002, 0), // 7 gap
    half4(0.012, 0.012, 0.013, 0.3), // 8 mesh
    half4(0.012, 0.012, 0.012, 0), // 9 rubber
    half4(0.05, 0.049, 0.05, 0), // 10 leather
    half4(0.23, 0.012, 0.016, 0), // 11 accent
    half4(0.085, 0.084, 0.086, 0), // 12 cloth
    half4(0.62, 0.62, 0.58, 0), // 13 plate
    half4(0.02, 0.02, 0.025, 0), // 14 ink
    half4(0.45, 0.012, 0.012, 0.1), // 15 caliper
    half4(0.1, 0.105, 0.115, 1), // 16 rim
    half4(0.07, 0.07, 0.075, 0.6), // 17 rimfar
    half4(0.55, 0.56, 0.58, 1), // 18 rimlip
    half4(0.014, 0.014, 0.015, 0), // 19 tyre
    half4(0.3, 0.31, 0.33, 1), // 20 silver
    half4(0.8, 0.82, 0.85, 1), // 21 mirror
    half4(0.02, 0.05, 0.08, 0), // 22 screen
    half4(0.01, 0.01, 0.01, 0), // 23 under
    half4(0.75, 0.78, 0.82, 0), // 24 white
    half4(0.2, 0.004, 0.006, 0), // 25 red
    half4(0.45, 0.12, 0.01, 0), // 26 amber
    half4(0.012, 0.016, 0.02, 0), // 27 rglass
    half4(0.012, 0.016, 0.02, 0), // 28 glass
    half4(0.6, 0.62, 0.65, 0), // 29 cover
    half4(0.03, 0.006, 0.008, 0), // 30 smoke
    half4(0.2, 0.088, 0.038, 0), // 31 tan
    half4(0.42, 0.1, 0.012, 0), // 32 flame
};
static const half2 FinSurf[FIN_COUNT] = { // smoothness, pattern
    half2(0.9, 0),
    half2(0.92, 0),
    half2(0.38, 3),
    half2(0.88, 1),
    half2(0.93, 0),
    half2(0.62, 0),
    half2(0.66, 4),
    half2(0.1, 0),
    half2(0.5, 2),
    half2(0.3, 0),
    half2(0.42, 3),
    half2(0.42, 3),
    half2(0.12, 3),
    half2(0.5, 0),
    half2(0.4, 0),
    half2(0.75, 0),
    half2(0.74, 0),
    half2(0.5, 0),
    half2(0.86, 0),
    half2(0.28, 5),
    half2(0.75, 0),
    half2(0.98, 0),
    half2(0.9, 0),
    half2(0.2, 0),
    half2(0.9, 6),
    half2(0.92, 6),
    half2(0.9, 6),
    half2(0.97, 0),
    half2(0.97, 0),
    half2(0.97, 0),
    half2(0.97, 0),
    half2(0.42, 3),
    half2(0.42, 3),
};
#define FIN_CALIPER 15
#define FIN_COVER 29
#define FIN_SMOKE 30
#define FIN_RGLASS 27
#endif
