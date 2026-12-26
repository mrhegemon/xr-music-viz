using System.Collections.Generic;

namespace XrMusicViz.Core
{
    /// <summary>How the browser groups the visuals. Engine-free so the command-line checks can cover it.</summary>
    public static class VisualCategories
    {
        public const string Spectrum = "Spectrum";
        public const string Waves = "Waves";
        public const string Light = "Light";
        public const string Fractals = "Fractals";
        public const string Creatures = "Creatures";
        public const string Mobiles = "Mobiles";

        public static readonly string[] All = { Spectrum, Waves, Light, Fractals, Creatures, Mobiles };

        static readonly Dictionary<string, string> ByName = new Dictionary<string, string>
        {
            { "Crown Bars", Spectrum }, { "Multi-Ring Spectrum", Spectrum }, { "Pillar Field", Spectrum },
            { "Radial Bars", Spectrum }, { "Spectrogram Canopy", Spectrum }, { "Spectrogram Panel", Spectrum },
            { "Synthwave Canopy", Spectrum }, { "Hard-Cut Burst", Spectrum }, { "Kaleidoscope Fan", Spectrum },

            { "Ripple Terrain", Waves }, { "Dual-Hub Wave Bridge", Waves }, { "Jagged Neon Ribbons", Waves },
            { "Spiral Ribbons", Waves }, { "Tiered Halos", Waves }, { "Circular Wave Halo", Waves },
            { "Sphere Wave Cage", Waves }, { "Wave Curtain", Waves }, { "Aurora Ribbon Bloom", Waves },
            { "Aurora Veil", Waves }, { "Ripple Pool", Waves }, { "Silk Waves", Waves },

            { "Orbital Particle Orb", Light }, { "Pulse Starburst", Light }, { "Bloom Nova", Light },
            { "Stem Band Layers", Light }, { "Feedback Trail Vortex", Light }, { "Particle Cascade Canopy", Light },
            { "Spiral Galaxy", Light }, { "Resonance Orb", Light }, { "Portal Rings", Light },
            { "Mandala", Light }, { "Beat Fireworks", Light },

            { "Filament Meadow", Creatures }, { "Crimson Branch", Creatures }, { "Tendril Quartet", Creatures },
            { "Lumen Trail", Creatures }, { "Wire Terrain", Creatures }, { "Neural Veil", Creatures },
            { "Tónandi Grove", Creatures }, { "Spore Flock", Creatures }, { "Lantern School", Creatures },
            { "Kite Swarm", Creatures }, { "Firefly Drift", Creatures },

            { "Crystal Drops", Mobiles }, { "Helix Lanterns", Mobiles }, { "Pendulum Crown", Mobiles },
            { "Arc Lattice", Mobiles }, { "Lotus Canopy", Mobiles }, { "Comet Halo", Mobiles },
            { "Rain Veil", Mobiles }, { "Gyro Gimbal", Mobiles }, { "Constellation Mobile", Mobiles },
            { "Chroma Flower", Mobiles }, { "Phosphor Chandelier", Mobiles },

            { "Skyline Equalizer", Spectrum }, { "Phosphor Scope", Waves }, { "Laser Hall", Light }, { "Flow Storm", Light }, { "Crystal Garden", Spectrum }, { "Halftone Pulse", Waves }, { "Ink Marble", Waves },
            { "Room Surfaces", Spectrum },
            { "Light EQ", Spectrum },
            { "Rotating Corridor", Waves }, { "Morph Wire", Waves }, { "Flow Warp", Waves },
            { "Electric Star", Light }, { "Cosmic Gate", Light }, { "Tesla Magi", Light }, { "Flashlights", Light },
            { "Aestrethra", Fractals }, { "Mandelbulb", Fractals }, { "Mandelbox", Fractals }, { "Julia Orb", Fractals },
            { "Pulsar Ridge", Waves }, { "Mobius Ridge", Waves },
            { "Vinyl Grooves", Spectrum }, { "Radar Sweep", Spectrum },
            { "Spectral Totem", Mobiles }, { "Wave Ducks", Creatures }
        };

        public static string Of(string name) => name != null && ByName.TryGetValue(name, out string category) ? category : Light;

        public static bool Knows(string name) => name != null && ByName.ContainsKey(name);
    }
}
