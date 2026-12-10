using System.Collections.Generic;

namespace XrMusicViz.Visuals
{
    /// <summary>Framing for the visuals that do not override <see cref="VisualBase.Framing"/>.</summary>
    public static class VisualFramings
    {
        static readonly VisualFraming Default = new VisualFraming(1.5f);

        static readonly Dictionary<string, VisualFraming> ByName = new Dictionary<string, VisualFraming>();

        public static VisualFraming For(string name) => name != null && ByName.TryGetValue(name, out VisualFraming framing) ? framing : Default;
    }
}
