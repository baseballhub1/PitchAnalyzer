Shader "Hidden/PitchAnalyzer/PosePreview"
{
    Properties { _MainTex ("Image", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            int _QuarterTurns;
            int _Mirror;

            fixed4 frag(v2f_img input) : SV_Target
            {
                // Undo mirror and rotation in top-left image coordinates before sampling.
                float2 p = float2(input.uv.x, 1 - input.uv.y);
                if (_Mirror != 0) p.x = 1 - p.x;
                if (_QuarterTurns == 1) p = float2(p.y, 1 - p.x);
                if (_QuarterTurns == 2) p = 1 - p;
                if (_QuarterTurns == 3) p = float2(1 - p.y, p.x);
                return tex2D(_MainTex, float2(p.x, 1 - p.y));
            }
            ENDCG
        }
    }
}
