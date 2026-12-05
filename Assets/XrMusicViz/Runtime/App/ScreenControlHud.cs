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
        GUIStyle _button;
        ScreenHudLayout.RectF _panel;
        bool _hasPanel;

        public bool HasPanel => _hasPanel;

        public bool ContainsGuiPoint(float x, float y)
        {
            return _hasPanel && ScreenHudLayout.ContainsPanel(_panel, x, y);
        }

        public Action Draw(string mode, string source, string visual, string palette, string background, bool pinned, bool primary, string feel)
        {
            EnsureStyles();
            Rect safe = Screen.safeArea;
            float safeTop = Screen.height - (safe.y + safe.height);
            float maxWidth = Mathf.Max(320f, safe.width - 24f);
            _panel = ScreenHudLayout.Panel(safe.x + 12f, safeTop + 12f);
            if (_panel.W > maxWidth) _panel.W = maxWidth;

            Color previous = GUI.color;
            GUI.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
            GUI.Box(ToRect(_panel), GUIContent.none);
            GUI.color = previous;

            string title = primary ? "XR Music Viz  ·  on-screen" : "XR Music Viz  ·  mirror";
            GUI.Label(new Rect(_panel.X + 12f, _panel.Y + 4f, _panel.W - 24f, 22f),
                title + "   " + mode, _header);

            string[] values =
            {
                HudCopy.Fit(source, 42),
                HudCopy.Fit(visual, 42),
                HudCopy.Fit(palette, 32),
                HudCopy.Fit(background, 24),
                pinned ? "pinned" : "free",
                "overhead",
                HudCopy.Fit(feel, 48)
            };

            Action fired = Action.None;
            for (int i = 0; i < ScreenHudLayout.RowCount; i++)
            {
                ScreenHudLayout.RectF row = ScreenHudLayout.RowButton(_panel, i);
                float y = row.Y;
                GUI.Label(new Rect(_panel.X + 12f, y, 100f, row.H), ScreenHudLayout.Labels[i], _label);
                ScreenHudLayout.RectF value = ScreenHudLayout.RowValue(_panel, i);
                if (_panel.W < ScreenHudLayout.PanelWidth)
                {
                    value.W = Mathf.Max(40f, row.X - value.X - 8f);
                }

                GUI.Label(ToRect(value), values[i], _value);
                if (GUI.Button(ToRect(row), ScreenHudLayout.Actions[i], _button) && fired == Action.None)
                {
                    fired = ActionFor(i);
                }
            }

            GUI.Label(new Rect(_panel.X + 12f, _panel.Y + _panel.H - 22f, _panel.W - 24f, 18f), HudCopy.DesktopFooter, _label);
            _hasPanel = true;
            return fired;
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

        void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.82f, 0.9f, 1f) }
            };
            _value = new GUIStyle(_label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            _header = new GUIStyle(_label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(1f, 0.86f, 0.45f) }
            };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 13 };
        }
    }
}
