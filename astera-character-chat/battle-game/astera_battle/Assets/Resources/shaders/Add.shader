// 빛 효과용. 뒤 그림 위에 빛을 더한다. 밝은 곳은 하얗게 달아오르고,
// _Erode 가 1이면 흐려지는 대신 옅은 결부터 타들어 가듯 사라진다.
Shader "Astera/Add"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Erode ("Erode", Float) = 0 _Sweep ("Sweep", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Erode, _Sweep;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            v2f vert (appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.c = v.color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv); float gone = 1 - i.c.a;
                float a = lerp(t.a * i.c.a, t.a * smoothstep(gone, gone + .3, t.a + .3 * i.c.a) * saturate(i.c.a * 3), _Erode);
                // _Sweep: 알파를 진행 정도(0~1)로 읽어 왼쪽부터 그려지고 왼쪽부터 지워진다
                float p = i.c.a, on = saturate((p * 4.6 - i.uv.x) / .15) * saturate((i.uv.x + .6 - (p - .3) / .7 * 1.6) / .6);
                a = lerp(a, t.a * on, _Sweep);
                return fixed4(lerp(i.c.rgb, 1, _Erode * a * a * a) * t.rgb, a);
            }
            ENDCG
        }
    }
}
