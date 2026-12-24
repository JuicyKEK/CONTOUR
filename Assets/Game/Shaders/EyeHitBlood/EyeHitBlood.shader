// Удар в глаз (HoleFace, Kill_EyeStab): то, что видит пострадавший глаз. Картинки UI на холсте EyeStabScreenView, по две на
// глаз (EyeHitBloodLayer создаёт их в коде, у каждой свой экземпляр материала):
//   свечение (_Glow 1, Blend One One): вспышка боли и красная муть в залитой зоне - прибавляется к картинке (снизу);
//   плёнка  (_Glow 0, Blend DstColor Zero): кровь умножает картинку по каналам (красный проходит, зелёный и синий гаснут) и
//            густеет через тёмный буро-красный до чёрного; в конце остаётся ровно форма зоны - маски чёрного с мягким краем (сверху).
// Правый глаз «во весь экран» (NpcKillScreenEffect.RightHitCovers): зона - белая текстура, картинки во весь экран и ниже чёрного
// левого глаза; фронт заливки (_Flood.w) доходит до дальнего угла экрана.
// _T - секунды от удара (меньше 0 - ничего). Узоры - текстуры, построенные в коде (EyeHitTextures), ничего не скачано.
// Математика - как в прототипе вне Unity (gm/concepts/contour/fix_2026-12-23/code22/eyehit_proto.py, листы c22_eyehit).
Shader "Game/UI/EyeHitBlood"
{
    Properties
    {
        [PerRendererData] _MainTex ("Не используется (RawImage)", 2D) = "white" {}
        _Zone ("Зона: R - маска чёрного с мягким краем, G - она же широко размытая, B - край вспышки", 2D) = "black" {}
        _Vessels ("Сосуды этого глаза (R)", 2D) = "black" {}
        _Noise ("Шум: R сгустки, G разводы, B мелкий, A полосы (бесшовный)", 2D) = "gray" {}
        [Toggle] _Glow ("Свечение (прибавляется)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        _T ("Секунд от удара", Float) = -1
        _Hit ("Место удара на экране, доли (xy)", Vector) = (0.3, 0.5, 0, 0)
        _Aspect ("Ширина / высота экрана", Float) = 1.7778
        _Mirror ("Зона отражена по X (правый глаз)", Float) = 0
        _UVRect ("Где картинка на экране (x, y, w, h)", Vector) = (0, 0, 1, 1)
        _Seed ("Сдвиг шума (xy)", Vector) = (0, 0, 0, 0)
        _Flash ("Вспышка: сила, спад с, конец с, лучи", Vector) = (1.1, 0.028, 0.1, 0.35)
        _FlashColor ("Цвет вспышки", Color) = (1, 0.93, 0.8, 1)
        _Flood ("Заливка: задержка с, за сколько с, из-под века, докуда фронт (0 - 1,35 высоты)", Vector) = (0.03, 0.35, 0.35, 0)
        _Thick ("Густота: плёнка, у места удара, по краю зоны, сгустки", Vector) = (0.65, 1.2, 0.9, 0.7)
        _Thick2 ("Густота: у века, у внешнего края, прозрачнее в полосах, 0", Vector) = (1.4, 1.1, 0.65, 0)
        _Absorb ("Поглощение крови на единицу густоты (r, g, b), плотность", Vector) = (0.30, 2.9, 3.3, 0.8)
        _AbsorbDark ("Поглощение, когда кровь чернеет (r, g, b)", Vector) = (0.9, 1.25, 1.9, 0)
        _Vein ("Сосуды, толщина подтёков, пульс, ударов в с", Vector) = (1.3, 2.0, 0.06, 2.0)
        _VeinGlow ("Сосуды на мути: сила, 0, 0, 0", Vector) = (0, 0, 0, 0)
        _VeinColor ("Цвет сосудов на мути", Color) = (0.92, 0.1, 0.066, 1)
        _Murk ("Муть (красная дымка над залитой зоной)", Float) = 0.75
        _MurkColor ("Цвет мути", Color) = (0.42, 0.045, 0.03, 1)
        _Black ("Чернеет: с какой с, к какой с, 0, 0", Vector) = (0.7, 1.1, 0, 0)
        _DripCount ("Подтёков (0-6)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_SrcBlend] [_DstBlend]
        ColorMask RGB

        Pass
        {
            Name "EyeHit"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _Zone, _Vessels, _Noise;
            float _Glow, _T, _Aspect, _Mirror, _DripCount, _Murk;
            float4 _Hit, _UVRect, _Seed, _Flash, _FlashColor, _Flood, _Thick, _Thick2, _Absorb, _AbsorbDark, _Vein,
                   _MurkColor, _Black, _VeinGlow, _VeinColor;
            float4 _Drips[6];     // x, y начала (под веком), скорость (экрана в с), ширина (высот экрана)
            float4 _DripTime[6];  // x - через сколько с после удара начинает ползти
            float4 _Rays[3];      // угол (рад), ширина (рад), длина (высот экрана), сила

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = _UVRect.xy + v.texcoord * _UVRect.zw;   // доли экрана
                return o;
            }

            float sstep(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }
            float wrapAngle(float a) { return a - 6.2831853 * floor((a + 3.1415927) / 6.2831853); }

            float4 frag (v2f i) : SV_Target
            {
                float t = _T;
                float strength = i.color.a;   // прозрачность картинки (Hide в EyeStabScreenView) - эффект пропадает
                if (t < 0 || strength <= 0) return _Glow > 0.5 ? float4(0, 0, 0, 0) : float4(1, 1, 1, 1);

                float2 uv = i.uv;
                float2 zuv = float2(_Mirror > 0.5 ? 1 - uv.x : uv.x, uv.y);
                float4 z4 = tex2D(_Zone, zuv);
                float zone = z4.r, zwide = z4.g, zflash = z4.b;
                float2 nuv = float2(uv.x * _Aspect, uv.y) * 1.5 + _Seed.xy;
                float4 n = tex2D(_Noise, nuv);
                float fine = tex2D(_Noise, nuv * 1.6 + 0.37).b;
                float streaks = tex2D(_Noise, float2(uv.x * _Aspect, uv.y * 0.25) + _Seed.yx).a;   // вытянутые вниз полосы
                float2 rel = (uv - _Hit.xy) * float2(_Aspect, 1);
                float dh = length(rel);                       // от места удара, в высотах экрана
                float edge = 1 - sstep(0.55, 0.95, zwide);

                // заливка: от места удара и из-под века, фронт языками
                float tf = max(0, t - _Flood.x);
                float k = 1 - pow(1 - saturate(tf / max(0.01, _Flood.y)), 2);
                float warp = 0.55 * (n.g - 0.5) + 0.30 * (n.r - 0.5) + 0.12 * (fine - 0.5);
                float reach = _Flood.w > 0 ? _Flood.w : 1.35;   // во весь экран - фронт доходит до дальнего угла
                float frontHit = k * reach - dh * (0.8 + 0.6 * n.g) + warp - 0.12;
                float frontTop = k * _Flood.z - (1 - uv.y) * 0.9 + 0.35 * (n.g - 0.5) + 0.15 * (fine - 0.5);
                float cover = saturate(max(frontHit, frontTop) / 0.06) * sstep(0, 0.04, tf);

                // темнеет: от места удара и краёв внутрь, неровно, мягко, сгустки сливаются; к концу - вся зона
                float dark = 0;
                if (t > _Black.x)
                {
                    float kd = (t - _Black.x) / max(0.01, _Black.y - _Black.x);
                    float clotm = saturate((tex2Dlod(_Noise, float4(nuv, 0, 3)).r - 0.45) * 2.5);
                    float dist = min(dh / 0.9 * (0.75 + 0.5 * n.g), sstep(0.5, 1.0, zwide) * 0.85) - 0.30 * clotm + 0.15 * (n.g - 0.5);
                    dark = kd >= 1 ? 1 : sstep(0, 1, (kd * 1.6 - dist) / 0.38);
                }

                // сосуды: появляются с заливкой, по всей зоне (у края чуть гуще), дышат пульсом
                float vessel = tex2D(_Vessels, zuv).r;
                float veinsOn = sstep(0.05, 0.45, tf / max(0.05, _Flood.y) * 0.6);
                float pulse = 1 + _Vein.z * (0.5 + 0.5 * sin(6.2831853 * _Vein.w * t));

                if (_Glow > 0.5)
                {
                    float3 add = _Murk * cover * (1 - dark) * zone * (0.6 + 0.8 * n.g) * _MurkColor.rgb;
                    // на мути сосуды - светлые красные ветки (в тёмной сцене плёнка одна их не покажет)
                    add += _VeinGlow.x * vessel * veinsOn * pulse * cover * (1 - dark) * zone * _VeinColor.rgb;
                    float f = t < _Flash.z ? _Flash.x * exp(-t / max(0.005, _Flash.y)) : 0;
                    if (f > 0.002)
                    {
                        float ang = atan2(rel.y, rel.x);
                        float rays = 0;
                        for (int r = 0; r < 3; r++)
                        {
                            float da = wrapAngle(ang - _Rays[r].x + 0.25 * (n.g - 0.5)) / _Rays[r].y;
                            rays = max(rays, _Rays[r].w * exp(-da * da) * exp(-dh / _Rays[r].z));
                        }
                        float cr = dh / (0.10 + 0.04 * n.g);
                        float light = 1.4 * exp(-cr * cr) + 0.75 * exp(-dh / 0.5) * (0.7 + 0.6 * n.g) + _Flash.w * rays;
                        add += f * light * zflash * _FlashColor.rgb;
                    }
                    return float4(add * strength, 0);
                }

                // густота: плёнка, у места удара, по краю зоны, сгустки, у века и у внешнего края, прозрачнее в полосах
                float grow = sstep(0, 0.3, tf);
                float clot = pow(saturate((n.r - 0.5) * 3), 1.5) + 0.5 * saturate((fine - 0.55) * 3);
                float thick = cover * (_Thick.x + grow * _Thick.y * exp(-dh / 0.12) * (0.4 + 1.2 * n.r)
                                       + _Thick.z * edge * (0.6 + 0.8 * n.g) + _Thick.w * clot + 0.3 * (fine - 0.5));
                float outer = sstep(0.22, 0, zuv.x);
                float lid = sstep(0.72, 1, uv.y);
                thick += cover * (_Thick2.x * lid + _Thick2.y * outer) * (0.6 + 0.8 * n.g);
                thick *= 1 - _Thick2.z * sstep(0.62, 0.8, streaks) * (1 - lid);

                // подтёки: длинные тонкие, снизу толще, капля на конце
                for (int d = 0; d < 6; d++)
                {
                    if (d >= _DripCount) break;
                    float4 dp = _Drips[d];
                    float age = t - _DripTime[d].x;
                    if (age <= 0) continue;
                    float head = dp.y - dp.z * age - 0.04 * saturate(age / 0.2);
                    float xw = dp.x + 0.006 * sin(uv.y * 37 + dp.x * 50) + 0.004 * (n.g - 0.5);
                    float ax = (uv.x - xw) * _Aspect;
                    float along = saturate((dp.y - uv.y) / max(0.01, dp.y - head));
                    float wv = dp.w * (0.7 + 0.8 * along);
                    float prof = exp(-(ax * ax) / (wv * wv));
                    float body = sstep(head - 0.006, head + 0.006, uv.y) * (1 - sstep(dp.y, dp.y + 0.02, uv.y));
                    float by = (uv.y - head - dp.w * 1.2) * 0.8;
                    float bw = dp.w * 2.4;
                    float bulb = exp(-(ax * ax + by * by) / (bw * bw));
                    thick += _Vein.y * max(prof * body * (0.6 + 0.6 * along), 1.3 * bulb);
                }

                // сосуды по всей зоне (у края гуще), пульс; при сосудах на мути (_VeinGlow) они не гасят красный -
                // иначе плёнка (она поверх свечения) спрячет их свет
                float vt = _Vein.x * 3.5 * vessel * veinsOn * (0.7 + 0.3 * edge) * pulse;
                thick *= pulse;

                thick = thick * (1 + 2.5 * dark) + dark * dark * 40;
                float3 absorb = lerp(_Absorb.rgb, _AbsorbDark.rgb, dark);
                float3 absorbVein = absorb * float3(1 - saturate(_VeinGlow.x) * (1 - dark), 1, 1);
                float3 film = exp(-absorb * (_Absorb.w * thick) - absorbVein * (_Absorb.w * vt * (1 + 2.5 * dark)));
                return float4(1 - zone * strength * (1 - film), 1);
            }
            ENDCG
        }
    }
}
