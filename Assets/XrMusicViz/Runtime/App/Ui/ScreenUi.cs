using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.App.Ui
{
    /// <summary>
    /// On-screen controls for desktop, phones, tablets and windowed headsets: a dock with the current scene,
    /// transport and meters, a scene browser, source and look sheets, and a short message on changes.
    /// The dock fades away while nothing is touched.
    /// </summary>
    public sealed class ScreenUi
    {
        const float HideAfterSeconds = 6f;
        const float ToastSeconds = 2.4f;
        const float HintSeconds = 12f;
        const string GooglePrivacyPolicyUrl = "https://policies.google.com/privacy";
        const string ArCoreDataUrl = "https://developers.google.com/ar/develop/play-safety-label";

        readonly UiState _state;
        readonly Action<UiCommand> _send;
        readonly bool _handheld;
        readonly bool _augmented;
        readonly bool _usesArCore;
        readonly GameObject _host;
        readonly PanelSettings _settings;

        VisualElement _root;
        VisualElement _bottom;
        VisualElement _dock;
        VisualElement _sourceSheet;
        VisualElement _lookSheet;
        VisualElement _scrim;
        ScrollView _browserScroll;
        VisualElement _toast;
        VisualElement _chipThumb;
        Label _chipName;
        Label _chipSub;
        Label _nowTitle;
        Label _nowSub;
        Label _toastTitle;
        Label _toastSub;
        Label _notice;
        Label _hint;
        Button _autoButton;
        Button _playButton;
        Button _previousTrack;
        Button _nextTrack;
        Button _sourceButton;
        Button _lookButton;
        Button _showButton;
        UiIcon _playIcon;
        UiIcon _sourceIcon;
        Label _sourceLabel;
        Slider _volume;
        readonly VisualElement[] _meters = new VisualElement[3];
        readonly List<Button> _tiles = new List<Button>();
        readonly List<Button> _categoryButtons = new List<Button>();
        VisualElement _browserCard;
        VisualElement _browserHeader;
        VisualElement _categoryRow;
        bool _narrow;

        string _category;
        float _idle;
        float _fade = 1f;
        float _toastTime = -1f;
        float _hintTime;
        int _revision = -1;
        int _shownVisual = -1;
        int _bpm = -1;
        int _screenWidth;
        int _screenHeight;
        Rect _safeArea;
        bool _userHidden;
        bool _active = true;

        public ScreenUi(Transform parent, UiState state, Action<UiCommand> send, bool handheld, bool showHint,
            bool augmented = false, bool usesArCore = false)
        {
            _state = state;
            _send = send;
            _handheld = handheld;
            _augmented = augmented;
            _usesArCore = usesArCore;
            _hintTime = showHint ? HintSeconds : 0f;

            _settings = ScriptableObject.CreateInstance<PanelSettings>();
            _settings.name = "Screen UI Panel";
            _settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("XrUiTheme");
            _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _settings.sortingOrder = 100;

            _host = new GameObject("Screen UI");
            _host.transform.SetParent(parent, false);
            _host.SetActive(false);
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _host.SetActive(true);

            VisualElement container = document.rootVisualElement;
            container.pickingMode = PickingMode.Ignore;
            StyleSheet sheet = Resources.Load<StyleSheet>("XrUi");
            if (sheet != null) container.styleSheets.Add(sheet);
            Build(container);
            Layout();
        }

        /// <summary>False while a headset is showing its own panel, or during captures.</summary>
        public bool Active
        {
            get => _active;
            set
            {
                if (_active == value) return;
                _active = value;
                if (_root != null) _root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (!value) CloseSheets();
            }
        }

        public bool BrowserOpen => _scrim != null && _scrim.style.display == DisplayStyle.Flex;

        public bool SheetOpen => BrowserOpen || IsShown(_sourceSheet) || IsShown(_lookSheet);

        /// <summary>True while the dock is on screen.</summary>
        public bool DockVisible => _active && !_userHidden && _fade > 0.5f;

        /// <summary>Call on pointer movement, touches and key presses to keep the dock up.</summary>
        public void NoteActivity() => _idle = 0f;

        public void ToggleHidden()
        {
            // A dock that only faded for lack of input comes back; a visible one is put away.
            _userHidden = !_userHidden && _fade > 0.5f;
            if (_userHidden) CloseSheets();
            _idle = 0f;
        }

        public void ToggleBrowser()
        {
            if (BrowserOpen) CloseSheets();
            else OpenBrowser();
        }

        /// <summary>Opens the audio source list.</summary>
        public void OpenSources()
        {
            if (!IsShown(_sourceSheet)) OpenSheet(_sourceSheet, _sourceButton, FillSources);
        }

        /// <summary>Opens palette, backdrop and feel.</summary>
        public void OpenLook()
        {
            if (!IsShown(_lookSheet)) OpenSheet(_lookSheet, _lookButton, FillLook);
        }

        /// <summary>Closes the browser or an open sheet. Returns false if nothing was open.</summary>
        public bool CloseSheets()
        {
            bool any = SheetOpen;
            Show(_scrim, false);
            Show(_sourceSheet, false);
            Show(_lookSheet, false);
            Select(_sourceButton, false);
            Select(_lookButton, false);
            return any;
        }

        /// <summary>True when a screen position (origin bottom-left, as the input system reports it) is over a control.</summary>
        public bool IsPointerOverUi(Vector2 screenPosition)
        {
            if (!_active || _root == null || _root.panel == null) return false;
            Vector2 point = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            return _root.panel.Pick(point) != null;
        }

        /// <summary>Name or style class of the control under a screen position, or empty. Used in self-test messages.</summary>
        public string PickedAt(Vector2 screenPosition)
        {
            if (_root == null || _root.panel == null) return string.Empty;
            Vector2 point = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            VisualElement picked = _root.panel.Pick(point);
            if (picked == null) return string.Empty;
            if (!string.IsNullOrEmpty(picked.name)) return picked.name;
            foreach (string c in picked.GetClasses()) return picked.GetType().Name + "." + c;
            return picked.GetType().Name;
        }

        /// <summary>The dock in top-left screen pixels, for screenshot crops.</summary>
        public bool TryDockRect(out Rect pixels)
        {
            pixels = default;
            if (!DockVisible || _dock == null || _dock.panel == null) return false;
            Rect r = _dock.worldBound;
            if (float.IsNaN(r.width) || r.width < 8f) return false;
            float k = _settings.scale;
            pixels = new Rect(r.x * k, r.y * k, r.width * k, r.height * k);
            return true;
        }

        /// <summary>Centre of a named control, in screen pixels as the input system reports them.</summary>
        public bool TryScreenPoint(string name, out Vector2 point)
        {
            point = default;
            VisualElement element = _root?.Q(name);
            if (element == null || element.panel == null || element.resolvedStyle.display == DisplayStyle.None) return false;
            Rect r = element.worldBound;
            if (float.IsNaN(r.width) || r.width < 4f || r.height < 4f) return false;
            point = new Vector2(r.center.x * _settings.scale, Screen.height - r.center.y * _settings.scale);
            return true;
        }

        public void Dispose()
        {
            if (_host != null) UnityEngine.Object.Destroy(_host);
            if (_settings != null) UnityEngine.Object.Destroy(_settings);
        }

        public void Tick(float dt)
        {
            if (!_active || _root == null) return;
            if (Screen.width != _screenWidth || Screen.height != _screenHeight || Screen.safeArea != _safeArea) Layout();
            if (_revision != _state.Revision) Refresh();

            // Meters move every frame; text only when it changes.
            SetMeter(0, _state.Bass);
            SetMeter(1, _state.Mid);
            SetMeter(2, _state.Treble);
            if (_state.Bpm != _bpm) RefreshNowPlaying();

            _idle += dt;
            // The first-run hint stays up for its full time.
            bool wanted = !_userHidden && (SheetOpen || _hintTime > 0f || _idle < HideAfterSeconds);
            _fade = Mathf.MoveTowards(_fade, wanted ? 1f : 0f, dt * (wanted ? 8f : 2.5f));
            _bottom.style.opacity = _fade;
            _bottom.style.visibility = _fade > 0.02f ? Visibility.Visible : Visibility.Hidden;
            Show(_showButton, _userHidden && _idle < 3f);

            if (_toastTime >= 0f)
            {
                _toastTime += dt;
                float alpha = Mathf.Clamp01(Mathf.Min(_toastTime * 6f, (ToastSeconds - _toastTime) * 3f));
                _toast.style.opacity = alpha;
                if (_toastTime >= ToastSeconds)
                {
                    _toastTime = -1f;
                    Show(_toast, false);
                }
            }

            if (_hintTime > 0f)
            {
                _hintTime -= dt;
                if (_hintTime <= 0f) Show(_hint, false);
            }
        }

        // ---------------------------------------------------------------- building

        void Build(VisualElement container)
        {
            _root = Box("xr-root", false);
            if (_handheld) _root.AddToClassList("xr-touch");
            container.Add(_root);

            VisualElement top = Box("xr-top", false);
            _root.Add(top);
            _toast = Box("xr-card", false);
            _toast.AddToClassList("xr-toast");
            _toastTitle = Text(_toast, "xr-toast-title");
            _toastSub = Text(_toast, "xr-sub");
            top.Add(_toast);
            Show(_toast, false);
            _notice = Text(top, "xr-card");
            _notice.AddToClassList("xr-notice");
            Show(_notice, false);

            _bottom = Box("xr-bottom", false);
            _root.Add(_bottom);
            _hint = Text(_bottom, "xr-card");
            _hint.AddToClassList("xr-hint");
            _hint.text = (_augmented ? HudCopy.ArHint : _handheld ? HudCopy.TouchHint : HudCopy.DesktopHint) + "\n" + HudCopy.FlashNotice;
            Show(_hint, _hintTime > 0f);

            _sourceSheet = Sheet();
            _lookSheet = Sheet();
            _bottom.Add(_sourceSheet);
            _bottom.Add(_lookSheet);

            _dock = Box("xr-card", true);
            _dock.AddToClassList("xr-dock");
            _bottom.Add(_dock);
            BuildSceneGroup(Group(_dock));
            BuildTransportGroup(Group(_dock));
            BuildMoreGroup(Group(_dock));

            _showButton = IconButton(UiIcon.Kind.Grid, () => { _userHidden = false; _idle = 0f; }, "xr-show");
            var showText = new Label("Controls") { pickingMode = PickingMode.Ignore };
            _showButton.AddToClassList("xr-labelled");
            _showButton.name = "show";
            _showButton.Add(showText);
            _root.Add(_showButton);
            Show(_showButton, false);

            BuildBrowser();
        }

        void BuildSceneGroup(VisualElement group)
        {
            var chip = Plain(ToggleBrowser, "xr-chip");
            chip.name = "chip";
            _chipThumb = Box("xr-chip-thumb", false);
            chip.Add(_chipThumb);
            VisualElement text = Box("xr-chip-text", false);
            _chipName = Text(text, "xr-title");
            _chipName.AddToClassList("xr-clip");
            _chipSub = Text(text, "xr-sub");
            _chipSub.AddToClassList("xr-clip");
            chip.Add(text);
            group.Add(chip);
            Button previous = IconButton(UiIcon.Kind.Back, () => Send(UiCommandType.PreviousVisual));
            previous.name = "previous";
            group.Add(previous);
            Button next = IconButton(UiIcon.Kind.Forward, () => Send(UiCommandType.NextVisual));
            next.name = "next";
            group.Add(next);
            _autoButton = IconButton(UiIcon.Kind.Auto, () => Send(UiCommandType.ToggleAuto));
            group.Add(_autoButton);
        }

        void BuildTransportGroup(VisualElement group)
        {
            _previousTrack = IconButton(UiIcon.Kind.Previous, () => Send(UiCommandType.PreviousTrack));
            _playButton = IconButton(UiIcon.Kind.Pause, () => Send(UiCommandType.PlayPause), "xr-primary");
            _playButton.name = "play";
            _playIcon = _playButton.Q<UiIcon>();
            _nextTrack = IconButton(UiIcon.Kind.Next, () => Send(UiCommandType.NextTrack));
            group.Add(_previousTrack);
            group.Add(_playButton);
            group.Add(_nextTrack);

            VisualElement now = Box("xr-row", false);
            now.AddToClassList("xr-now");
            VisualElement text = Box("xr-chip-text", false);
            _nowTitle = Text(text, "xr-title");
            _nowTitle.AddToClassList("xr-clip");
            _nowSub = Text(text, "xr-sub");
            _nowSub.AddToClassList("xr-clip");
            now.Add(text);
            VisualElement meters = Box("xr-meters", false);
            for (int i = 0; i < _meters.Length; i++)
            {
                _meters[i] = Box("xr-meter", false);
                meters.Add(_meters[i]);
            }

            now.Add(meters);
            group.Add(now);

            if (_handheld) return;   // phones have volume buttons
            _volume = new Slider(0f, 1f) { value = _state.Volume, focusable = false };
            _volume.AddToClassList("xr-volume");
            _volume.RegisterValueChangedCallback(e => Send(UiCommandType.SetVolume, Mathf.RoundToInt(e.newValue * 100f)));
            group.Add(_volume);
        }

        void BuildMoreGroup(VisualElement group)
        {
            _sourceButton = IconButton(UiIcon.Kind.Note, () => OpenSheet(_sourceSheet, _sourceButton, FillSources), "xr-labelled");
            _sourceButton.name = "source";
            _sourceIcon = _sourceButton.Q<UiIcon>();
            _sourceLabel = new Label { pickingMode = PickingMode.Ignore };
            _sourceButton.Add(_sourceLabel);
            group.Add(_sourceButton);

            _lookButton = IconButton(UiIcon.Kind.Palette, () => OpenSheet(_lookSheet, _lookButton, FillLook), "xr-labelled");
            _lookButton.name = "look";
            _lookButton.Add(new Label("Look") { pickingMode = PickingMode.Ignore });
            group.Add(_lookButton);

            Button hide = IconButton(UiIcon.Kind.EyeOff, () =>
            {
                _userHidden = true;
                CloseSheets();
            });
            hide.name = "hide";
            group.Add(hide);
        }

        void BuildBrowser()
        {
            _scrim = Box("xr-scrim", true);
            _root.Add(_scrim);
            _scrim.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == _scrim) CloseSheets();
            });

            VisualElement browser = Box("xr-card", true);
            browser.AddToClassList("xr-browser");
            _scrim.Add(browser);
            _browserCard = browser;

            // Title, shuffle and close on the first line. Category chips sit on their own row so Fractals
            // and Mobiles stay visible instead of clipping off the header.
            VisualElement header = Box("xr-row", false);
            _browserHeader = header;
            Text(header, "xr-browser-title").text = "Scenes";
            VisualElement spacer = Box("xr-row", false);
            spacer.style.flexGrow = 1f;
            header.Add(spacer);
            header.Add(IconButton(UiIcon.Kind.Shuffle, () => Send(UiCommandType.RandomVisual)));
            header.Add(IconButton(UiIcon.Kind.Close, () => CloseSheets()));
            browser.Add(header);
            _categoryRow = Box("xr-cats", false);
            AddCategory(_categoryRow, null, "All");
            foreach (string category in VisualCategories.All) AddCategory(_categoryRow, category, category);
            browser.Add(_categoryRow);

            _browserScroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _browserScroll.style.flexGrow = 1f;
            VisualElement grid = _browserScroll.contentContainer;
            grid.AddToClassList("xr-grid");
            browser.Add(_browserScroll);
            Show(_scrim, false);
        }

        void AddCategory(VisualElement header, string category, string label)
        {
            Button button = Plain(() =>
            {
                _category = category;
                FilterTiles();
            }, "xr-segment");
            button.text = label;
            button.userData = category;
            _categoryButtons.Add(button);
            header.Add(button);
        }

        public void OpenBrowser()
        {
            CloseSheets();
            DismissHint();
            if (_tiles.Count != _state.Visuals.Count) BuildTiles();
            Show(_scrim, true);
            FilterTiles();
            MarkTiles();
            int current = _state.VisualIndex;
            if (current >= 0 && current < _tiles.Count)
            {
                Button tile = _tiles[current];
                // Layout has to happen before the list can scroll to the current scene.
                _browserScroll.schedule.Execute(() =>
                {
                    if (BrowserOpen && tile.resolvedStyle.display == DisplayStyle.Flex) _browserScroll.ScrollTo(tile);
                }).StartingIn(60);
            }
        }

        void BuildTiles()
        {
            _browserScroll.contentContainer.Clear();
            _tiles.Clear();
            for (int i = 0; i < _state.Visuals.Count; i++)
            {
                int index = i;
                UiVisual visual = _state.Visuals[i];
                Button tile = Plain(() =>
                {
                    Send(UiCommandType.SelectVisual, index);
                    CloseSheets();
                }, "xr-tile");
                tile.name = "tile-" + index;
                VisualElement art = Box("xr-tile-art", false);
                if (visual.Thumbnail != null) art.style.backgroundImage = new StyleBackground(visual.Thumbnail);
                tile.Add(art);
                Label name = Text(tile, "xr-tile-name");
                name.AddToClassList("xr-clip");
                name.text = visual.Name;
                _tiles.Add(tile);
                _browserScroll.Add(tile);
            }
        }

        void FilterTiles()
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                Show(_tiles[i], _category == null || _state.Visuals[i].Category == _category);
            }

            foreach (Button button in _categoryButtons) Select(button, (string)button.userData == _category);
        }

        void MarkTiles()
        {
            for (int i = 0; i < _tiles.Count; i++) Select(_tiles[i], i == _state.VisualIndex);
        }

        /// <summary>The first-run hint has done its job once a list is open; it would sit on top of the list.</summary>
        void DismissHint()
        {
            if (_hintTime <= 0f) return;
            _hintTime = 0f;
            Show(_hint, false);
        }

        void OpenSheet(VisualElement sheet, Button owner, Action<VisualElement> fill)
        {
            bool open = !IsShown(sheet);
            CloseSheets();
            if (!open) return;
            DismissHint();
            sheet.Clear();
            fill(sheet);
            Show(sheet, true);
            Select(owner, true);
        }

        void FillSources(VisualElement sheet)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            sheet.Add(scroll);
            if (_state.CanOpenTrack)
            {
                Button open = Plain(() =>
                {
                    Send(UiCommandType.OpenTrack);
                    CloseSheets();
                }, "xr-listrow");
                open.Add(new UiIcon(UiIcon.Kind.Note));
                VisualElement openText = Box("xr-listrow-text", false);
                Text(openText, "xr-title").text = "Open a file";
                Text(openText, "xr-sub").text = "Play your own mp3, wav or ogg";
                open.Add(openText);
                scroll.Add(open);
            }
            UiSourceKind? group = null;
            for (int i = 0; i < _state.Sources.Count; i++)
            {
                int index = i;
                UiSource source = _state.Sources[i];
                bool live = source.Kind != UiSourceKind.Track;
                if (group == null || (group == UiSourceKind.Track) != !live)
                {
                    Text(scroll.contentContainer, "xr-heading").text = live ? "SOURCES" : "TRACKS";
                    group = source.Kind;
                }

                Button row = Plain(() =>
                {
                    Send(UiCommandType.SelectSource, index);
                    CloseSheets();
                }, "xr-listrow");
                row.Add(new UiIcon(IconFor(source.Kind)));
                VisualElement text = Box("xr-listrow-text", false);
                Text(text, "xr-title").text = source.Title;
                if (!string.IsNullOrEmpty(source.Detail)) Text(text, "xr-sub").text = source.Detail;
                row.Add(text);
                row.name = "input-" + source.Kind;
                row.userData = "source:" + index;
                Select(row, i == _state.SourceIndex);
                scroll.Add(row);
            }
        }

        void FillLook(VisualElement sheet)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            sheet.Add(scroll);
            VisualElement body = scroll.contentContainer;
            if (_usesArCore)
            {
                Text(body, "xr-heading").text = "AR PRIVACY";
                Label notice = Text(body, "xr-sub");
                notice.text = "Android AR uses Google Play Services for AR (ARCore), which is provided by Google. "
                    + "Google processes usage data, identifiers, and diagnostics under its privacy policy.";
                notice.style.whiteSpace = WhiteSpace.Normal;
                VisualElement privacyLinks = Wrap(body);
                Button googlePrivacy = Plain(() => Application.OpenURL(GooglePrivacyPolicyUrl), "xr-segment");
                googlePrivacy.text = "Google Privacy Policy";
                privacyLinks.Add(googlePrivacy);
                Button arCoreData = Plain(() => Application.OpenURL(ArCoreDataUrl), "xr-segment");
                arCoreData.text = "ARCore data use";
                privacyLinks.Add(arCoreData);
            }
            Text(body, "xr-heading").text = "PALETTE";
            VisualElement swatches = Wrap(body);
            for (int i = 0; i < _state.Palettes.Length; i++)
            {
                int index = i;
                Palette palette = _state.Palettes[i];
                Button swatch = Plain(() => Send(UiCommandType.SelectPalette, index), "xr-swatch");
                VisualElement bar = Box("xr-swatch-bar", false);
                for (int c = 0; c < 8; c++)
                {
                    var cell = Box("xr-row", false);
                    cell.style.flexGrow = 1f;
                    cell.style.backgroundColor = palette.Sample(c / 7f);
                    bar.Add(cell);
                }

                swatch.Add(bar);
                Text(swatch, "xr-sub").text = palette.Name;
                swatch.userData = "palette:" + index;
                swatch.name = "palette-" + index;
                Select(swatch, i == _state.PaletteIndex);
                swatches.Add(swatch);
            }

            Text(body, "xr-heading").text = "BACKDROP";
            Segments(body, "background:", _state.Backgrounds, _state.BackgroundIndex, UiCommandType.SelectBackground);
            Text(body, "xr-heading").text = "FEEL";
            Segments(body, "feel:", MusicReadout.FeelNames, _state.FeelIndex, UiCommandType.SelectFeel);

            VisualElement actions = Wrap(body);
            actions.style.marginTop = 8f;
            Button recentre = IconButton(UiIcon.Kind.Target, () => Send(UiCommandType.Recenter), "xr-labelled");
            recentre.Add(new Label("Recentre view") { pickingMode = PickingMode.Ignore });
            actions.Add(recentre);
            Button shuffle = IconButton(UiIcon.Kind.Shuffle, () => Send(UiCommandType.RandomVisual), "xr-labelled");
            shuffle.Add(new Label("Surprise me") { pickingMode = PickingMode.Ignore });
            actions.Add(shuffle);
            Button privacy = Plain(() => Application.OpenURL(StoreIdentifiers.PrivacyPolicyUrl), "xr-segment");
            privacy.text = "Privacy Policy";
            actions.Add(privacy);
        }

        void Segments(VisualElement sheet, string key, IReadOnlyList<string> names, int selected, UiCommandType command)
        {
            VisualElement row = Wrap(sheet);
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                Button segment = Plain(() => Send(command, index), "xr-segment");
                segment.text = names[i];
                segment.userData = key + index;
                Select(segment, i == selected);
                row.Add(segment);
            }
        }

        // ---------------------------------------------------------------- refreshing

        void Refresh()
        {
            _revision = _state.Revision;
            UiVisual visual = _state.Visual;
            if (visual != null)
            {
                _chipName.text = visual.Name;
                _chipSub.text = $"{visual.Category}  ·  {_state.VisualIndex + 1} of {_state.Visuals.Count}";
                _chipThumb.style.backgroundImage = visual.Thumbnail != null
                    ? new StyleBackground(visual.Thumbnail)
                    : new StyleBackground(StyleKeyword.None);
            }

            if (_shownVisual >= 0 && _shownVisual != _state.VisualIndex && visual != null)
            {
                _toastTitle.text = visual.Name;
                _toastSub.text = visual.Category;
                _toast.style.opacity = 0f;
                Show(_toast, true);
                _toastTime = 0f;
            }

            _shownVisual = _state.VisualIndex;

            Select(_autoButton, _state.AutoCycle);
            _playIcon.Icon = _state.Paused ? UiIcon.Kind.Play : UiIcon.Kind.Pause;
            Enable(_playButton, _state.CanPlay);
            bool anyTrack = _state.Sources.Exists(s => s.Kind == UiSourceKind.Track);
            Enable(_previousTrack, anyTrack);
            Enable(_nextTrack, anyTrack);
            if (_volume != null)
            {
                _volume.SetValueWithoutNotify(_state.Volume);
                _volume.style.display = _state.CanPlay ? DisplayStyle.Flex : DisplayStyle.None;
            }

            UiSource source = _state.Source;
            if (source != null)
            {
                _sourceIcon.Icon = IconFor(source.Kind);
                _sourceLabel.text = source.Kind switch
                {
                    UiSourceKind.Microphone => "Mic",
                    UiSourceKind.SystemAudio => "System",
                    UiSourceKind.Synth => "Synth",
                    UiSourceKind.Silent => "Silent",
                    _ => "Music"
                };
            }

            RefreshNowPlaying();

            Show(_notice, !string.IsNullOrEmpty(_state.Notice));
            _notice.text = _state.Notice;

            if (BrowserOpen) MarkTiles();
            if (IsShown(_sourceSheet))
            {
                _sourceSheet.Query<Button>().ForEach(b =>
                {
                    if (b.userData is string key && key.StartsWith("source:", StringComparison.Ordinal))
                        Select(b, key == "source:" + _state.SourceIndex);
                });
            }

            if (IsShown(_lookSheet))
            {
                _lookSheet.Query<Button>().ForEach(b =>
                {
                    if (b.userData is not string key) return;
                    if (key.StartsWith("palette:", StringComparison.Ordinal)) Select(b, key == "palette:" + _state.PaletteIndex);
                    else if (key.StartsWith("background:", StringComparison.Ordinal)) Select(b, key == "background:" + _state.BackgroundIndex);
                    else if (key.StartsWith("feel:", StringComparison.Ordinal)) Select(b, key == "feel:" + _state.FeelIndex);
                });
            }
        }

        void RefreshNowPlaying()
        {
            _bpm = _state.Bpm;
            UiSource source = _state.Source;
            if (source == null) return;
            _nowTitle.text = source.Title;
            string detail = _state.Paused ? "Paused" : source.Detail;
            if (!_state.Paused && _bpm > 0) detail = string.IsNullOrEmpty(detail) ? _bpm + " bpm" : detail + "  ·  " + _bpm + " bpm";
            _nowSub.text = detail;
        }

        void SetMeter(int index, float level)
        {
            _meters[index].style.height = 3f + 21f * Mathf.Clamp01(level);
        }

        void Layout()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _safeArea = Screen.safeArea;
            float scale = ScreenUiScale.For(Screen.dpi, _handheld, Screen.width, Screen.height);
            _settings.scale = scale;
            _root.style.left = _safeArea.xMin / scale;
            _root.style.right = (Screen.width - _safeArea.xMax) / scale;
            _root.style.bottom = _safeArea.yMin / scale;
            _root.style.top = (Screen.height - _safeArea.yMax) / scale;

            // The same stylesheet serves a 1600-point window and a 390-point phone: classes carry the difference.
            _root.EnableInClassList("xr-short", _safeArea.height / scale < 480f);
            ArrangeHeader(_safeArea.width / scale < 520f);
        }

        void ArrangeHeader(bool narrow)
        {
            _root.EnableInClassList("xr-narrow", narrow);
            _narrow = narrow;
        }

        // ---------------------------------------------------------------- helpers

        void Send(UiCommandType type, int index = 0)
        {
            _idle = 0f;
            if (_hintTime > 0f && type != UiCommandType.SetVolume)
            {
                _hintTime = 0f;
                Show(_hint, false);
            }

            _send(new UiCommand(type, index));
        }

        static UiIcon.Kind IconFor(UiSourceKind kind) => kind switch
        {
            UiSourceKind.Microphone => UiIcon.Kind.Mic,
            UiSourceKind.SystemAudio => UiIcon.Kind.System,
            UiSourceKind.Synth or UiSourceKind.Silent => UiIcon.Kind.Wave,
            _ => UiIcon.Kind.Note
        };

        static VisualElement Box(string className, bool picks)
        {
            var element = new VisualElement { pickingMode = picks ? PickingMode.Position : PickingMode.Ignore };
            element.AddToClassList(className);
            return element;
        }

        static VisualElement Group(VisualElement parent)
        {
            VisualElement group = Box("xr-group", false);
            parent.Add(group);
            return group;
        }

        static VisualElement Wrap(VisualElement parent)
        {
            VisualElement row = Box("xr-wrap", false);
            parent.Add(row);
            return row;
        }

        static VisualElement Sheet()
        {
            VisualElement sheet = Box("xr-card", true);
            sheet.AddToClassList("xr-sheet");
            sheet.style.display = DisplayStyle.None;
            return sheet;
        }

        static Label Text(VisualElement parent, string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        // Buttons are not focusable, so Space and the arrow keys stay with the app.
        Button Plain(Action onClick, string className)
        {
            var button = new Button(() =>
            {
                _idle = 0f;
                onClick();
            })
            { focusable = false };
            button.AddToClassList("xr-btn");
            button.AddToClassList(className);
            return button;
        }

        Button IconButton(UiIcon.Kind icon, Action onClick, string className = "xr-iconbtn")
        {
            Button button = Plain(onClick, className);
            button.Add(new UiIcon(icon));
            return button;
        }

        static bool IsShown(VisualElement element) => element != null && element.style.display == DisplayStyle.Flex;

        static void Show(VisualElement element, bool show)
        {
            if (element != null) element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void Select(VisualElement element, bool selected) => element?.EnableInClassList("xr-selected", selected);

        static void Enable(VisualElement element, bool enabled)
        {
            if (element == null) return;
            element.SetEnabled(enabled);
            element.EnableInClassList("xr-disabled", !enabled);
        }
    }
}
