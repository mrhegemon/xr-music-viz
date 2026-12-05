using UnityEngine;
using XrMusicViz.Core;

namespace XrMusicViz.App
{
    /// <summary>
    /// On-screen panel for desktop, windowed players, phones, and visionOS.
    /// Lists source, visual, palette, background, pin, and recenter with a button each.
    /// </summary>
    public sealed class ScreenControlHud
    {
        public enum Action
        {
            None,
            CycleSource,
            CycleVisual,
            CyclePalette,
            CycleBackground,
            TogglePin,
            Recenter,
            CycleFeel
        }

        GUIStyle _label;
        GUIStyle _value;
        GUIStyle _header;
        GUIStyle _row;
        GUIStyle _chevron;
        GUIStyle _footer;
        Texture2D _panelTex;
        Texture2D _rowHoverTex;
        ScreenHudLayout.RectF _panel;
        float _scale = 1f;
        bool _hasPanel;
        bool _collapsed;

        public bool HasPanel => _hasPanel;
        public bool Collapsed => _collapsed;

        /// <summary>Hit test in raw GUI pixels (the panel is drawn under a scale matrix).</summary>
        public bool ContainsGuiPoint(float x, float y)
        {
            return _hasPanel && ScreenHudLayout.ContainsPanel(_panel, x / _scale, y / _scale);
        }

        /// <summary>Bottom of the panel in raw GUI pixels, for anything stacked under it.</summary>
        public float BottomPixels => _hasPanel ? (_panel.Y + _panel.H) * _scale : 0f;

        public Action Draw(string mode, string source, string visual, string palette, string background, bool pinned, bool primary, string feel)
        {
            EnsureStyles();
            _scale = ScreenHudLayout.UiScale(Screen.dpi, Screen.height);
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));

            Rect safe = Screen.safeArea;
            float safeTop = (Screen.height - (safe.y + safe.height)) / _scale;
            float safeX = safe.x / _scale;
            float maxWidth = Mathf.Max(220f, safe.width / _scale - 24f);
            _panel = ScreenHudLayout.Panel(safeX + 12f, safeTop + 12f);
            if (_panel.W > maxWidth) _panel.W = maxWidth;
            if (_collapsed) _panel.H = ScreenHudLayout.HeaderHeight;

            GUI.DrawTexture(ToRect(_panel), _panelTex, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, 10f);

            Rect headerRect = new Rect(_panel.X + ScreenHudLayout.Pad, _panel.Y, _panel.W - 2f * ScreenHudLayout.Pad, ScreenHudLayout.HeaderHeight);
            string title = HudCopy.Fit(mode, 22);
            GUI.Label(headerRect, (primary ? "\u25CF  " : "\u25CB  ") + title, _header);
            if (GUI.Button(new Rect(headerRect.xMax - 28f, _panel.Y + 3f, 28f, ScreenHudLayout.HeaderHeight - 6f), _collapsed ? "+" : "\u2013", _chevron))
            {
                _collapsed = !_collapsed;
            }

            Action fired = Action.None;
            if (!_collapsed)
            {
                string[] values =
                {
                    source, visual, palette, background,
                    pinned ? "Pinned" : "Free", "Overhead", feel
                };

                for (int i = 0; i < ScreenHudLayout.RowCount; i++)
                {
                    Rect row = ToRect(ScreenHudLayout.RowButton(_panel, i));
                    if (GUI.Button(row, GUIContent.none, _row) && fired == Action.None) fired = ActionFor(i);
                    GUI.Label(new Rect(_panel.X + ScreenHudLayout.Pad, row.y, 80f, row.height), ScreenHudLayout.Labels[i], _label);
                    GUI.Label(ToRect(ScreenHudLayout.RowValue(_panel, i)), Ellipsize(values[i], _value, ScreenHudLayout.RowValue(_panel, i).W), _value);
                    GUI.Label(new Rect(row.xMax - 20f, row.y, 16f, row.height), "\u203A", _chevron);
                }

                if (!Application.isMobilePlatform)
                {
                    GUI.Label(new Rect(_panel.X + ScreenHudLayout.Pad, _panel.Y + _panel.H - ScreenHudLayout.FooterHeight - 4f,
                        _panel.W - 2f * ScreenHudLayout.Pad, ScreenHudLayout.FooterHeight), HudCopy.DesktopFooter, _footer);
                }
            }

            GUI.matrix = prevMatrix;
            _hasPanel = true;
            return fired;
        }

        /// <summary>Trim to the rendered width so text never runs past its row.</summary>
        static string Ellipsize(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text)) text = "none";
            if (style.CalcSize(new GUIContent(text)).x <= width) return text;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (style.CalcSize(new GUIContent(text.Substring(0, mid) + "\u2026")).x <= width) lo = mid; else hi = mid - 1;
            }
            return text.Substring(0, lo).TrimEnd() + "\u2026";
        }

        static Action ActionFor(int row)
        {
            switch (row)
            {
                case 0: return Action.CycleSource;
                case 1: return Action.CycleVisual;
                case 2: return Action.CyclePalette;
                case 3: return Action.CycleBackground;
                case 4: return Action.TogglePin;
                case 5: return Action.Recenter;
                default: return Action.CycleFeel;
            }
        }

        static Rect ToRect(ScreenHudLayout.RectF r) => new Rect(r.X, r.Y, r.W, r.H);

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void EnsureStyles()
        {
            if (_label != null) return;
            _panelTex = Solid(new Color(0.02f, 0.03f, 0.05f, 0.62f));
            _rowHoverTex = Solid(new Color(0.55f, 0.85f, 1f, 0.10f));
            Color muted = new Color(0.62f, 0.72f, 0.80f, 0.85f);
            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = muted }
            };
            _value = new GUIStyle(_label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.93f, 0.97f, 1f) }
            };
            _header = new GUIStyle(_label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.72f, 0.95f, 0.92f) }
            };
            _footer = new GUIStyle(_label)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.55f, 0.62f, 0.7f, 0.7f) }
            };
            _chevron = new GUIStyle(_label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = muted, background = null },
                hover = { textColor = Color.white },
                active = { textColor = Color.white }
            };
            _row = new GUIStyle
            {
                normal = { background = null },
                hover = { background = _rowHoverTex },
                active = { background = _rowHoverTex }
            };
        }
    }
}
