// 声音：运行时用 PCM 合成的音效（无外部音效资源）+ Resources/Audio/jd-bgm 循环 BGM。
// 设计 10：每种危险一个能单独辨认的前兆音——落石前兆=沙沙（rock_telegraph）、落石砸落=闷响（rock_fall）、
// 水=低频涌动（water）、灯油 ≤1 时灯芯噼啪（oil_low）。其余为操作与流程音效。
// 静态实例不缓存 Unity 资源：域重载关闭时每个 Play 都重建 GameObject 与 AudioClip。

using System;
using System.Collections.Generic;
using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    public sealed class AudioFx : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const float BgmBaseVolume = 0.30f;
        private const string LevelPrefKey = Tuning.SaveKey + ".audio_level";
        private static AudioFx _instance;
        // 总音量档位（0=静音 1=低 2=中 3=高）：存在独立 PlayerPrefs 键（不写存档）。
        // 域重载关闭时静态字段跨 Play 残留，但每次 Awake 都从 PlayerPrefs 重新读取并应用。
        private static int _level = 3;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private readonly List<float> _poolBase = new List<float>();
        private readonly Dictionary<string, AudioSource> _loops = new Dictionary<string, AudioSource>();
        private readonly Dictionary<string, float> _loopBase = new Dictionary<string, float>();
        private AudioSource _bgm;
        private int _next;

        /// 当前音量档位（0..3）。AudioFx 实例还没创建时也能读到正确值（直接读已保存的 PlayerPrefs）。
        public static int Level
        {
            get
            {
                if (_instance != null) return _level;
                return ReadSavedLevel();
            }
        }

        // 读取已保存档位：缺省或越界 / 非法一律回默认 3（高）。
        private static int ReadSavedLevel()
        {
            var lv = PlayerPrefs.GetInt(LevelPrefKey, 3);
            return lv >= 0 && lv <= 3 ? lv : 3;
        }

        /// 档位系数：0 → 0（静音），1 → 0.35，2 → 0.65，3 → 1.0。静音只把输出乘 0，不改播放状态。
        public static float FactorFor(int level)
        {
            switch (level)
            {
                case 0: return 0f;
                case 1: return 0.35f;
                case 2: return 0.65f;
                default: return 1f;
            }
        }

        /// 设置总音量档位（0..3，越界钳制）：写独立 PlayerPrefs 键并立即应用到 BGM / 循环源 / 池源。
        public static void SetLevel(int level)
        {
            if (level < 0) level = 0;
            else if (level > 3) level = 3;
            _level = level;
            PlayerPrefs.SetInt(LevelPrefKey, _level);
            PlayerPrefs.Save();
            if (_instance != null) _instance.ApplyLevel();
        }

        private void ApplyLevel()
        {
            var factor = FactorFor(_level);
            if (_bgm != null) _bgm.volume = BgmBaseVolume * factor;
            for (var i = 0; i < _pool.Count; i++)
            {
                var src = _pool[i];
                if (src == null) continue;
                var baseVol = i < _poolBase.Count ? _poolBase[i] : 0f;
                src.volume = baseVol * factor;
            }
            foreach (var kv in _loops)
            {
                var src = kv.Value;
                if (src == null) continue;
                float baseVol;
                if (!_loopBase.TryGetValue(kv.Key, out baseVol)) continue;
                src.volume = baseVol * factor;
            }
        }

        /// 取（或懒创建）音频管家；域重载关闭时 _instance 可能指向已销毁对象，Unity 的 == 会判空后重建。
        public static AudioFx Ensure()
        {
            if (_instance != null) return _instance;
            var existing = FindAnyObjectByType<AudioFx>();
            if (existing != null) { _instance = existing; return existing; }
            var go = new GameObject("JingDengAudio");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AudioFx>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            _level = ReadSavedLevel();
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            BuildClips();
            _pool.Clear();
            _poolBase.Clear();
            for (var i = 0; i < 6; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _pool.Add(s);
                _poolBase.Add(0f);
            }
            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.playOnAwake = false;
            _bgm.loop = true;
            _bgm.spatialBlend = 0f;
            _bgm.volume = BgmBaseVolume * FactorFor(_level);
            var bgmClip = Resources.Load<AudioClip>("Audio/jd-bgm");
            if (bgmClip != null)
            {
                _bgm.clip = bgmClip;
                _bgm.Play();
            }
            Debug.Log("[AudioFx] 就绪：合成音效 " + _clips.Count + " 个，BGM=" + (bgmClip == null ? "缺" : bgmClip.name + "/" + bgmClip.length.ToString("0.0") + "s"));
        }

        /// 播一次音效。volume 0..1，pitch 1 为原调。
        public static void Play(string id, float volume = 1f, float pitch = 1f)
        {
            if (string.IsNullOrEmpty(id)) return;
            var fx = _instance != null ? _instance : Ensure();
            fx.PlayInternal(id, volume, pitch);
        }

        /// 开 / 关循环音效（危险环境音）。on=false 时没播放过也安全。
        public static void SetLoop(string id, bool on, float volume = 1f)
        {
            if (string.IsNullOrEmpty(id)) return;
            AudioFx fx;
            if (_instance != null) fx = _instance;
            else if (on) fx = Ensure();
            else return;
            fx.SetLoopInternal(id, on, volume);
        }

        /// 全部循环静音（离开房间 / 暂停时调用）。
        public static void StopAllLoops()
        {
            var fx = _instance;
            if (fx == null) return;
            foreach (var kv in fx._loops)
            {
                if (kv.Value != null && kv.Value.isPlaying) kv.Value.Stop();
            }
        }

        private void PlayInternal(string id, float volume, float pitch)
        {
            AudioClip clip;
            if (!_clips.TryGetValue(id, out clip) || clip == null) return;
            var idx = _next;
            var src = _pool[idx];
            _next = (_next + 1) % _pool.Count;
            var baseVol = Mathf.Clamp01(volume);
            _poolBase[idx] = baseVol;
            src.Stop();
            src.clip = clip;
            src.loop = false;
            src.volume = baseVol * FactorFor(_level);
            src.pitch = Mathf.Max(0.05f, pitch);
            src.Play();
        }

        private void SetLoopInternal(string id, bool on, float volume)
        {
            AudioSource src;
            if (!_loops.TryGetValue(id, out src) || src == null)
            {
                if (!on) return;
                AudioClip clip;
                if (!_clips.TryGetValue(id, out clip) || clip == null) return;
                var go = new GameObject("Loop_" + id);
                go.transform.SetParent(transform, false);
                src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = true;
                src.spatialBlend = 0f;
                src.clip = clip;
                src.volume = 0f;
                src.Play();
                _loops[id] = src;
            }
            if (on)
            {
                var baseVol = Mathf.Clamp01(volume);
                _loopBase[id] = baseVol;
                if (!src.isPlaying) src.Play();
                src.volume = baseVol * FactorFor(_level);
            }
            else if (src.isPlaying)
            {
                src.Stop();
            }
        }

        // —— 合成音效 ——

        private void BuildClips()
        {
            _clips.Clear();
            _clips["step"] = Step();
            _clips["jump"] = Jump();
            _clips["land"] = Land();
            _clips["ladder"] = Ladder();
            _clips["pickup"] = Pickup();
            _clips["spark"] = Make("spark", 0.42f, (t, d) =>
            {
                var envelope = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 10f) * (1f - t / d);
                return envelope * (Sin(t, 523.25f) * 0.5f + Sin(t, 1046.5f) * 0.21f + Sin(t, 1572f) * 0.08f);
            });
            _clips["wick"] = Wick();
            _clips["box_open"] = Box(true);
            _clips["box_close"] = Box(false);
            _clips["rock_telegraph"] = RockTelegraph();
            _clips["rock_fall"] = RockFall();
            _clips["rock_hit"] = RockHit();
            _clips["water"] = WaterLoop();
            _clips["oil_low"] = OilLow();
            _clips["fail"] = Fail();
            _clips["return_hub"] = ReturnHub();
            _clips["ui_move"] = UiBlip("ui_move", 0.04f, 780f, 780f, 0.18f);
            _clips["ui_confirm"] = UiBlip("ui_confirm", 0.12f, 620f, 990f, 0.26f);
        }

        private static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)(n * 374761393 + 668265263);
                x = (x ^ (x >> 13)) * 1274126177u;
                x ^= x >> 16;
                return (x & 0xFFFF) / 32767.5f - 1f;
            }
        }

        private static float Sin(float t, float freq)
        {
            return Mathf.Sin(2f * Mathf.PI * freq * t);
        }

        private static AudioClip Make(string name, float seconds, Func<float, float, float> sample)
        {
            var n = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
            var data = new float[n];
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)SampleRate;
                var v = sample(t, seconds);
                if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
                data[i] = v;
            }
            var clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 脚步：短促的鞋底摩擦噪声 + 一点低频。
        private static AudioClip Step()
        {
            return Make("step", 0.085f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 52f);
                var n = Hash(i) * 0.7f + Hash(i + 7919) * 0.3f;
                return (n * 0.55f + Sin(t, 190f) * 0.35f) * env;
            });
        }

        // 跳跃：上扬的正弦 + 轻噪声。
        private static AudioClip Jump()
        {
            return Make("jump", 0.16f, delegate(float t, float d)
            {
                var p = t / d;
                var f = 220f + 300f * p * p;
                var phase = 2f * Mathf.PI * (220f * t + 300f * t * p * p * 0.5f);
                var env = Mathf.Min(1f, t / 0.01f) * (1f - p) * (1f - p);
                return (Mathf.Sin(phase) * 0.7f + Sin(t, f * 0.5f) * 0.25f) * env;
            });
        }

        // 落地：闷响。
        private static AudioClip Land()
        {
            return Make("land", 0.14f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 34f);
                return (Sin(t, 82f) * 0.8f + Hash(i) * 0.3f * Mathf.Exp(-t * 80f)) * env;
            });
        }

        // 爬梯：木头轻敲。
        private static AudioClip Ladder()
        {
            return Make("ladder", 0.07f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 60f);
                return (Sin(t, 260f) * 0.55f + Hash(i) * 0.35f) * env;
            });
        }

        // 拾取：两段上行小提示音。
        private static AudioClip Pickup()
        {
            return Make("pickup", 0.18f, delegate(float t, float d)
            {
                if (t < 0.07f)
                {
                    var e = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 22f);
                    return Sin(t, 660f) * 0.55f * e;
                }
                var t2 = t - 0.07f;
                var e2 = Mathf.Min(1f, t2 / 0.004f) * Mathf.Exp(-t2 * 16f);
                return (Sin(t2, 990f) * 0.55f + Sin(t2, 1320f) * 0.18f) * e2;
            });
        }

        // 灯芯：温暖的三和弦琶音。
        private static AudioClip Wick()
        {
            return Make("wick", 0.55f, delegate(float t, float d)
            {
                var v = 0f;
                var freqs = new[] { 523.25f, 659.25f, 783.99f, 1046.5f };
                for (var k = 0; k < freqs.Length; k++)
                {
                    var start = k * 0.055f;
                    if (t < start) continue;
                    var tt = t - start;
                    var e = Mathf.Min(1f, tt / 0.008f) * Mathf.Exp(-tt * 5.5f);
                    v += Sin(tt, freqs[k]) * 0.28f * e;
                }
                return v;
            });
        }

        // 灯匣开 / 合：木质短音 + 咔哒。
        private static AudioClip Box(bool open)
        {
            return Make(open ? "box_open" : "box_close", 0.16f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var p = t / d;
                var f = open ? 300f + 160f * p : 440f - 180f * p;
                var env = Mathf.Min(1f, t / 0.006f) * (1f - p * 0.8f) * Mathf.Exp(-t * 14f);
                return (Mathf.Sin(2f * Mathf.PI * (open ? (300f * t + 80f * t * p) : (440f * t - 90f * t * p))) * 0.5f
                    + Hash(i) * 0.22f * Mathf.Exp(-t * 70f)) * env;
            });
        }

        // 落石前兆：沙沙声（带缓慢起伏的循环噪声）。
        private static AudioClip RockTelegraph()
        {
            const float dur = 0.8f;
            var n = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[n];
            float lp = 0f;
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)SampleRate;
                var white = Hash(i);
                lp += (white - lp) * 0.35f; // 轻低通，像碎石摩擦
                var hiss = white - lp * 0.6f;
                var grain = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 7.5f * t) * Mathf.Sin(2f * Mathf.PI * 0.625f * t);
                var edge = Mathf.Min(1f, t / 0.03f) * Mathf.Min(1f, (dur - t) / 0.05f);
                data[i] = Mathf.Clamp(hiss * 0.45f * grain * edge, -1f, 1f);
            }
            var clip = AudioClip.Create("rock_telegraph", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 落石砸落 / 下落：低频下滑 + 噪声。
        private static AudioClip RockFall()
        {
            return Make("rock_fall", 0.32f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var p = t / d;
                var env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 12f);
                var phase = 2f * Mathf.PI * (150f * t - 180f * t * p * 0.5f);
                return (Mathf.Sin(phase) * 0.65f + Hash(i) * 0.3f * Mathf.Exp(-t * 25f)) * env;
            });
        }

        // 落石砸中玩家：更重的碎裂声。
        private static AudioClip RockHit()
        {
            return Make("rock_hit", 0.36f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 11f);
                var crunch = Hash(i) * 0.5f * Mathf.Exp(-t * 28f);
                return (Sin(t, 62f) * 0.75f + Sin(t, 124f) * 0.25f + crunch) * env;
            });
        }

        // 水：低频涌动循环（2 秒，所有分量在 2 秒内都是整数个周期，无缝）。
        private static AudioClip WaterLoop()
        {
            const float dur = 2.0f;
            var n = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[n];
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)SampleRate;
                var swell = 0.62f + 0.38f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                var v = Sin(t, 48f) * 0.36f + Sin(t, 62f) * 0.24f + Sin(t, 86f) * 0.14f + Sin(t, 120f) * 0.06f;
                var phaseMod = Mathf.Sin(2f * Mathf.PI * 0.5f * t) * 0.25f;
                v += Mathf.Sin(2f * Mathf.PI * 96f * t + phaseMod) * 0.08f;
                data[i] = Mathf.Clamp(v * swell * 0.9f, -1f, 1f);
            }
            var clip = AudioClip.Create("water", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 灯油 ≤1：灯芯噼啪。
        private static AudioClip OilLow()
        {
            return Make("oil_low", 0.42f, delegate(float t, float d)
            {
                var i = (int)(t * SampleRate);
                var v = 0f;
                var pops = new[] { 0.03f, 0.10f, 0.18f, 0.25f, 0.33f };
                for (var k = 0; k < pops.Length; k++)
                {
                    var dt = t - pops[k];
                    if (dt < 0f || dt > 0.04f) continue;
                    var e = Mathf.Exp(-dt * 90f);
                    v += (Hash(i + k * 131) * 0.75f + Sin(dt, 1700f + k * 180f) * 0.25f) * e * (k == 0 ? 0.8f : 0.55f);
                }
                return v;
            });
        }

        // 失败：下行三音。
        private static AudioClip Fail()
        {
            return Make("fail", 0.9f, delegate(float t, float d)
            {
                var notes = new[] { 392f, 329.6f, 261.6f, 196f };
                var idx = Mathf.Min(notes.Length - 1, (int)(t / 0.2f));
                var tt = t - idx * 0.2f;
                var env = Mathf.Min(1f, tt / 0.012f) * Mathf.Exp(-tt * 6.5f);
                return (Sin(tt, notes[idx]) * 0.42f + Sin(tt, notes[idx] * 0.5f) * 0.16f) * env;
            });
        }

        // 回井：上行小铃音。
        private static AudioClip ReturnHub()
        {
            return Make("return_hub", 0.62f, delegate(float t, float d)
            {
                var notes = new[] { 440f, 554.4f, 659.3f, 880f };
                var idx = Mathf.Min(notes.Length - 1, (int)(t / 0.105f));
                var tt = t - idx * 0.105f;
                var env = Mathf.Min(1f, tt / 0.01f) * Mathf.Exp(-tt * 6f);
                return (Sin(tt, notes[idx]) * 0.34f + Sin(tt, notes[idx] * 2f) * 0.08f) * env;
            });
        }

        private static AudioClip UiBlip(string name, float dur, float f0, float f1, float amp)
        {
            return Make(name, dur, delegate(float t, float d)
            {
                var p = t / d;
                var f = f0 + (f1 - f0) * p;
                var env = Mathf.Min(1f, t / 0.004f) * (1f - p) * (1f - p);
                return Sin(t, f) * amp * 2f * env;
            });
        }
    }
}
