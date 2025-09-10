Shader "Custom/BoidGPU_Indirect"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct BoidData
            {
                int teamIndex;
                float3 position;
                float3 velocity;
                int padding;
            };

            StructuredBuffer<BoidData> _BoidDataBuffer;
            StructuredBuffer<float4> _TeamColors;

            struct appdata
            {
                float3 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert(appdata v, uint instanceID : SV_InstanceID)
            {
                v2f o;
                BoidData boid = _BoidDataBuffer[instanceID];

                float3 dir = length(boid.velocity) > 0.0001 ? normalize(boid.velocity) : float3(0,0,1);
                float3 up = float3(0,1,0);
                float3 right = normalize(cross(up, dir));
                up = cross(dir, right);

                float3 worldPos = right * v.vertex.x + up * v.vertex.y + dir * v.vertex.z + boid.position;
                float3 worldNormal = normalize(right * v.normal.x + up * v.normal.y + dir * v.normal.z);

                o.pos = mul(UNITY_MATRIX_VP, float4(worldPos,1));
                o.worldNormal = worldNormal;
                o.color = _TeamColors[boid.teamIndex];
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz);
                float NdotL = max(0, dot(i.worldNormal, lightDir));
                float3 ambient = UNITY_LIGHTMODEL_AMBIENT.xyz;
                float3 finalColor = i.color.rgb * (ambient + NdotL * _LightColor0.rgb);
                return float4(finalColor, 1);
            }

            ENDCG
        }
    }
}
