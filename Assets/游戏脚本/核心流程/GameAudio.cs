// 管理音乐与音效两个声道，按流程和关卡切换曲目，并应用音量设置。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        AudioSource music, sfx;
        AudioClip theme, combat;
        static readonly string[] StageTracks = {"雾之湖探索", "红魔馆正门探索", "红魔馆内部探索"};
        static readonly string[] BossTracks = {"琪露诺首领战", "红美铃首领战", "十六夜咲夜首领战"};
        public float Master = 0.7f, Music = 0.45f, Effects = 0.7f;
        // 创建音乐和音效声道，准备运行时使用的音频。
        public void Awake()
        {
            Instance = this;
            music = gameObject.AddComponent<AudioSource>();
            // Awake 创建音乐播放所需的 AudioSource。
            sfx = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            Master = PlayerPrefs.GetFloat("sxt.master", .7f);
            Music = PlayerPrefs.GetFloat("sxt.music", .45f);
            Effects = PlayerPrefs.GetFloat("sxt.effects", .7f);
            theme = Melody(false);
            combat = Melody(true);
            Apply();
        }

        AudioClip Melody(bool battle)
        {
            int rate = 22050;
            float beat = battle ? .22f : .38f;
            int len = (int)(rate * beat * 32);
            float[] samples = new float[len];
            int[] notes = {0, 7, 10, 12, 7, 3, 5, 7, 0, 3, 7, 10, 5, 3, 2, -2};
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / rate;
                int n = (int)(t / beat);
                float local = t % beat;
                float hz = 220 * Mathf.Pow(2, notes[n % notes.Length] / 12f);
                samples[i] = (.08f * Mathf.Sin(t * hz * Mathf.PI * 2) + .025f * Mathf.Sin(t * hz * 2 * Mathf.PI * 2)) * Mathf.Exp(-local * 6);
            }

            var c = AudioClip.Create(battle ? "原创战斗试作曲" : "原创探索试作曲", len, 1, rate, false);
            c.SetData(samples, 0);
            return c;
        }

        public void PlayMenuMusic()
        {
            PlayMusic(theme);
        }

        public void PlayStageMusic(int stage)
        {
            PlayTrack(StageTracks[stage], theme);
        }

        // 根据关卡和是否位于露台选择首领战曲目。
        public void PlayBossMusic(int stage, bool roof)
        {
            PlayTrack(roof ? "蕾米莉亚首领战" : BossTracks[stage], combat);
        }

        void PlayTrack(string track, AudioClip fallback)
        {
            if (music.clip && music.clip.name == track)
                return;
            var clip = Resources.Load<AudioClip>("音乐/" + track);
            PlayMusic(clip ? clip : fallback);
        }

        void PlayMusic(AudioClip clip)
        {
            if (music.clip == clip)
                return;
            music.clip = clip;
            music.Play();
        }

        // 将保存的音量设置应用到当前声道。
        public void Apply()
        {
            AudioListener.volume = Master;
            music.volume = Music;
            sfx.volume = Effects;
            PlayerPrefs.SetFloat("sxt.master", Master);
            PlayerPrefs.SetFloat("sxt.music", Music);
            PlayerPrefs.SetFloat("sxt.effects", Effects);
        }

        readonly Dictionary<(float frequency, int length), AudioClip> tones = new Dictionary<(float frequency, int length), AudioClip>();
        public void Tone(float hz, float duration = .08f)
        {
            const int rate = 22050;
            int length = Mathf.Max(1, (int)(rate * duration));
            var key = (hz, length);
            if (!tones.TryGetValue(key, out var clip))
            {
                var samples = new float[length];
                for (int index = 0; index < length; index++)
                {
                    float time = (float)index / rate;
                    samples[index] = .08f * Mathf.Sin(time * hz * 2 * Mathf.PI) * (1f - (float)index / length);
                }

                clip = AudioClip.Create("反馈", length, 1, rate, false);
                clip.SetData(samples, 0);
                tones.Add(key, clip);
            }

            sfx.PlayOneShot(clip);
        }

        void OnDestroy()
        {
            foreach (var tone in tones.Values)
                Destroy(tone);
            if (theme)
                Destroy(theme);
            if (combat)
                Destroy(combat);
        }
    }
}
