// The level's edge, seen: a sheet of digital noise standing where the walls are (LevelBounds), there only
// round the character as it comes near, so that from anywhere else the land goes on as far as the eye can see.
//
// The user's Digital Barrier pictures (Textures/Overlays) are black sheets with pixel holes in them, made to lie
// over the screen. Here the black is a faint dark film and the holes glow: four pictures, a step at a time (stop
// motion, like the menus' buttons), each step moved somewhere else on the wall and some of its rows slid
// sideways, with the glow split a little into its colours.
//
// Laid on by where it is in the world (metres, `_Tile` a picture), so any wall of any length is covered without
// stretching. `_BarrierCentre` (global, set by LevelBounds) is the character: the sheet shows within `_Radius`
// of it, fading out over `_Softness`.
Shader "Collection/Story/Digital Barrier"
{
	Properties
	{
		_Frame1 ("Picture 1", 2D) = "white" {}
		_Frame2 ("Picture 2", 2D) = "white" {}
		_Frame3 ("Picture 3", 2D) = "white" {}
		_Frame4 ("Picture 4", 2D) = "white" {}
		_Tile ("Metres a picture", Float) = 11
		_Steps ("Steps a second", Float) = 8
		[HDR] _Glow ("Glow (the holes)", Color) = (1.25, 0.04, 0.03, 1)
		_Film ("Film (the black)", Color) = (0, 0, 0, 0.35)
		_Split ("Colour split (part of a picture)", Float) = 0.004
		_Slide ("Rows slid sideways (part of a picture)", Float) = 0.04
		_Radius ("Seen within (m) of the character", Float) = 14
		_Softness ("Fading out over (m)", Float) = 7
		_Lines ("Scan lines a metre", Float) = 5
		_Big ("The second layer's size (a part of the first's)", Float) = 0.4
	}

	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
		Blend SrcAlpha OneMinusSrcAlpha
		ZWrite Off
		Cull Off

		Pass
		{
			Tags { "LightMode" = "SRPDefaultUnlit" }

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			TEXTURE2D(_Frame1); TEXTURE2D(_Frame2); TEXTURE2D(_Frame3); TEXTURE2D(_Frame4);
			SAMPLER(sampler_Frame1);

			CBUFFER_START(UnityPerMaterial)
				float4 _Frame1_ST;
				float _Tile, _Steps, _Split, _Slide, _Radius, _Softness, _Lines, _Big;
				float4 _Glow, _Film;
			CBUFFER_END
			float4 _BarrierCentre;

			struct Attributes { float4 positionOS : POSITION; };
			struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

			Varyings Vertex(Attributes input)
			{
				Varyings output;
				output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
				output.positionCS = TransformWorldToHClip(output.positionWS);
				return output;
			}

			float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

			// How much of a hole there is at a place on the picture of this step (0 the black, 1 a hole).
			float Hole(float2 uv, float frame)
			{
				// Repeated here: the pictures are imported clamped, for the screen.
				uv = frac(uv);
				float a;
				if (frame < 0.5) a = SAMPLE_TEXTURE2D(_Frame1, sampler_Frame1, uv).a;
				else if (frame < 1.5) a = SAMPLE_TEXTURE2D(_Frame2, sampler_Frame1, uv).a;
				else if (frame < 2.5) a = SAMPLE_TEXTURE2D(_Frame3, sampler_Frame1, uv).a;
				else a = SAMPLE_TEXTURE2D(_Frame4, sampler_Frame1, uv).a;
				// The holes themselves, and (faintly) the picture's grain in its black, which is not quite opaque.
				float clear = 1 - a;
				return smoothstep(0.35, 0.65, clear) + saturate(clear * 6) * 0.18;
			}

			half4 Fragment(Varyings input) : SV_Target
			{
				float3 p = input.positionWS;

				// Near the character only.
				float away = distance(p, _BarrierCentre.xyz);
				float near = 1 - smoothstep(_Radius - _Softness, _Radius, away);
				if (near <= 0.001)
					discard;

				// Along the wall, whichever way it runs (the walls run along x or z), and up.
				float2 uv = float2(p.x + p.z, p.y) / _Tile;

				// A step at a time: the next picture, put somewhere else, and some rows slid along.
				float tick = floor(_Time.y * _Steps);
				float frame = fmod(tick, 4);
				uv += float2(Hash(tick), Hash(tick + 17.3));
				float row = floor(uv.y * 24);
				float slid = step(0.82, Hash(row + tick * 7.1));
				uv.x += slid * (Hash(row * 3.7 + tick) - 0.5) * _Slide * 2;

				// Two layers: the pictures at their size, and another of them over it at more than twice the size, for
				// bigger blocks among the small.
				float2 big = uv * _Big + float2(0.37, 0.61);
				float other = fmod(frame + 2, 4);
				float2 split = float2(_Split, 0);
				float red = max(Hole(uv + split, frame), Hole(big + split, other));
				float green = max(Hole(uv, frame), Hole(big, other));
				float blue = max(Hole(uv - split, frame), Hole(big - split, other));
				float hole = max(red, max(green, blue));

				float lines = 0.8 + 0.2 * sin((p.y * _Lines + _Time.y * 3) * 6.2832);
				// Brighter still right where the character is up against it.
				float touch = 1 - smoothstep(0, 4, away);

				float3 colour = _Film.rgb * (1 - hole) + float3(red, green, blue) * _Glow.rgb * (1 + touch);
				float alpha = (_Film.a * (1 - hole) + hole * _Glow.a) * lines * near;
				return half4(colour, saturate(alpha));
			}
			ENDHLSL
		}
	}
}
