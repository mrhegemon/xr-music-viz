using System.Collections.Generic;
using UnityEngine;
using XrMusicViz.Look;

namespace XrMusicViz.App.Ui
{
    /// <summary>Everything a control surface can ask the app to do.</summary>
    public enum UiCommandType
    {
        None,
        NextVisual,
        PreviousVisual,
        SelectVisual,
        RandomVisual,
        ToggleAuto,
        PlayPause,
        NextTrack,
        PreviousTrack,
        SetVolume,
        NextSource,
        SelectSource,
        CyclePalette,
        SelectPalette,
        CycleBackground,
        SelectBackground,
        CycleFeel,
        SelectFeel,
        Recenter,
        TogglePin,
        TogglePlacement,
        OpenTrack
    }

    public readonly struct UiCommand
    {
        public readonly UiCommandType Type;
        public readonly int Index;

        public UiCommand(UiCommandType type, int index = 0)
        {
            Type = type;
            Index = index;
        }

        public bool IsNone => Type == UiCommandType.None;
    }

    public enum UiSourceKind { Track, Microphone, SystemAudio, Synth, Silent }

    public sealed class UiSource
    {
        public string Title;
        public string Detail;
        public UiSourceKind Kind;
    }

    public sealed class UiVisual
    {
        public string Name;
        public string Category;
        public Texture2D Thumbnail;
    }

    /// <summary>
    /// What the control surfaces show. The app owns one instance and updates it in place; meters change
    /// every frame, and <see cref="Revision"/> moves whenever anything else does.
    /// </summary>
    public sealed class UiState
    {
        public readonly List<UiVisual> Visuals = new List<UiVisual>();
        public readonly List<UiSource> Sources = new List<UiSource>();
        public readonly List<string> Backgrounds = new List<string>();
        public Palette[] Palettes = System.Array.Empty<Palette>();

        public int VisualIndex;
        public int SourceIndex;
        public int PaletteIndex;
        public int BackgroundIndex;
        public int FeelIndex = 1;

        public bool Paused;
        public bool CanOpenTrack;

        /// <summary>Track playback volume, 0..1.</summary>
        public float Volume = 0.8f;
        public bool Pinned;
        public bool Overhead;
        public bool AutoCycle;
        public bool HandsActive;
        public XrMode Mode;

        /// <summary>A short message about something in progress or wrong, or empty.</summary>
        public string Notice = string.Empty;

        public float Bass;
        public float Mid;
        public float Treble;
        public float Loudness;
        public float BeatFlash;
        public int Bpm;

        public int Revision;

        public UiVisual Visual => VisualIndex >= 0 && VisualIndex < Visuals.Count ? Visuals[VisualIndex] : null;

        public UiSource Source => SourceIndex >= 0 && SourceIndex < Sources.Count ? Sources[SourceIndex] : null;

        public bool CanPlay => Source != null && (Source.Kind == UiSourceKind.Track || Source.Kind == UiSourceKind.Synth);

        public Palette Palette => Palettes.Length > 0 ? Palettes[Mathf.Clamp(PaletteIndex, 0, Palettes.Length - 1)] : null;

        public string BackgroundName => BackgroundIndex >= 0 && BackgroundIndex < Backgrounds.Count ? Backgrounds[BackgroundIndex] : string.Empty;
    }
}
