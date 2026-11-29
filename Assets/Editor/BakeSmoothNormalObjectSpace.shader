Shader "Hidden/BakeSmoothNormalObjectSpace"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct appdata
            {
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float3 normalOS : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                // 把 UV0 直接映射到裁剪空间 (NDC): uv*2-1
                float2 clip = v.uv * 2.0 - 1.0;

                // 部分平台（如 D3D）UV 原点在左上，NDC 原点在中间且 Y 朝上，
                // 需要翻转 Y 才能让贴图与 UV 对应。
            #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
            #endif

                o.pos = float4(clip, 0.0, 1.0);
                o.normalOS = v.normal;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 模型空间法线编码到 [0,1]: n*0.5+0.5
                float3 n = normalize(i.normalOS) * 0.5 + 0.5;
                return fixed4(n, 1.0);
            }
            ENDCG
        }
    }
}
