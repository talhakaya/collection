// URP's lit look for the blocky characters, with a drawn pattern on each part: where the
// pattern is white the part shows its colour, where it is black its second colour, and
// greys mix the two.
//
// The pattern is laid on from the three sides of the part (whichever its surface faces), in
// the part's own space but measured in metres, so it's the same size on a torso and a finger,
// isn't stretched along long thin limbs, and moves with the body.
//
// CharacterAppearance sets the colours and pattern on each part; the material holds the
// defaults (no pattern: plain colour).
Shader "Collection/Story/Blocky Pattern"
{
	Properties
	{
		_BaseColor ("Colour (the pattern's white)", Color) = (1, 1, 1, 1)
		_ShadeColor ("Second colour (the pattern's black)", Color) = (0.5, 0.5, 0.5, 1)
		_PatternMap ("Pattern", 2D) = "white" {}
		_BaseMap ("Picture (on the mesh's own UVs, times the colours)", 2D) = "white" {}
		_PatternSize ("Pattern size (metres a repeat)", Float) = 0.5
		_PatternStrength ("Pattern strength", Range(0, 1)) = 1
		_Smoothness ("Smoothness", Range(0, 1)) = 0.15
		[Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces drawn (Off: both sides, for flat squares)", Float) = 2

		[Header(Toon (0 the usual lit look, 1 semi cel shaded))]
		_Toon ("Toon", Range(0, 1)) = 0
		_ToonThreshold ("Where light turns to shade", Range(-1, 1)) = 0
		_ToonSoftness ("Softness of that edge", Range(0.001, 0.5)) = 0.06
		_ToonShadowTint ("Shade tint", Color) = (0.6, 0.62, 0.82, 1)
		_ToonShadowLevel ("Shade brightness", Range(0, 1)) = 0.6
		_RimStrength ("Rim light", Range(0, 1)) = 0.3
		_RimWidth ("Rim width", Range(0.01, 1)) = 0.3

		[Header(Outline)]
		[Toggle] _Outline ("Outline", Float) = 0
		_OutlineWidth ("Outline width (m, close up)", Range(0, 0.05)) = 0.012
		_OutlineColor ("Outline colour (times the part's colour)", Color) = (0.22, 0.18, 0.26, 1)
		[Header(See through round the character indoors)]
		[Toggle] _Cutaway ("See-through hole round the character when it is behind this (walls)", Float) = 0

		[Toggle] _OutlineAlongNormals ("Outline along the surface (round things; unticked: boxes)", Float) = 0
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _BaseColor;
			float4 _ShadeColor;
			float4 _BaseMap_ST;
			float _OutlineAlongNormals;
			float _PatternSize;
			float _PatternStrength;
			float _Smoothness;
			float _Toon;
			float _ToonThreshold;
			float _ToonSoftness;
			float4 _ToonShadowTint;
			float _ToonShadowLevel;
			float _RimStrength;
			float _RimWidth;
			float _Outline;
			float _OutlineWidth;
			float4 _OutlineColor;
			float _Cutaway;
		CBUFFER_END

		// Set by CameraMan for every material at once: where the character is (its middle), how far the hole is
		// open (0 none, 1 fully: it fades in and out as the character goes in and out of a house), and its size
		// (a share of the screen's height, from the middle to the edge).
		float4 _CutawayCentre;
		float _CutawayStrength;
		float _CutawayRadius;

		// A material with Cutaway ticked (the houses' walls) leaves out its pixels round the character on the
		// screen, where it is nearer the camera than the character: a hole to see the character through. As a
		// scatter of pixels (more of them the nearer the middle), not see-through drawing, so it stays opaque
		// and sorts and shadows as before.
		void Cutaway(float3 positionWS, float2 pixel)
		{
			if (_Cutaway < 0.5 || _CutawayStrength <= 0)
				return;
			float3 eye = GetCameraPositionWS();
			if (distance(eye, positionWS) > distance(eye, _CutawayCentre.xyz) - 0.5)
				return;
			float4 here = TransformWorldToHClip(positionWS);
			float4 centre = TransformWorldToHClip(_CutawayCentre.xyz);
			float2 apart = here.xy / here.w - centre.xy / centre.w;
			apart.x *= _ScreenParams.x / _ScreenParams.y;
			float gone = _CutawayStrength * (1 - smoothstep(_CutawayRadius * 0.65, _CutawayRadius, length(apart)));
			float threshold = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
			clip(threshold * 0.999 + 0.0005 - gone);
		}
		ENDHLSL

		Pass
		{
			Name "Forward"
			Tags { "LightMode" = "UniversalForward" }
			Cull [_Cull]

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile _ _FORWARD_PLUS
			#pragma multi_compile_fragment _ _LIGHT_LAYERS
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			TEXTURE2D(_PatternMap);
			SAMPLER(sampler_PatternMap);
			TEXTURE2D(_BaseMap);
			SAMPLER(sampler_BaseMap);

			struct Attributes
			{
				float3 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 normalOS : TEXCOORD2;
				float3 patternPosition : TEXCOORD3;
				float fogFactor : TEXCOORD4;
				float2 uv : TEXCOORD5;
			};

			Varyings Vertex(Attributes input)
			{
				// The part's size in the world along each of its own axes, so the pattern is
				// measured in metres however the part is scaled.
				float3 size = float3(length(unity_ObjectToWorld._m00_m10_m20),
					length(unity_ObjectToWorld._m01_m11_m21),
					length(unity_ObjectToWorld._m02_m12_m22));

				Varyings output;
				output.positionWS = TransformObjectToWorld(input.positionOS);
				output.positionCS = TransformWorldToHClip(output.positionWS);
				output.normalWS = TransformObjectToWorldNormal(input.normalOS);
				output.normalOS = input.normalOS;
				output.patternPosition = input.positionOS * size;
				output.fogFactor = ComputeFogFactor(output.positionCS.z);
				output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
				return output;
			}

			// The pattern seen from the side the surface faces, blended where it faces between
			// sides (on a cube's flat faces only one side counts).
			half Pattern(float3 position, float3 normal)
			{
				float3 p = position / max(_PatternSize, 0.001);
				float3 w = pow(abs(normal), 4);
				w /= w.x + w.y + w.z;
				half x = SAMPLE_TEXTURE2D(_PatternMap, sampler_PatternMap, p.zy).r;
				half y = SAMPLE_TEXTURE2D(_PatternMap, sampler_PatternMap, p.xz).r;
				half z = SAMPLE_TEXTURE2D(_PatternMap, sampler_PatternMap, p.xy).r;
				return x * w.x + y * w.y + z * w.z;
			}

			// Semi cel shading: light and shade split by a soft edge instead of fading into each other, the
			// shade a cool tint of the colour rather than darker, lamps stepped the same way, and a thin rim of
			// light round the edges facing away from the camera.
			half Step(half x)
			{
				return smoothstep(_ToonThreshold - _ToonSoftness, _ToonThreshold + _ToonSoftness, x);
			}

			half3 Toon(InputData inputData, half3 albedo)
			{
				half3 n = inputData.normalWS;
				Light sun = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
				half lit = Step(dot(n, sun.direction)) * smoothstep(0.3, 0.7, sun.shadowAttenuation);
				half3 ambient = SampleSH(n);
				// The lit side about as bright as the usual look's (a part's faces there get the sun at a slant,
				// not head on); the shade a tinted share of it.
				half3 light = sun.color * 0.6 + ambient * 0.5;
				half3 colour = albedo * light * lerp(_ToonShadowTint.rgb * _ToonShadowLevel, 1, lit);

				#if defined(_ADDITIONAL_LIGHTS)
					uint count = GetAdditionalLightsCount();
					LIGHT_LOOP_BEGIN(count)
						Light lamp = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
						half reach = lamp.distanceAttenuation * lamp.shadowAttenuation;
						colour += albedo * lamp.color * reach * lerp(_ToonShadowLevel * 0.5, 1, Step(dot(n, lamp.direction)));
					LIGHT_LOOP_END
				#endif

				half edge = 1 - saturate(dot(n, inputData.viewDirectionWS));
				half rim = smoothstep(1 - _RimWidth, 1 - _RimWidth + 0.08, edge) * _RimStrength;
				colour += rim * sun.color * saturate(lit + 0.25);
				return colour;
			}

			half4 Fragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
			{
				Cutaway(input.positionWS, input.positionCS.xy);
				// A face seen from behind (drawn both sides) is lit as its back.
				if (!front)
				{
					input.normalWS = -input.normalWS;
					input.normalOS = -input.normalOS;
				}
				half white = lerp(1, Pattern(input.patternPosition, normalize(input.normalOS)), _PatternStrength);
				// (Kept from going below black: a material may stretch a pattern's narrow range of greys to the
				// whole of its two colours, with them outside 0 to 1.)
				half3 albedo = max(lerp(_ShadeColor.rgb, _BaseColor.rgb, white), 0);
				albedo *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;

				InputData inputData = (InputData)0;
				inputData.positionWS = input.positionWS;
				inputData.positionCS = input.positionCS;
				inputData.normalWS = normalize(input.normalWS);
				inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
				inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
				inputData.fogCoord = input.fogFactor;
				inputData.bakedGI = SampleSH(inputData.normalWS);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData surface = (SurfaceData)0;
				surface.albedo = albedo;
				surface.smoothness = _Smoothness;
				surface.occlusion = 1;
				surface.alpha = 1;
				surface.normalTS = half3(0, 0, 1);

				half4 colour = UniversalFragmentPBR(inputData, surface);
				if (_Toon > 0)
					colour.rgb = lerp(colour.rgb, Toon(inputData, albedo), _Toon);
				colour.rgb = MixFog(colour.rgb, inputData.fogCoord);
				return half4(colour.rgb, 1);
			}
			ENDHLSL
		}

		// The outline: the part drawn again a little bigger, inside out, in a dark shade of its colour, so only a
		// rim of it shows round the edge. The parts are boxes, so each corner is pushed out along all three of its
		// axes by the same distance in metres (not along the normals, which on a box split apart at the corners).
		// A bit thicker further off, so far characters keep a line. Unticked, it draws nothing.
		Pass
		{
			Name "Outline"
			Tags { "LightMode" = "SRPDefaultUnlit" }
			Cull Front
			ZWrite On

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#pragma multi_compile_fog

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float fogFactor : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
			};

			Varyings Vertex(float3 positionOS : POSITION, float3 normalOS : NORMAL)
			{
				Varyings output = (Varyings)0;
				if (_Outline < 0.5)
					return output;

				float3 size = float3(length(unity_ObjectToWorld._m00_m10_m20),
					length(unity_ObjectToWorld._m01_m11_m21),
					length(unity_ObjectToWorld._m02_m12_m22));
				float3 centreWS = TransformObjectToWorld(float3(0, 0, 0));
				float width = _OutlineWidth * max(1, distance(centreWS, GetCameraPositionWS()) / 6);
				if (_OutlineAlongNormals > 0.5)
				{
					// Round things (a cylinder, a sphere): out along the surface, the same metres however stretched.
					float3 positionWS = TransformObjectToWorld(positionOS) + normalize(TransformObjectToWorldNormal(normalOS)) * width;
					output.positionCS = TransformWorldToHClip(positionWS);
				}
				else
				{
					float3 grown = positionOS + sign(positionOS) * width / max(size, 0.0001);
					output.positionCS = TransformObjectToHClip(grown);
				}
				output.positionWS = TransformObjectToWorld(positionOS);
				output.fogFactor = ComputeFogFactor(output.positionCS.z);
				return output;
			}

			half4 Fragment(Varyings input) : SV_Target
			{
				Cutaway(input.positionWS, input.positionCS.xy);
				half3 colour = _BaseColor.rgb * _OutlineColor.rgb;
				return half4(MixFog(colour, input.fogFactor), 1);
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ZTest LEqual
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

			float3 _LightDirection;
			float3 _LightPosition;

			float4 Vertex(float3 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
			{
				float3 positionWS = TransformObjectToWorld(positionOS);
				float3 normalWS = TransformObjectToWorldNormal(normalOS);
				#if _CASTING_PUNCTUAL_LIGHT_SHADOW
					float3 toLight = normalize(_LightPosition - positionWS);
				#else
					float3 toLight = _LightDirection;
				#endif
				float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight));

				// Nothing of the caster may fall in front of the light's near plane.
				#if UNITY_REVERSED_Z
					positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
				#else
					positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
				#endif
				return positionCS;
			}

			half4 Fragment() : SV_Target
			{
				return 0;
			}
			ENDHLSL
		}

		Pass
		{
			Name "DepthOnly"
			Cull [_Cull]
			Tags { "LightMode" = "DepthOnly" }
			ColorMask R

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
			};

			Varyings Vertex(float3 positionOS : POSITION)
			{
				Varyings output;
				output.positionWS = TransformObjectToWorld(positionOS);
				output.positionCS = TransformWorldToHClip(output.positionWS);
				return output;
			}

			half4 Fragment(Varyings input) : SV_Target
			{
				Cutaway(input.positionWS, input.positionCS.xy);
				return 0;
			}
			ENDHLSL
		}
	}
}
