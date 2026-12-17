// Sang qui imbibe le décor : la surface dessous (bois, tissu, carrelage) est teintée, pas recouverte, donc on la voit à travers.
// _BaseMap : l'épaisseur du sang (noir = rien). Non éclairé, deux passes très simples sur un petit rectangle.
Shader "Cuisine/SangImbibe"
{
    Properties
    {
        _BaseMap ("Epaisseur", 2D) = "black" {}
        _Tint ("Teinte de la surface imbibee", Color) = (.6, .16, .15, 1)
        _Film ("Couleur du sang par-dessus", Color) = (.46, .03, .045, 1)
        _Amount ("Quantite", Range(0, 1)) = 1
        _Objet ("Image du meuble dessous", 2D) = "white" {}
        _Cadre ("Place du meuble (x, y, 1/largeur, 1/hauteur)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Off ZWrite Off

        HLSLINCLUDE
        #pragma multi_compile_fog
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Objet); SAMPLER(sampler_Objet);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _Tint; half4 _Film; half _Amount; float4 _Cadre;
        CBUFFER_END
        struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; float2 obj : TEXCOORD2; };
        V vert(A i) { V o; float3 w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(w); o.obj = (w.xy - _Cadre.xy) * _Cadre.zw; o.uv = i.uv; o.fog = ComputeFogFactor(o.p.z); return o; }
        // le meuble dessous : le sang s'arrête à sa silhouette, et garde ses ombres, ses plis, ses veines (x = relief, y = présence)
        half2 Objet(V i)
        {
            if (_Cadre.z <= 0) return half2(1, 1);
            half4 c = SAMPLE_TEXTURE2D(_Objet, sampler_Objet, i.obj);
            half2 d = step(abs(i.obj - .5), .5);
            return half2(lerp(.55, 1.7, saturate(sqrt(dot(c.rgb, half3(.3, .5, .2))) * 1.9)), saturate(c.a * 2 - .6) * d.x * d.y);
        }
        half Thick(V i)
        {
            half t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).r * _Amount;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                t *= ComputeFogIntensity(i.fog);   // il disparait dans le brouillard du couloir
            #endif
            return t;
        }
        ENDHLSL

        Pass   // la surface prend la couleur du sang
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend Zero SrcColor
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return half4(lerp(half3(1, 1, 1), _Tint.rgb, saturate(Thick(i) * Objet(i).y * 1.6)), 1); }
            ENDHLSL
        }
        Pass   // le film de sang, plus présent là où il est épais
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { half2 o = Objet(i); return half4(_Film.rgb * Thick(i) * o.x * o.y, 0); }
            ENDHLSL
        }
    }
}
