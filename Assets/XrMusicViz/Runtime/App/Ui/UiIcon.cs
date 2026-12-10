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
            Shuffle, Auto, EyeOff, Close, Target, System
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

            Vector2 P(float x, float y) => o + new Vector2(x * k, y * k);

            void Polygon(params float[] points)
            {
                p.BeginPath();
                p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.ClosePath();
                p.Fill();
            }

            void Line(params float[] points)
            {
                p.BeginPath();
                p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.Stroke();
            }

            void Disc(float x, float y, float r)
            {
                p.BeginPath();
                p.Arc(P(x, y), r * k, 0f, 360f);
                p.Fill();
            }

            void Ring(float x, float y, float r, float from = 0f, float to = 360f)
            {
                p.BeginPath();
                p.Arc(P(x, y), r * k, from, to);
                p.Stroke();
            }

            switch (_kind)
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
                    p.lineWidth = 6f * k;
                    Line(12, 6.5f, 12, 11.5f);
                    p.lineWidth = 2f * k;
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
                    p.BeginPath();
                    p.MoveTo(P(3, 12));
                    p.BezierCurveTo(P(7, 5), P(17, 5), P(21, 12));
                    p.BezierCurveTo(P(17, 19), P(7, 19), P(3, 12));
                    p.Stroke();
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
            }
        }
    }
}
