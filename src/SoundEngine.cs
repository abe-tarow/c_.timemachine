using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace TimePilot
{
    public sealed class SoundEngine : IDisposable
    {
        private const int SampleRate = 22050;
        private const int BufferCount = 3;
        private const int SamplesPerBuffer = 512;
        private const int WhdrDone = 0x00000001;

        private enum WaveType
        {
            Square,
            Triangle,
            Saw,
            Sine,
            Noise
        }

        private sealed class Voice
        {
            public WaveType Wave;
            public float StartFreq;
            public float EndFreq;
            public float Duration;
            public float Elapsed;
            public float Delay;
            public float Volume;
            public float Phase;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public int dwBufferLength;
            public int dwBytesRecorded;
            public IntPtr dwUser;
            public int dwFlags;
            public int dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(
            out IntPtr hWaveOut,
            int uDeviceID,
            ref WAVEFORMATEX lpFormat,
            IntPtr dwCallback,
            IntPtr dwInstance,
            int dwFlags);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        private readonly object _voiceLock = new object();
        private readonly List<Voice> _voices = new List<Voice>();
        private readonly Random _noiseRand = new Random(1982);

        private IntPtr _hWaveOut = IntPtr.Zero;
        private short[][] _buffers;
        private GCHandle[] _bufferHandles;
        private IntPtr[] _headerPtrs;
        private Thread _audioThread;
        private volatile bool _running;
        private volatile bool _muted;
        private bool _disposed;

        public bool Muted
        {
            get { return _muted; }
            set { _muted = value; }
        }

        public SoundEngine()
        {
            TryInitialize();
        }

        private void TryInitialize()
        {
            try
            {
                WAVEFORMATEX fmt = new WAVEFORMATEX();
                fmt.wFormatTag = 1; // PCM
                fmt.nChannels = 1;
                fmt.nSamplesPerSec = (uint)SampleRate;
                fmt.wBitsPerSample = 16;
                fmt.nBlockAlign = (ushort)(fmt.nChannels * (fmt.wBitsPerSample / 8));
                fmt.nAvgBytesPerSec = fmt.nSamplesPerSec * fmt.nBlockAlign;
                fmt.cbSize = 0;

                int res = waveOutOpen(out _hWaveOut, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                if (res != 0 || _hWaveOut == IntPtr.Zero)
                {
                    _hWaveOut = IntPtr.Zero;
                    return;
                }

                int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
                _buffers = new short[BufferCount][];
                _bufferHandles = new GCHandle[BufferCount];
                _headerPtrs = new IntPtr[BufferCount];

                for (int i = 0; i < BufferCount; i++)
                {
                    _buffers[i] = new short[SamplesPerBuffer];
                    _bufferHandles[i] = GCHandle.Alloc(_buffers[i], GCHandleType.Pinned);
                    _headerPtrs[i] = Marshal.AllocHGlobal(headerSize);

                    WAVEHDR hdr = new WAVEHDR();
                    hdr.lpData = _bufferHandles[i].AddrOfPinnedObject();
                    hdr.dwBufferLength = SamplesPerBuffer * 2;
                    hdr.dwFlags = 0;
                    Marshal.StructureToPtr(hdr, _headerPtrs[i], false);

                    waveOutPrepareHeader(_hWaveOut, _headerPtrs[i], headerSize);
                    waveOutWrite(_hWaveOut, _headerPtrs[i], headerSize);
                }

                _running = true;
                _audioThread = new Thread(AudioLoop);
                _audioThread.IsBackground = true;
                _audioThread.Priority = ThreadPriority.AboveNormal;
                _audioThread.Start();
            }
            catch
            {
                CleanupNative();
            }
        }

        private void AudioLoop()
        {
            int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
            while (_running)
            {
                bool anySubmitted = false;
                for (int i = 0; i < BufferCount; i++)
                {
                    if (!_running) break;
                    WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(_headerPtrs[i], typeof(WAVEHDR));
                    if ((hdr.dwFlags & WhdrDone) != 0)
                    {
                        FillBuffer(_buffers[i]);
                        waveOutWrite(_hWaveOut, _headerPtrs[i], headerSize);
                        anySubmitted = true;
                    }
                }
                if (!anySubmitted)
                {
                    Thread.Sleep(5);
                }
            }
        }

        private void FillBuffer(short[] buffer)
        {
            if (_muted)
            {
                Array.Clear(buffer, 0, buffer.Length);
                lock (_voiceLock)
                {
                    float chunkSec = (float)buffer.Length / SampleRate;
                    for (int i = _voices.Count - 1; i >= 0; i--)
                    {
                        Voice v = _voices[i];
                        if (v.Delay > 0f)
                        {
                            v.Delay -= chunkSec;
                        }
                        else
                        {
                            v.Elapsed += chunkSec;
                            if (v.Elapsed >= v.Duration)
                            {
                                _voices.RemoveAt(i);
                            }
                        }
                    }
                }
                return;
            }

            float dt = 1f / SampleRate;
            lock (_voiceLock)
            {
                for (int s = 0; s < buffer.Length; s++)
                {
                    float mix = 0f;
                    for (int i = _voices.Count - 1; i >= 0; i--)
                    {
                        Voice v = _voices[i];
                        if (v.Delay > 0f)
                        {
                            v.Delay -= dt;
                            continue;
                        }

                        v.Elapsed += dt;
                        if (v.Elapsed >= v.Duration)
                        {
                            _voices.RemoveAt(i);
                            continue;
                        }

                        float t = v.Elapsed / v.Duration;
                        float freq = v.StartFreq + (v.EndFreq - v.StartFreq) * t;
                        float env = 1f - t;
                        if (t < 0.05f) env *= (t / 0.05f);

                        float sample = 0f;
                        if (v.Wave == WaveType.Noise)
                        {
                            sample = (float)(_noiseRand.NextDouble() * 2.0 - 1.0);
                        }
                        else
                        {
                            v.Phase += freq * dt;
                            if (v.Phase >= 1f) v.Phase -= (float)Math.Floor(v.Phase);

                            if (v.Wave == WaveType.Square)
                            {
                                sample = v.Phase < 0.5f ? 1f : -1f;
                            }
                            else if (v.Wave == WaveType.Triangle)
                            {
                                sample = 1f - 4f * Math.Abs(v.Phase - 0.5f);
                            }
                            else if (v.Wave == WaveType.Saw)
                            {
                                sample = 2f * v.Phase - 1f;
                            }
                            else
                            {
                                sample = (float)Math.Sin(v.Phase * Math.PI * 2.0);
                            }
                        }

                        mix += sample * env * v.Volume;
                    }

                    if (mix > 0.92f) mix = 0.92f;
                    else if (mix < -0.92f) mix = -0.92f;
                    buffer[s] = (short)(mix * 28000f);
                }
            }
        }

        private void AddVoice(WaveType wave, float startFreq, float endFreq, float duration, float volume, float delay)
        {
            if (_hWaveOut == IntPtr.Zero || _muted) return;
            lock (_voiceLock)
            {
                if (_voices.Count >= 28)
                {
                    _voices.RemoveAt(0);
                }
                Voice v = new Voice();
                v.Wave = wave;
                v.StartFreq = startFreq;
                v.EndFreq = endFreq;
                v.Duration = duration;
                v.Volume = volume;
                v.Delay = delay;
                _voices.Add(v);
            }
        }

        public void PlayShoot()
        {
            AddVoice(WaveType.Square, 1080f, 320f, 0.075f, 0.14f, 0f);
            AddVoice(WaveType.Triangle, 660f, 200f, 0.055f, 0.08f, 0f);
        }

        public void PlayHit()
        {
            AddVoice(WaveType.Square, 480f, 880f, 0.06f, 0.15f, 0f);
        }

        public void PlayExplosion(bool large)
        {
            if (large)
            {
                AddVoice(WaveType.Noise, 200f, 40f, 0.65f, 0.34f, 0f);
                AddVoice(WaveType.Saw, 170f, 34f, 0.60f, 0.28f, 0f);
                AddVoice(WaveType.Noise, 160f, 30f, 0.55f, 0.24f, 0.14f);
            }
            else
            {
                AddVoice(WaveType.Noise, 300f, 60f, 0.22f, 0.22f, 0f);
                AddVoice(WaveType.Saw, 220f, 55f, 0.18f, 0.16f, 0f);
            }
        }

        public void PlayPlayerDeath()
        {
            AddVoice(WaveType.Noise, 240f, 40f, 0.52f, 0.32f, 0f);
            AddVoice(WaveType.Saw, 440f, 70f, 0.48f, 0.24f, 0f);
            AddVoice(WaveType.Square, 260f, 65f, 0.35f, 0.18f, 0.12f);
        }

        public void PlayParachuteRescue(int comboLevel)
        {
            float baseFreq = 523.25f * (1f + (comboLevel - 1) * 0.09f);
            AddVoice(WaveType.Square, baseFreq, baseFreq, 0.08f, 0.18f, 0.00f);
            AddVoice(WaveType.Square, baseFreq * 1.25f, baseFreq * 1.25f, 0.08f, 0.18f, 0.07f);
            AddVoice(WaveType.Square, baseFreq * 1.50f, baseFreq * 1.50f, 0.12f, 0.20f, 0.14f);
            AddVoice(WaveType.Triangle, baseFreq * 2.0f, baseFreq * 2.0f, 0.18f, 0.18f, 0.22f);
        }

        public void PlayBossWarning()
        {
            for (int i = 0; i < 3; i++)
            {
                float d = i * 0.28f;
                AddVoice(WaveType.Saw, 310f, 620f, 0.14f, 0.18f, d);
                AddVoice(WaveType.Saw, 620f, 310f, 0.12f, 0.16f, d + 0.14f);
            }
        }

        public void PlayTimeWarp()
        {
            AddVoice(WaveType.Sine, 220f, 1320f, 0.75f, 0.20f, 0.00f);
            AddVoice(WaveType.Triangle, 330f, 1760f, 0.75f, 0.16f, 0.18f);
            AddVoice(WaveType.Square, 440f, 2093f, 0.65f, 0.14f, 0.42f);
            AddVoice(WaveType.Sine, 880f, 1760f, 0.55f, 0.16f, 0.85f);
        }

        public void PlayStageStart()
        {
            float[] notes = new float[] { 392.0f, 523.25f, 659.25f, 783.99f, 659.25f, 1046.5f };
            float[] times = new float[] { 0.00f, 0.10f, 0.20f, 0.30f, 0.42f, 0.52f };
            float[] durs  = new float[] { 0.09f, 0.09f, 0.09f, 0.11f, 0.09f, 0.28f };
            for (int i = 0; i < notes.Length; i++)
            {
                AddVoice(WaveType.Square, notes[i], notes[i], durs[i], 0.16f, times[i]);
                AddVoice(WaveType.Triangle, notes[i] * 0.5f, notes[i] * 0.5f, durs[i], 0.12f, times[i]);
            }
        }

        public void PlayExtraLife()
        {
            float[] notes = new float[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1567.98f };
            for (int i = 0; i < notes.Length; i++)
            {
                AddVoice(WaveType.Square, notes[i], notes[i], 0.10f, 0.18f, i * 0.075f);
            }
        }

        public void PlayGameOver()
        {
            float[] notes = new float[] { 493.88f, 466.16f, 440.00f, 392.00f, 329.63f };
            for (int i = 0; i < notes.Length; i++)
            {
                AddVoice(WaveType.Saw, notes[i], notes[i] * 0.96f, 0.24f, 0.18f, i * 0.20f);
            }
        }

        private void CleanupNative()
        {
            _running = false;
            if (_audioThread != null)
            {
                try { _audioThread.Join(250); } catch { }
                _audioThread = null;
            }

            if (_hWaveOut != IntPtr.Zero)
            {
                try { waveOutReset(_hWaveOut); } catch { }
                int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
                if (_headerPtrs != null)
                {
                    for (int i = 0; i < _headerPtrs.Length; i++)
                    {
                        if (_headerPtrs[i] != IntPtr.Zero)
                        {
                            try { waveOutUnprepareHeader(_hWaveOut, _headerPtrs[i], headerSize); } catch { }
                            Marshal.FreeHGlobal(_headerPtrs[i]);
                            _headerPtrs[i] = IntPtr.Zero;
                        }
                    }
                }
                if (_bufferHandles != null)
                {
                    for (int i = 0; i < _bufferHandles.Length; i++)
                    {
                        if (_bufferHandles[i].IsAllocated)
                        {
                            _bufferHandles[i].Free();
                        }
                    }
                }
                try { waveOutClose(_hWaveOut); } catch { }
                _hWaveOut = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CleanupNative();
        }
    }
}
