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

        public ClipInput(AudioClip clip)
        {
            _clip = clip;
        }

        public string DisplayName => _clip != null ? $"Clip ({_clip.name})" : "Clip (none)";
        public bool IsAvailable => _clip != null && _clip.samples > 0;
        public bool IsRunning => _player != null && _player.isPlaying;
        public int SampleRate => _clip != null ? _clip.frequency : 48000;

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
            _player.Play();
        }

        public void Stop()
        {
            if (_player == null) return;
            Object.Destroy(_player.gameObject);
            _player = null;
        }

        public bool ReadLatest(float[] destination)
        {
            if (!IsRunning) return false;
            return _reader.ReadWindow(_clip, _player.timeSamples, destination);
        }
    }
}
