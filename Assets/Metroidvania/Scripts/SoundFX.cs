using System.Collections.Generic;
using UnityEngine;

// Oyunun ses efektleri. Ses dosyası gerekmez: her ses ilk çalındığında kodla üretilir.
// Kendi sesini kullanmak istersen dosyayı Assets/.../Resources/Sounds/ klasörüne
// aynı adla koy (örn. Resources/Sounds/Hit.wav), o dosya otomatik kullanılır.
// Sahneye eklemen gerekmez, ilk kullanıldığında kendini oluşturur.
//   SoundFX.Play(Sfx.Hit);
//   SoundFX.Play(Sfx.EnemyShoot, transform.position);  // uzaktaysa daha kısık
public enum Sfx { Swing, Hit, Kill, Clink, Hurt, Death, Jump, Land, Dash, Heal, Bench, Pickup, EnemyShoot,
                  BossRoar, BossSlam, BossSwing, Crumble,
                  Fireball, Shriek, Beam, ChargeReady,
                  Coin, Buy, Equip, MapOpen }

public class SoundFX : MonoBehaviour
{
    public static float MasterVolume = 0.8f;
    // Bu mesafeden (birim) uzaktaki dünyadaki sesler duyulmaz
    const float HearingDistance = 18f;
    const int Voices = 10;
    const int Rate = 44100;

    static SoundFX instance;
    readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
    AudioSource[] sources;
    int nextSource;

