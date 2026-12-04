// Candy's triangle outline for the MIT-licensed osu! TrianglesV2 particle renderer.
// This fragment stage uses the minimum signed distance to three sides in triangle UV space.
#include "sh_Utils.h"
#include "sh_Masking.h"

layout(location = 2) in mediump vec2 v_TexCoord;
layout(std140, set = 0, binding = 0) uniform m_BorderData
{
    mediump float thickness;
    mediump float texelSize;
};
layout(location = 0) out vec4 o_Colour;

void main()
{
    vec2 uv = (v_TexCoord - v_TexRect.xy) / max(v_TexRect.zw - v_TexRect.xy, vec2(0.00001));
    float slopedSide = uv.y * 0.5 - abs(uv.x - 0.5);
    float edge = min(slopedSide, (1.0 - uv.y) * 0.8660254);
    float aa = max(texelSize * 0.5, fwidth(edge));
    float outline = smoothstep(-aa, aa, edge) * (1.0 - smoothstep(thickness - aa, thickness + aa, edge));
    o_Colour = getRoundedColor(vec4(1.0, 1.0, 1.0, outline), v_TexCoord);
}
