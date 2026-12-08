using UnityEngine;

namespace Collection
{
	/// <summary>
	/// The collection's one UI sound (Resources/Audio/generic ui), played at different pitches for
	/// different things: moving the selection low and quiet, pressing a button at a random pitch,
	/// picking up high and putting down lower. A few sources in turn, so that sounds close together
	/// do not cut each other off. Made the first time it is wanted and kept across scenes.
	/// </summary>
	public static class UISound
	{
		private const string ClipPath = "Audio/generic ui";
		private const int Voices = 4;

		private static AudioClip clip;
		private static AudioSource[] sources;
		private static int next;

		/// The selection moved to another button or option.
		public static void Select() => Play(0.72f, 0.3f);

		/// A button pressed, an option chosen.
		public static void Press() => Play(Random.Range(0.85f, 1.3f), 0.75f);

		/// Something picked up (a jigsaw piece).
		public static void PickUp() => Play(1.45f, 0.75f);

		/// Something put down (a jigsaw piece).
		public static void Drop() => Play(1.05f, 0.75f);

		public static void Play(float pitch, float volume)
		{
			if (sources == null || sources[0] == null)
			{
				clip = Resources.Load<AudioClip>(ClipPath);
				var holder = new GameObject("UI Sound");
				Object.DontDestroyOnLoad(holder);
				sources = new AudioSource[Voices];
				for (int i = 0; i < Voices; i++)
				{
					sources[i] = holder.AddComponent<AudioSource>();
					sources[i].playOnAwake = false;
					sources[i].spatialBlend = 0f;
					sources[i].ignoreListenerPause = true;
				}
			}
			if (clip == null) return;
			AudioSource source = sources[next];
			next = (next + 1) % Voices;
			source.pitch = pitch;
			source.volume = volume;
			source.clip = clip;
			source.Play();
		}
	}
}
