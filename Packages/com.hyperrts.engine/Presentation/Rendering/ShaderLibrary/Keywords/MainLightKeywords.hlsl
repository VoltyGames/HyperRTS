/**
 * URP lighting keywords for forward passes shaded by the main light alone: its shadows and cookies, and the
 * pre-exposure lit output takes.
 */
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile _ _SHADOW_RECEIVER_NORMAL_BIAS
#pragma multi_compile_fragment _ _SHADOWS_SOFT
#pragma multi_compile_fragment _ _SHADOWS_PCSS
#pragma multi_compile_fragment _ _LIGHT_COOKIES
#pragma multi_compile _ _EXPOSURE
