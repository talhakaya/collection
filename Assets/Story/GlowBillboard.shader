// A soft glow behind something: a picture (white, with its own see-through) on a card that always faces the
// camera, turning slowly about the line of sight.
//
// The card is drawn as if it were `_Pull` metres nearer the camera than it is (each corner moved along its own
// line of sight, so it looks no different), so that the ground under the thing it glows behind cannot cut into
// it: only what is more than that much in front of it covers it.
//
// It is drawn with the opaque things, after most of them (queue 2450): what should stay in front of it whatever
// the pull (the artifact it is behind) is drawn after it (queue 2460, ArtifactGlow).
//
// The mesh is a quad of side 1 (Unity's Quad); the object's scale is the card's size, and its position its middle.
Shader "Collection/Story/Glow Billboard"
{
	Properties
	{
		_BaseMap ("Picture", 2D) = "white" {}
		_BaseColor ("Colour", Color) = (1, 1, 1, 1)
		_Pull ("Pull toward the camera (m)", Float) = 1
		_Spin ("Turning (degrees a second)", Float) = 12
		// Where each glow's turning starts (degrees), so that they are not all turned alike: set on each one
		// (Artifact, with a property block).
		[HideInInspector] _Phase ("Phase", Float) = 0
	}

	SubShader
	{
		Tags { "RenderType" = "Transparent" "Queue" = "Geometry+450" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

		Pass
		{
			Name "Glow"
			Tags { "LightMode" = "SRPDefaultUnlit" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest LEqual
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _BaseMap_ST;
				float4 _BaseColor;
				float _Pull;
				float _Spin;
				float _Phase;
			CBUFFER_END
			// Set by TalkCamera: 1 hides every glow (at a conversation's close view).
			float _GlowHidden;
			// Set by StormWeather: 1 in the full storm, where the glow, unlit, would be a pale disc in the dark.
			float _GlowDim;
			TEXTURE2D(_BaseMap);
			SAMPLER(sampler_BaseMap);

			struct Attributes
			{
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
			};

			Varyings vert(Attributes input)
			{
				Varyings output;
				float3 middle = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
				float2 size = float2(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21));
				// Turning steadily, whatever the thing it is behind does.
				float angle = radians(_Time.y * _Spin + _Phase);
				float s = sin(angle), c = cos(angle);
				float2 corner = input.positionOS.xy * size;
				corner = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);

				float3 view = TransformWorldToView(middle);
				view.xy += corner;
				// Nearer, along its own line of sight.
				float away = length(view);
				view *= max(away - _Pull, 0.05) / away;
				output.positionCS = TransformWViewToHClip(view);
				output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
				return output;
			}

			half4 frag(Varyings input) : SV_Target
			{
				half4 colour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
				colour.a *= (1.0 - _GlowHidden) * (1.0 - _GlowDim);
				return colour;
			}
			ENDHLSL
		}
	}
}
