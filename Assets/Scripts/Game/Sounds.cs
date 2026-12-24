using UnityEngine;

namespace Stud.Game
{
    /// <summary>Card, chip and win sounds generated in code.</summary>
    public sealed class Sounds
    {
        private readonly AudioSource source;
        private readonly AudioClip card, chip, win;
        public bool Muted;

        public Sounds(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            var random = new System.Random(1);
            float last = 0;
            card = Make("card", 0.13f, t =>
            {
                float white = (float)random.NextDouble() * 2 - 1;
                last += (white - last) * 0.35f;
                return last * Mathf.Sin(Mathf.PI * t / 0.13f) * 0.5f;
            });
            chip = Make("chip", 0.11f, t =>
                (Mathf.Sin(2 * Mathf.PI * 2900 * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 4300 * t)) * Mathf.Exp(-60 * t) * 0.3f);
            win = Make("win", 0.8f, t =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                int i = Mathf.Min(3, (int)(t / 0.14f));
                return Mathf.Sin(2 * Mathf.PI * notes[i] * t) * Mathf.Exp(-3.5f * (t - i * 0.14f)) * 0.22f;
            });
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            const int rate = 44100;
            var data = new float[(int)(seconds * rate)];
            for (int i = 0; i < data.Length; i++) data[i] = wave(i / (float)rate);
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Card() => Play(card);
        public void Chip() => Play(chip);
        public void Win() => Play(win);

        private void Play(AudioClip clip)
        {
            if (!Muted) source.PlayOneShot(clip);
        }
    }
}
