using UnityEngine;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Plays a looped AudioClip and analyses the same samples at the playhead. Use clips with
    /// Load Type = Decompress On Load so sample data is readable. Unity reports "Cannot get data
    /// on compressed samples" when AudioClip.GetData is called on a clip that is still compressed.
    /// </summary>
    public sealed class ClipInput : IAudioInput
    {
        readonly AudioClip _clip;
        readonly ClipWindowReader _reader = new ClipWindowReader();
        AudioSource _player;
        float _volume = 1f;

        public ClipInput(AudioClip clip)
        {
            _clip = clip;
        }

        public string DisplayName => _clip != null ? $"Clip ({_clip.name})" : "Clip (none)";
        public string ClipName => _clip != null ? _clip.name : string.Empty;
        public bool Paused { get; private set; }

        /// <summary>Playback volume, 0..1. The analysis reads the clip itself, so the visuals do not change.</summary>
        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Mathf.Clamp01(value);
                if (_player != null) _player.volume = _volume;
            }
        }
        public bool IsAvailable => _clip != null && _clip.samples > 0;
        public bool IsRunning => _player != null && _player.isPlaying;
        public int SampleRate => _clip != null ? _clip.frequency : 48000;

        public void Pause()
        {
            if (_player == null || Paused) return;
            _player.Pause();
            Paused = true;
        }

        public void Resume()
        {
            if (_player == null || !Paused) return;
            _player.UnPause();
            Paused = false;
        }

        public void Start()
        {
            Stop();
            if (!IsAvailable) return;
            if (_clip.loadState != AudioDataLoadState.Loaded) _clip.LoadAudioData();

            var go = new GameObject($"Audio Source ({_clip.name})");
            _player = go.AddComponent<AudioSource>();
            _player.clip = _clip;
            _player.loop = true;
            _player.spatialBlend = 0f;
            _player.playOnAwake = false;
            _player.volume = _volume;
            _player.Play();
        }

        public void Stop()
        {
            if (_player == null) return;
            Object.Destroy(_player.gameObject);
            _player = null;
            Paused = false;
        }

        public bool ReadLatest(float[] destination)
        {
            if (!IsRunning) return false;
            return _reader.ReadWindow(_clip, _player.timeSamples, destination);
        }
    }
}