    static SoundFX Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("SoundFX").AddComponent<SoundFX>();
            return instance;
        }
    }

    void Awake()
    {
        sources = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            sources[i] = gameObject.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].spatialBlend = 0f;
        }
    }

    public static void Play(Sfx sound, float volume = 1f, float pitchVariation = 0.08f)
    {
        Instance.PlayClip(sound, volume, pitchVariation);
    }

    // Dünyadaki bir noktadan gelen ses: kameradan uzaklaştıkça kısılır
    public static void Play(Sfx sound, Vector3 position, float volume = 1f)
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector2.Distance(cam.transform.position, position);
            volume *= Mathf.Clamp01(1f - d / HearingDistance);
            if (volume <= 0.01f) return;
        }
        Instance.PlayClip(sound, volume, 0.08f);
    }

    void PlayClip(Sfx sound, float volume, float pitchVariation)
    {
        AudioClip clip = GetClip(sound);
        if (clip == null) return;
        AudioSource s = sources[nextSource];
        nextSource = (nextSource + 1) % Voices;
        s.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        s.PlayOneShot(clip, volume * MasterVolume);
    }

    AudioClip GetClip(Sfx sound)
    {
        if (clips.TryGetValue(sound, out AudioClip clip)) return clip;
        clip = Resources.Load<AudioClip>("Sounds/" + sound);
        if (clip == null)
        {
            float[] data = Synthesize(sound);
            clip = AudioClip.Create(sound.ToString(), data.Length, 1, Rate, false);
            clip.SetData(data, 0);
        }
        clips[sound] = clip;
        return clip;
    }

    // ---------- Ses sentezi ----------

    static float[] Synthesize(Sfx sound)
    {
        switch (sound)
        {
            // Kılıç savurma: süzgeçten geçen hışırtı, kesim frekansı yükselip düşer
            case Sfx.Swing:
                return Build(0.18f, (t, s) =>
                    s.Lowpass(s.Noise(), Lerp3(500f, 3200f, 600f, t / 0.18f)) * Env(t, 0.02f, 0.16f) * 0.9f);

            // Düşmana vuruş: kısa çıtırtı + aşağı kayan tok darbe
            case Sfx.Hit:
                return Build(0.2f, (t, s) =>
                    s.Sine(Slide(200f, 55f, t, 18f)) * Mathf.Exp(-t * 22f) * 0.9f
                    + s.Highpass(s.Noise()) * Mathf.Exp(-t * 70f) * 0.6f);

            // Düşman ölümü: daha derin darbe + dağılan gürültü
            case Sfx.Kill:
                return Build(0.5f, (t, s) =>
                    Soft(s.Sine(Slide(150f, 35f, t, 8f)) * Mathf.Exp(-t * 9f) * 1.2f
                    + s.Lowpass(s.Noise(), Mathf.Lerp(4000f, 300f, t / 0.5f)) * Mathf.Exp(-t * 7f) * 0.7f));

            // Dikene/metale vuruş: tiz, metalik çınlama
            case Sfx.Clink:
                return Build(0.3f, (t, s) =>
                    (s.Sine(1760f) * 0.5f + s.Sine(2637f, 1) * 0.3f + s.Sine(3950f, 2) * 0.2f) * Mathf.Exp(-t * 18f) * 0.6f
                    + s.Highpass(s.Noise()) * Mathf.Exp(-t * 90f) * 0.4f);

            // Oyuncu hasar alıyor: bozuk, alçak "ugh" darbesi
            case Sfx.Hurt:
                return Build(0.35f, (t, s) =>
                    Soft(s.Square(Slide(160f, 70f, t, 6f)) * Env(t, 0.005f, 0.3f) * 0.8f
                    + s.Lowpass(s.Noise(), 1500f) * Mathf.Exp(-t * 15f) * 0.8f) * 0.8f);

            // Oyuncu ölümü: titreyerek alçalan ton
            case Sfx.Death:
                return Build(1.2f, (t, s) =>
                    s.Sine(Mathf.Lerp(420f, 70f, t / 1.2f) * (1f + 0.03f * Mathf.Sin(t * 40f))) * Env(t, 0.01f, 1.15f) * 0.7f);

            // Zıplama: yukarı kayan yumuşak "fup"
            case Sfx.Jump:
                return Build(0.14f, (t, s) =>
                    (s.Sine(Mathf.Lerp(220f, 480f, t / 0.14f)) * 0.5f + s.Lowpass(s.Noise(), 1200f) * 0.5f) * Env(t, 0.01f, 0.13f) * 0.5f);

            // Yere iniş: boğuk tıp
            case Sfx.Land:
                return Build(0.1f, (t, s) =>
                    (s.Lowpass(s.Noise(), 400f) * 1.5f + s.Sine(Slide(110f, 50f, t, 30f)) * 0.6f) * Mathf.Exp(-t * 40f) * 0.7f);

            // Dash: güçlü, alçalan hışırtı
            case Sfx.Dash:
                return Build(0.28f, (t, s) =>
                    s.Lowpass(s.Noise(), Mathf.Lerp(5000f, 300f, t / 0.28f)) * Env(t, 0.01f, 0.27f) * 1.1f);

            // İyileşme: parlayan üç notalı akor
            case Sfx.Heal:
                return Build(0.7f, (t, s) =>
                    Note(s, 523.3f, t, 0f, 0) + Note(s, 659.3f, t, 0.06f, 1) + Note(s, 784f, t, 0.12f, 2) + Note(s, 1046.5f, t, 0.18f, 3));

            // Bank: yumuşak, uzun akor
            case Sfx.Bench:
                return Build(1.4f, (t, s) =>
                    (s.Sine(261.6f) + s.Sine(329.6f, 1) * 0.8f + s.Sine(392f, 2) * 0.7f + s.Sine(523.3f, 3) * 0.4f)
                    * Env(t, 0.15f, 1.25f) * 0.25f);

            // Yetenek alma: yükselen arpej
            // Akçe toplama: kısa, parlak iki nota
            case Sfx.Coin:
                return Build(0.25f, (t, s) =>
                    (Note(s, 1568f, t, 0f, 0) + Note(s, 2093f, t, 0.05f, 1)) * 1.4f);

            // Satın alma: para şıkırtısı + yükselen akor
            case Sfx.Buy:
                return Build(0.7f, (t, s) =>
                    s.Highpass(s.Noise()) * Mathf.Exp(-t * 25f) * 0.35f
                    + Note(s, 523.3f, t, 0.03f, 0) + Note(s, 659.3f, t, 0.1f, 1) + Note(s, 784f, t, 0.17f, 2) * 1.2f);

            // Tılsım takma: tok, metalik "tık"
            case Sfx.Equip:
                return Build(0.3f, (t, s) =>
                    s.Sine(Slide(900f, 440f, t, 30f)) * Mathf.Exp(-t * 20f) * 0.6f
                    + s.Sine(1320f, 1) * Mathf.Exp(-t * 30f) * 0.25f);

            // Harita açma: kâğıt hışırtısı
            case Sfx.MapOpen:
                return Build(0.35f, (t, s) =>
                    s.Lowpass(s.Noise(), Lerp3(800f, 2500f, 600f, t / 0.35f)) * Env(t, 0.05f, 0.35f) * 0.6f);

            case Sfx.Pickup:
                return Build(1.0f, (t, s) =>
                    Note(s, 392f, t, 0f, 0) + Note(s, 523.3f, t, 0.1f, 1) + Note(s, 659.3f, t, 0.2f, 2)
                    + Note(s, 784f, t, 0.3f, 3) + Note(s, 1046.5f, t, 0.4f, 4) * 1.3f);

            // Düşman ateşi: alçalan "pew"
            case Sfx.EnemyShoot:
                return Build(0.16f, (t, s) =>
                    (s.Square(Slide(700f, 250f, t, 14f)) * 0.3f + s.Lowpass(s.Noise(), 2000f) * 0.3f) * Env(t, 0.005f, 0.15f) * 0.6f);

            // Boss kükremesi: titreyen, bozuk, alçak hırıltı
            case Sfx.BossRoar:
                return Build(1.4f, (t, s) =>
                    Soft(s.Lowpass(s.Square(62f + 8f * Mathf.Sin(t * 23f)) * 0.7f + s.Noise() * 0.9f,
                                   650f + 350f * Mathf.Sin(t * 9f)) * 3f) * Env(t, 0.12f, 1.35f) * 0.9f);

            // Boss yere çakılıyor: çok derin darbe + gümbürtü
            case Sfx.BossSlam:
                return Build(0.8f, (t, s) =>
                    Soft(s.Sine(Slide(95f, 28f, t, 5f)) * Mathf.Exp(-t * 5f) * 1.6f
                    + s.Lowpass(s.Noise(), Mathf.Lerp(2500f, 200f, t / 0.8f)) * Mathf.Exp(-t * 6f) * 1.2f));

            // Boss'un ağır kılıç savuruşu: kalın, uzun hışırtı
            case Sfx.BossSwing:
                return Build(0.32f, (t, s) =>
                    (s.Lowpass(s.Noise(), Lerp3(250f, 1800f, 300f, t / 0.32f)) * 1.3f
                    + s.Sine(Slide(160f, 70f, t, 6f)) * 0.25f) * Env(t, 0.04f, 0.3f));

            // Ruh ateşi: yükselen tonlu, parlak fışkırma
            case Sfx.Fireball:
                return Build(0.4f, (t, s) =>
                    (s.Sine(Slide(250f, 900f, t, 9f)) * 0.4f * Mathf.Exp(-t * 6f)
                    + s.Lowpass(s.Noise(), Lerp3(800f, 4000f, 900f, t / 0.4f)) * 0.9f) * Env(t, 0.01f, 0.38f));

            // Ruh çığlığı: titreyen, tiz, ürkütücü haykırış
            case Sfx.Shriek:
                return Build(0.6f, (t, s) =>
                    Soft((s.Square(520f + 140f * Mathf.Sin(t * 55f)) * 0.35f
                    + s.Sine(1040f + 200f * Mathf.Sin(t * 37f), 1) * 0.35f
                    + s.Highpass(s.Noise()) * 0.6f) * 1.5f) * Env(t, 0.02f, 0.58f) * 0.7f);

            // Kılıç dalgası: keskin, havayı yaran savuruş
            case Sfx.Beam:
                return Build(0.35f, (t, s) =>
                    (s.Highpass(s.Noise()) * Env(t, 0.005f, 0.2f) * 0.9f
                    + s.Sine(Slide(1400f, 300f, t, 10f)) * Env(t, 0.005f, 0.34f) * 0.5f));

            // Güçlü kesik doldu: kısa, parlak çınlama
            case Sfx.ChargeReady:
                return Build(0.35f, (t, s) =>
                    (s.Sine(1318.5f) * 0.5f + s.Sine(1975.5f, 1) * 0.35f) * Mathf.Exp(-t * 12f) * 0.7f);

            // Kaya ufalanması: çıtırtılı, boğuk dağılma
            case Sfx.Crumble:
                return Build(0.4f, (t, s) =>
                    s.Lowpass(s.Noise() * (s.Noise() > 0.6f ? 1f : 0.25f), 1100f) * Mathf.Exp(-t * 8f) * 1.6f);
        }
        return new float[1];
    }

    // Her örnek için zaman (sn) ve osilatör durumunu verip sesi doldurur, sonra normalize eder
    static float[] Build(float length, System.Func<float, Synth, float> sample)
    {
        int n = Mathf.CeilToInt(length * Rate);
        var data = new float[n];
        var synth = new Synth();
        float peak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            data[i] = sample((float)i / Rate, synth);
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        // Kısa kenar yumuşatma (tık sesini önler) + en yüksek seviyeyi sınırla
        float gain = peak > 1f ? 1f / peak : 1f;
        int fade = Mathf.Min(n, Rate / 200);
        for (int i = 0; i < n; i++)
        {
            data[i] *= gain;
            if (i >= n - fade) data[i] *= (float)(n - 1 - i) / fade;
        }
        return data;
    }

    // Zarf: attack sürede yükselir, sonra length sonunda sıfıra iner
    static float Env(float t, float attack, float length)
    {
        if (t < attack) return t / attack;
        return Mathf.Clamp01(1f - (t - attack) / Mathf.Max(0.0001f, length - attack));
    }

    // from'dan to'ya üstel kayan frekans
    static float Slide(float from, float to, float t, float speed)
    {
        return to + (from - to) * Mathf.Exp(-t * speed);
    }

    static float Lerp3(float a, float b, float c, float k)
    {
        return k < 0.4f ? Mathf.Lerp(a, b, k / 0.4f) : Mathf.Lerp(b, c, (k - 0.4f) / 0.6f);
    }

    // Yumuşak doyum (biraz kirli, dolgun ses)
    static float Soft(float x)
    {
        return (float)System.Math.Tanh(x);
    }

    // start anında başlayan, çan gibi sönen nota
    static float Note(Synth s, float freq, float t, float start, int osc)
    {
        float nt = t - start;
        float v = s.Sine(freq, osc) * 0.6f + s.Sine(freq * 2f, osc + 5) * 0.15f;
        return nt < 0f ? 0f : v * Mathf.Min(1f, nt / 0.005f) * Mathf.Exp(-nt * 5f) * 0.35f;
    }

    // Osilatör ve süzgeç durumları (her örnekte aynı sırayla çağrılmalı)
    class Synth
    {
        readonly float[] phase = new float[12];
        float low, high, highPrev;
        readonly System.Random rng = new System.Random(1234);

        public float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

        public float Sine(float freq, int osc = 0)
        {
            phase[osc] = Mathf.Repeat(phase[osc] + freq / Rate, 1f);
            return Mathf.Sin(phase[osc] * Mathf.PI * 2f);
        }

        public float Square(float freq, int osc = 0)
        {
            phase[osc] = Mathf.Repeat(phase[osc] + freq / Rate, 1f);
            return phase[osc] < 0.5f ? 1f : -1f;
        }

        // Tek kutuplu alçak geçiren süzgeç
        public float Lowpass(float x, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            low += (x - low) * a;
            return low;
        }

        // Basit yüksek geçiren süzgeç (çıtırtı için)
        public float Highpass(float x)
        {
            high = 0.85f * (high + x - highPrev);
            highPrev = x;
            return high;
        }
    }
}
