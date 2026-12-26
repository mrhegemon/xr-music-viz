using UnityEngine;
using UnityEngine.UIElements;

namespace XrMusicViz.App.Ui
{
    /// <summary>
    /// Small line icons drawn as vectors, so they stay sharp at any scale and do not depend on a font having
    /// the symbols. Colour follows the element's text colour.
    /// </summary>
    public sealed class UiIcon : VisualElement
    {
        public enum Kind
        {
            Previous, Next, Play, Pause, Back, Forward, Grid, Palette, Note, Mic, Wave, Speaker,
            Shuffle, Auto, EyeOff, Close, Target, System, Check, Folder, Mute, Sliders,
            Lock, Unlock, Privacy, Landscape, Pulse, Pads, Help, Hand, ChevronDown
        }

        Kind _kind;

        public UiIcon(Kind kind)
        {
            _kind = kind;
            pickingMode = PickingMode.Ignore;
            AddToClassList("xr-icon");
            generateVisualContent += Draw;
        }

        public Kind Icon
        {
            get => _kind;
            set
            {
                if (_kind == value) return;
                _kind = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float size = Mathf.Min(box.width, box.height);
            if (size < 2f) return;
            float k = size / 24f;
            Vector2 o = new Vector2(box.x + (box.width - size) * 0.5f, box.y + (box.height - size) * 0.5f);
            Painter2D p = context.painter2D;
            Color color = resolvedStyle.color;
            p.fillColor = color;
            p.strokeColor = color;
            p.lineWidth = 2f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            _drawing.Paint(p, o, k, _kind);
        }

        readonly ScreenDrawing _drawing = new ScreenDrawing();

        sealed class ScreenDrawing : Drawing
        {
            Painter2D p;
            Vector2 o;
            float k;

            public void Paint(Painter2D painter, Vector2 origin, float scale, Kind icon)
            {
                p = painter;
                o = origin;
                k = scale;
                Draw(icon);
                p = null;
            }

            Vector2 P(float x, float y) => o + new Vector2(x * k, y * k);

            protected override void Polygon(params float[] points)
            {
                p.BeginPath();
                p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.ClosePath();
                p.Fill();
            }

            protected override void Line(params float[] points)
            {
                p.BeginPath();
                p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.Stroke();
            }

            protected override void Disc(float x, float y, float r)
            {
                p.BeginPath();
                p.Arc(P(x, y), r * k, 0f, 360f);
                p.Fill();
            }

            protected override void Ring(float x, float y, float r, float from, float to)
            {
                p.BeginPath();
                p.Arc(P(x, y), r * k, from, to);
                p.Stroke();
            }

        }

        // One 24-unit design for UI Toolkit and the mesh-based headset panel.
        internal abstract class Drawing
        {
            protected abstract void Polygon(params float[] points);
            protected abstract void Line(params float[] points);
            protected abstract void Disc(float x, float y, float r);
            protected abstract void Ring(float x, float y, float r, float from = 0f, float to = 360f);

            protected void Draw(Kind kind)
            {
                switch (kind)
                {
                    case Kind.Previous:
                        Polygon(19, 5, 19, 19, 8.5f, 12);
                        Line(5.5f, 5.5f, 5.5f, 18.5f);
                        break;
                    case Kind.Next:
                        Polygon(5, 5, 15.5f, 12, 5, 19);
                        Line(18.5f, 5.5f, 18.5f, 18.5f);
                        break;
                    case Kind.Play:
                        Polygon(7.5f, 4.5f, 19.5f, 12, 7.5f, 19.5f);
                        break;
                    case Kind.Pause:
                        Polygon(7, 5, 10.5f, 5, 10.5f, 19, 7, 19);
                        Polygon(13.5f, 5, 17, 5, 17, 19, 13.5f, 19);
                        break;
                    case Kind.Back:
                        Line(14.5f, 5.5f, 8, 12, 14.5f, 18.5f);
                        break;
                    case Kind.Forward:
                        Line(9.5f, 5.5f, 16, 12, 9.5f, 18.5f);
                        break;
                    case Kind.Grid:
                        Polygon(4, 4, 10.5f, 4, 10.5f, 10.5f, 4, 10.5f);
                        Polygon(13.5f, 4, 20, 4, 20, 10.5f, 13.5f, 10.5f);
                        Polygon(4, 13.5f, 10.5f, 13.5f, 10.5f, 20, 4, 20);
                        Polygon(13.5f, 13.5f, 20, 13.5f, 20, 20, 13.5f, 20);
                        break;
                    case Kind.Palette:
                        Ring(12, 12, 8.5f);
                        Disc(9, 9, 1.7f);
                        Disc(15, 9.5f, 1.7f);
                        Disc(10, 15, 1.7f);
                        break;
                    case Kind.Note:
                        Disc(7.5f, 17.5f, 3);
                        Disc(16.5f, 15.5f, 3);
                        Line(10, 17.5f, 10, 6.5f, 19, 4.5f, 19, 15.5f);
                        break;
                    case Kind.Mic:
                        Line(9, 6, 9, 12, 10, 14, 14, 14, 15, 12, 15, 6, 14, 4, 10, 4, 9, 6);
                        Ring(12, 11.5f, 6.5f, 20f, 160f);
                        Line(12, 18, 12, 21);
                        break;
                    case Kind.Wave:
                        Line(3, 12, 6, 12, 8.5f, 6, 12, 18, 15, 8, 17, 14, 18.5f, 12, 21, 12);
                        break;
                    case Kind.System:
                        Line(4, 5, 20, 5, 20, 16, 4, 16, 4, 5);
                        Line(9, 20, 15, 20);
                        Line(12, 16, 12, 20);
                        break;
                    case Kind.Speaker:
                        Polygon(4, 9, 8, 9, 13, 5, 13, 19, 8, 15, 4, 15);
                        Ring(13, 12, 4, -50f, 50f);
                        Ring(13, 12, 7.5f, -50f, 50f);
                        break;
                    case Kind.Shuffle:
                        Line(4, 7, 8, 7, 15, 17, 20, 17);
                        Line(4, 17, 8, 17, 15, 7, 20, 7);
                        Line(17.5f, 4.5f, 20, 7, 17.5f, 9.5f);
                        Line(17.5f, 14.5f, 20, 17, 17.5f, 19.5f);
                        break;
                    case Kind.Auto:
                        Ring(12, 12, 7.5f, -60f, 240f);
                        Polygon(13.5f, 2, 18.5f, 5.5f, 13.5f, 9);
                        break;
                    case Kind.EyeOff:
                        Line(2, 12, 6, 8, 10, 6, 14, 6, 18, 8, 22, 12, 18, 16, 14, 18, 10, 18, 6, 16, 2, 12);
                        Ring(12, 12, 2.5f);
                        Line(5, 19, 19, 5);
                        break;
                    case Kind.Close:
                        Line(6, 6, 18, 18);
                        Line(18, 6, 6, 18);
                        break;
                    case Kind.Target:
                        Ring(12, 12, 6.5f);
                        Disc(12, 12, 2);
                        Line(12, 2.5f, 12, 5.5f);
                        Line(12, 18.5f, 12, 21.5f);
                        Line(2.5f, 12, 5.5f, 12);
                        Line(18.5f, 12, 21.5f, 12);
                        break;
                    case Kind.Check:
                        Line(4, 12, 10, 18, 20, 6);
                        break;
                    case Kind.Folder:
                        Line(3, 19, 3, 5, 9, 5, 12, 8, 21, 8, 21, 19, 3, 19);
                        Line(4, 11, 20, 11);
                        break;
                    case Kind.Mute:
                        Polygon(3, 9, 7, 9, 12, 5, 12, 19, 7, 15, 3, 15);
                        Line(16, 10, 21, 15);
                        Line(16, 15, 21, 10);
                        break;
                    case Kind.Sliders:
                        Line(3, 7, 7, 7);
                        Ring(10, 7, 3);
                        Line(13, 7, 21, 7);
                        Line(3, 17, 11, 17);
                        Ring(14, 17, 3);
                        Line(17, 17, 21, 17);
                        break;
                    case Kind.Lock:
                    case Kind.Unlock:
                        Line(5, 10, 19, 10, 19, 21, 5, 21, 5, 10);
                        Line(8, 10, 8, 7);
                        Ring(12, 7, 4, 180, 360);
                        if (kind == Kind.Lock) Line(16, 7, 16, 10);
                        Line(12, 15, 12, 17);
                        break;
                    case Kind.Privacy:
                        Line(12, 2, 20, 5, 20, 12, 18, 17, 12, 22, 6, 17, 4, 12, 4, 5, 12, 2);
                        Line(8, 12, 11, 15, 16, 9);
                        break;
                    case Kind.Landscape:
                        Line(3, 4, 21, 4, 21, 20, 3, 20, 3, 4);
                        Disc(8, 9, 2);
                        Line(4, 18, 9, 13, 12, 16, 17, 10, 21, 14);
                        break;
                    case Kind.Pulse:
                        Line(3, 10, 3, 14);
                        Line(7.5f, 6, 7.5f, 18);
                        Line(12, 3, 12, 21);
                        Line(16.5f, 8, 16.5f, 16);
                        Line(21, 10, 21, 14);
                        break;
                    case Kind.Pads:
                        for (int x = 7; x <= 17; x += 10)
                            for (int y = 7; y <= 17; y += 10) Ring(x, y, 3.5f);
                        break;
                    case Kind.Help:
                        Ring(12, 12, 9.5f);
                        Ring(12, 10, 3, 180, 370);
                        Line(15, 10, 14, 12, 12, 13, 12, 14);
                        Disc(12, 17, 1.2f);
                        break;
                    case Kind.Hand:
                        Line(8, 12, 8, 5, 11, 5, 11, 11, 11, 3, 14, 3, 14, 11, 14, 5, 17, 5, 17, 12, 17, 8, 20, 8, 20, 16, 17, 21, 10, 21, 3, 13, 5, 11, 8, 14);
                        break;
                    case Kind.ChevronDown:
                        Line(6, 9, 12, 15, 18, 9);
                        break;
                }
            }
        }
    }
}
