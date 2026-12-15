// One of the fire's flames: a drawing on a square, unlit, see-through. Its blend goes from normal (0: drawn over
// what is behind, the drawing's dark lines show) to additive (1: light added to what is behind, glowing), and
// anything between: the colour is premultiplied by its alpha, and the alpha is kept only for the normal part.
// Each flame gets its own mix from Fire, which also turns it to the camera.
Shader "Collection/Story/Flame"
{
	Properties
	{
		_BaseMap ("Drawing", 2D) = "white" {}
		_BaseColor ("Colour", Color) = (1, 1, 1, 1)
		_Additive ("Additive (0 normal, 1 added light)", Range(0, 1)) = 0.5
		_Brightness ("Brightness", Range(0, 4)) = 1.3
	}

	SubShader
	{
		Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

		Pass
		{
			Name "Forward"
			Tags { "LightMode" = "UniversalForward" }
			Blend One OneMinusSrcAlpha
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			TEXTURE2D(_BaseMap);
			SAMPLER(sampler_BaseMap);

			CBUFFER_START(UnityPerMaterial)
				float4 _BaseMap_ST;
				float4 _BaseColor;
				float _Additive;
				float _Brightness;
			CBUFFER_END

			struct Attributes
			{
				float3 positionOS : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float fogFactor : TEXCOORD1;
			};

			Varyings Vertex(Attributes input)
			{
				Varyings output;
				output.positionCS = TransformObjectToHClip(input.positionOS);
				output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
				output.fogFactor = ComputeFogFactor(output.positionCS.z);
				return output;
			}

			half4 Fragment(Varyings input) : SV_Target
			{
				half4 drawing = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
				half a = drawing.a;
				// Fog fades the flame toward nothing added, not toward the fog's colour.
				half3 colour = drawing.rgb * _Brightness * a * (1 - saturate(1 - input.fogFactor) * 0.5);
				return half4(colour, a * (1 - _Additive));
			}
			ENDHLSL
		}
	}
}
