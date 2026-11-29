using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace PinNote
{
    public sealed class NoteWindow : Window
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        // Crisp vector geometries (24x24 coordinate space)
        private static readonly Geometry GeoPlus = CreateFrozenGeometry("M 12,5 L 12,19 M 5,12 L 19,12");
        private static readonly Geometry GeoClose = CreateFrozenGeometry("M 6,6 L 18,18 M 18,6 L 6,18");
        private static readonly Geometry GeoCheck = CreateFrozenGeometry("M 4.5,12.5 L 9.5,17.5 L 19.5,6.5");
        private static readonly Geometry GeoPin = CreateFrozenGeometry("M 15,4 L 20,9 L 18.5,10.5 L 17,9.5 L 13.5,13 L 14,17 L 12.5,18.5 L 9.5,15.5 L 5,20 L 4,19 L 8.5,14.5 L 5.5,11.5 L 7,10 L 11,10.5 L 14.5,7 L 13.5,5.5 Z");
        private static readonly Geometry GeoGear = CreateFrozenGeometry("M 12,3.6 L 12,6.2 M 12,17.8 L 12,20.4 M 3.6,12 L 6.2,12 M 17.8,12 L 20.4,12 M 6.1,6.1 L 7.9,7.9 M 16.1,16.1 L 17.9,17.9 M 17.9,6.1 L 16.1,7.9 M 7.9,16.1 L 6.1,17.9 M 12,6.5 A 5.5,5.5 0 1 1 11.99,6.5 Z M 12,9.8 A 2.2,2.2 0 1 1 11.99,9.8 Z");
        private static readonly Geometry GeoTrash = CreateFrozenGeometry("M 5,7 L 19,7 M 9,7 L 9,5 L 15,5 L 15,7 M 7,7 L 8,19 L 16,19 L 17,7");
        private static readonly Geometry GeoOpacity = CreateFrozenGeometry("M 12,4 A 8,8 0 1 1 11.99,4 Z M 12,4 L 12,20");

        private readonly NoteData _data;
        private readonly Func<string> _getHotKeyLabel;
        private readonly Action<bool> _onStateChanged;
        private readonly Action _onRequestNewNote;
        private readonly Action _onRequestOpenSettings;
        private readonly Action<NoteWindow> _onRequestDeleteNote;
        private readonly Action<NoteWindow> _onNoteHidden;

        private IntPtr _hwnd;
        private bool _isInitializing;
        private bool _allowRealClose;
        private bool _suppressTextEvent;
        private string _editingTodoId;

        // UI Elements
        private Border _rootBorder;
        private Border _headerBorder;
        private Button _btnNew;
        private Border _modeChecklistTab;
        private TextBlock _modeChecklistText;
        private Border _modeMemoTab;
        private TextBlock _modeMemoText;
        private Button _btnTheme;
        private Ellipse _themeDot;
        private Button _btnOpacity;
        private TextBlock _opacityLabel;
        private Button _btnPin;
        private Path _pinIconPath;
        private TextBlock _pinLabel;
        private Button _btnSettings;
        private Button _btnDeleteNote;
        private Button _btnHideNote;

        // Checklist Mode Views
        private Grid _checklistContainer;
        private Border _quickInputBorder;
        private TextBox _quickInputBox;
        private TextBlock _quickInputWatermark;
        private Button _quickAddBtn;
        private ScrollViewer _todoScrollViewer;
        private StackPanel _todoStack;
        private Border _footerBorder;
        private TextBlock _statusText;
        private Button _clearDoneBtn;

        // Free Memo Mode Views
        private Grid _memoContainer;
        private TextBox _memoTextBox;
        private TextBlock _memoWatermark;

        public NoteData Data
        {
            get { return _data; }
        }

        public NoteWindow(
            NoteData data,
            int cascadeIndex,
            System.Windows.Media.ImageSource windowIcon,
            Func<string> getHotKeyLabel,
            Action<bool> onStateChanged,
            Action onRequestNewNote,
            Action onRequestOpenSettings,
            Action<NoteWindow> onRequestDeleteNote,
            Action<NoteWindow> onNoteHidden)
        {
            _data = data;
            _getHotKeyLabel = getHotKeyLabel;
            _onStateChanged = onStateChanged;
            _onRequestNewNote = onRequestNewNote;
            _onRequestOpenSettings = onRequestOpenSettings;
            _onRequestDeleteNote = onRequestDeleteNote;
            _onNoteHidden = onNoteHidden;

            _isInitializing = true;

            Title = "PinNote 置顶便签";
            if (windowIcon != null)
            {
                Icon = windowIcon;
            }
            FontFamily = UiFont;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            AllowsTransparency = false;
            ShowInTaskbar = true; // Visible in taskbar when open; hides cleanly to tray when closed via X
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            MinWidth = 305;
            MinHeight = 200;
            Width = _data.Width;
            Height = _data.Height;

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(1);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            BuildVisualTree();
            ApplyInitialPosition(cascadeIndex);
            ApplyTheme();
            ApplyModeView();
            ApplyFontSize();
            RebuildTodoList();
            SyncMemoText();

            SourceInitialized += OnWindowSourceInitialized;
            LocationChanged += OnWindowLocationChanged;
            SizeChanged += OnWindowSizeChanged;
            Deactivated += OnWindowDeactivated;
            Activated += OnWindowActivated;
            Closing += OnWindowClosing;
            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewMouseWheel += OnWindowPreviewMouseWheel;

            _isInitializing = false;
        }

        private static Geometry CreateFrozenGeometry(string pathMarkup)
        {
            Geometry g = Geometry.Parse(pathMarkup);
            g.Freeze();
            return g;
        }

        private void BuildVisualTree()
        {
            _rootBorder = new Border();
            _rootBorder.BorderThickness = new Thickness(1);

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ================= HEADER BAR =================
            _headerBorder = new Border();
            _headerBorder.BorderThickness = new Thickness(0, 0, 0, 1);
            _headerBorder.Padding = new Thickness(6, 0, 6, 0);
            _headerBorder.MouseLeftButtonDown += OnHeaderMouseLeftButtonDown;

            DockPanel headerDock = new DockPanel();
            headerDock.LastChildFill = false;

            // Left controls
            StackPanel leftBar = new StackPanel();
            leftBar.Orientation = Orientation.Horizontal;
            leftBar.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(leftBar, Dock.Left);

            _btnNew = CreateIconButton(GeoPlus, 13, "新建便签 (Ctrl+N)");
            _btnNew.Click += (s, e) =>
            {
                if (_onRequestNewNote != null)
                {
                    _onRequestNewNote();
                }
            };
            leftBar.Children.Add(_btnNew);

            // Mode Segmented Switch: [ 清单 | 便签 ]
            StackPanel modeSwitchPanel = new StackPanel();
            modeSwitchPanel.Orientation = Orientation.Horizontal;
            modeSwitchPanel.Margin = new Thickness(4, 0, 4, 0);
            modeSwitchPanel.VerticalAlignment = VerticalAlignment.Center;

            _modeChecklistTab = CreateModeTab("☑ 清单", "待办清单模式：回车秒加、完成打勾 (Ctrl+Tab 切换)", out _modeChecklistText);
            _modeChecklistTab.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                SetMode(0);
            };

            _modeMemoTab = CreateModeTab("✎ 便签", "自由便签模式：整块随手记 (Ctrl+Tab 切换)", out _modeMemoText);
            _modeMemoTab.Margin = new Thickness(2, 0, 0, 0);
            _modeMemoTab.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                SetMode(1);
            };

            modeSwitchPanel.Children.Add(_modeChecklistTab);
            modeSwitchPanel.Children.Add(_modeMemoTab);
            leftBar.Children.Add(modeSwitchPanel);

            // Theme button
            _themeDot = new Ellipse();
            _themeDot.Width = 12;
            _themeDot.Height = 12;
            _themeDot.StrokeThickness = 1;
            _btnTheme = CreateCustomButton(_themeDot, "切换便签颜色");
            _btnTheme.Click += (s, e) => CycleTheme();
            leftBar.Children.Add(_btnTheme);

            // Right controls
            StackPanel rightBar = new StackPanel();
            rightBar.Orientation = Orientation.Horizontal;
            rightBar.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(rightBar, Dock.Right);

            // Opacity button
            StackPanel opacityContent = new StackPanel();
            opacityContent.Orientation = Orientation.Horizontal;
            opacityContent.VerticalAlignment = VerticalAlignment.Center;
            Path opacityPath = CreateVectorIcon(GeoOpacity, 12, 1.5);
            _opacityLabel = new TextBlock();
            _opacityLabel.FontSize = 10.5;
            _opacityLabel.Margin = new Thickness(2, 0, 0, 0);
            _opacityLabel.VerticalAlignment = VerticalAlignment.Center;
            opacityContent.Children.Add(opacityPath);
            opacityContent.Children.Add(_opacityLabel);

            _btnOpacity = CreateCustomButton(opacityContent, "调节窗口透明度 (100% / 85% / 68%)");
            _btnOpacity.Tag = opacityPath;
            _btnOpacity.Click += (s, e) => CycleOpacity();
            rightBar.Children.Add(_btnOpacity);

            // Pin button (Most important visual indicator!)
            StackPanel pinContent = new StackPanel();
            pinContent.Orientation = Orientation.Horizontal;
            pinContent.VerticalAlignment = VerticalAlignment.Center;
            _pinIconPath = CreateVectorIcon(GeoPin, 12, 1.5);
            _pinLabel = new TextBlock();
            _pinLabel.FontSize = 11;
            _pinLabel.FontWeight = FontWeights.SemiBold;
            _pinLabel.Margin = new Thickness(3, 0, 0, 0);
            _pinLabel.VerticalAlignment = VerticalAlignment.Center;
            pinContent.Children.Add(_pinIconPath);
            pinContent.Children.Add(_pinLabel);

            _btnPin = CreateCustomButton(pinContent, "切换始终置顶 (Ctrl+T)");
            _btnPin.Padding = new Thickness(5, 3, 5, 3);
            _btnPin.Margin = new Thickness(1, 0, 1, 0);
            _btnPin.Click += (s, e) => TogglePin();
            rightBar.Children.Add(_btnPin);

            // Settings & About button (hotkey, auto-start, version)
            _btnSettings = CreateIconButton(GeoGear, 12.5, string.Format("设置与关于 (v{0} · Ctrl+,)", Program.AppVersion));
            _btnSettings.Click += (s, e) =>
            {
                if (_onRequestOpenSettings != null)
                {
                    _onRequestOpenSettings();
                }
            };
            rightBar.Children.Add(_btnSettings);

            // Delete note button
            _btnDeleteNote = CreateIconButton(GeoTrash, 12, "删除此张便签");
            _btnDeleteNote.Click += (s, e) =>
            {
                if (_onRequestDeleteNote != null)
                {
                    _onRequestDeleteNote(this);
                }
            };
            rightBar.Children.Add(_btnDeleteNote);

            // Hide to tray button
            _btnHideNote = CreateIconButton(GeoClose, 11, GetHideButtonTooltip());
            _btnHideNote.Click += (s, e) => HideNoteToTray();
            rightBar.Children.Add(_btnHideNote);

            headerDock.Children.Add(leftBar);
            headerDock.Children.Add(rightBar);
            _headerBorder.Child = headerDock;
            Grid.SetRow(_headerBorder, 0);
            mainGrid.Children.Add(_headerBorder);

            // ================= BODY AREA =================
            Grid bodyHost = new Grid();
            Grid.SetRow(bodyHost, 1);

            // ---- 1. Checklist Mode Container ----
            _checklistContainer = new Grid();
            _checklistContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _checklistContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _checklistContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Quick input box
            _quickInputBorder = new Border();
            _quickInputBorder.Margin = new Thickness(10, 9, 10, 6);
            _quickInputBorder.CornerRadius = new CornerRadius(6);
            _quickInputBorder.BorderThickness = new Thickness(1);
            _quickInputBorder.Padding = new Thickness(8, 5, 4, 5);

            Grid quickInputGrid = new Grid();
            quickInputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickInputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _quickInputWatermark = new TextBlock();
            _quickInputWatermark.Text = "交代自己一件事，回车钉住...";
            _quickInputWatermark.IsHitTestVisible = false;
            _quickInputWatermark.VerticalAlignment = VerticalAlignment.Center;
            _quickInputWatermark.Margin = new Thickness(2, 0, 0, 0);

            _quickInputBox = new TextBox();
            _quickInputBox.Background = Brushes.Transparent;
            _quickInputBox.BorderThickness = new Thickness(0);
            _quickInputBox.VerticalContentAlignment = VerticalAlignment.Center;
            _quickInputBox.Padding = new Thickness(0);
            _quickInputBox.MaxLength = 500;
            _quickInputBox.TextChanged += (s, e) =>
            {
                _quickInputWatermark.Visibility = string.IsNullOrEmpty(_quickInputBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            };
            _quickInputBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    CommitQuickInput();
                }
            };

            _quickAddBtn = CreateIconButton(GeoPlus, 12, "添加待办 (Enter)");
            _quickAddBtn.Width = 24;
            _quickAddBtn.Height = 24;
            _quickAddBtn.Click += (s, e) => CommitQuickInput();
            Grid.SetColumn(_quickAddBtn, 1);

            quickInputGrid.Children.Add(_quickInputWatermark);
            quickInputGrid.Children.Add(_quickInputBox);
            quickInputGrid.Children.Add(_quickAddBtn);
            _quickInputBorder.Child = quickInputGrid;
            Grid.SetRow(_quickInputBorder, 0);
            _checklistContainer.Children.Add(_quickInputBorder);

            // Todo list ScrollViewer
            _todoScrollViewer = new ScrollViewer();
            _todoScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _todoScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _todoScrollViewer.Padding = new Thickness(8, 0, 8, 4);

            _todoStack = new StackPanel();
            _todoStack.Orientation = Orientation.Vertical;
            _todoScrollViewer.Content = _todoStack;
            Grid.SetRow(_todoScrollViewer, 1);
            _checklistContainer.Children.Add(_todoScrollViewer);

            // Footer status bar
            _footerBorder = new Border();
            _footerBorder.Padding = new Thickness(12, 4, 12, 6);
            DockPanel footerDock = new DockPanel();
            _statusText = new TextBlock();
            _statusText.FontSize = 11.5;
            _statusText.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_statusText, Dock.Left);

            _clearDoneBtn = CreateTextLinkButton("清理已完成");
            _clearDoneBtn.HorizontalAlignment = HorizontalAlignment.Right;
            _clearDoneBtn.Click += (s, e) => ClearCompletedTodos();
            DockPanel.SetDock(_clearDoneBtn, Dock.Right);

            footerDock.Children.Add(_statusText);
            footerDock.Children.Add(_clearDoneBtn);
            _footerBorder.Child = footerDock;
            Grid.SetRow(_footerBorder, 2);
            _checklistContainer.Children.Add(_footerBorder);

            // ---- 2. Free Memo Mode Container ----
            _memoContainer = new Grid();
            _memoContainer.Margin = new Thickness(10, 8, 10, 10);

            _memoWatermark = new TextBlock();
            _memoWatermark.Text = "随手记点什么...\n（内容实时防断电保存，Ctrl + 滚轮缩放字号）";
            _memoWatermark.IsHitTestVisible = false;
            _memoWatermark.Margin = new Thickness(4, 3, 4, 0);
            _memoWatermark.TextWrapping = TextWrapping.Wrap;

            _memoTextBox = new TextBox();
            _memoTextBox.Background = Brushes.Transparent;
            _memoTextBox.BorderThickness = new Thickness(0);
            _memoTextBox.AcceptsReturn = true;
            _memoTextBox.AcceptsTab = true;
            _memoTextBox.TextWrapping = TextWrapping.Wrap;
            _memoTextBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _memoTextBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _memoTextBox.UndoLimit = 200;
            _memoTextBox.Padding = new Thickness(2);
            _memoTextBox.TextChanged += OnMemoTextChanged;

            _memoContainer.Children.Add(_memoWatermark);
            _memoContainer.Children.Add(_memoTextBox);

            // Subtle bottom-right resize grip dots
            Canvas gripCanvas = CreateResizeGripVisual();
            gripCanvas.HorizontalAlignment = HorizontalAlignment.Right;
            gripCanvas.VerticalAlignment = VerticalAlignment.Bottom;
            gripCanvas.Margin = new Thickness(0, 0, 3, 3);
            gripCanvas.IsHitTestVisible = false;

            bodyHost.Children.Add(_checklistContainer);
            bodyHost.Children.Add(_memoContainer);
            bodyHost.Children.Add(gripCanvas);

            mainGrid.Children.Add(bodyHost);
            _rootBorder.Child = mainGrid;
            Content = _rootBorder;
        }

        private static Canvas CreateResizeGripVisual()
        {
            Canvas c = new Canvas();
            c.Width = 10;
            c.Height = 10;
            c.Opacity = 0.35;
            int[,] pts = new int[,] { { 7, 7 }, { 3, 7 }, { 7, 3 } };
            for (int i = 0; i < 3; i++)
            {
                Ellipse dot = new Ellipse();
                dot.Width = 2;
                dot.Height = 2;
                dot.Fill = Brushes.Gray;
                Canvas.SetLeft(dot, pts[i, 0]);
                Canvas.SetTop(dot, pts[i, 1]);
                c.Children.Add(dot);
            }
            return c;
        }

        private static Border CreateModeTab(string text, string tooltip, out TextBlock labelOut)
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(4);
            b.Padding = new Thickness(5, 2.5, 5, 2.5);
            b.Cursor = Cursors.Hand;
            b.ToolTip = tooltip;

            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 11;
            tb.VerticalAlignment = VerticalAlignment.Center;
            b.Child = tb;
            labelOut = tb;
            return b;
        }

        private static Path CreateVectorIcon(Geometry geometry, double size, double thickness)
        {
            Path p = new Path();
            p.Data = geometry;
            p.Width = size;
            p.Height = size;
            p.Stretch = Stretch.Uniform;
            p.StrokeThickness = thickness;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            p.VerticalAlignment = VerticalAlignment.Center;
            p.HorizontalAlignment = HorizontalAlignment.Center;
            return p;
        }

        private Button CreateIconButton(Geometry geometry, double iconSize, string tooltip)
        {
            Path icon = CreateVectorIcon(geometry, iconSize, 1.55);
            Button btn = CreateCustomButton(icon, tooltip);
            btn.Width = 24;
            btn.Height = 24;
            btn.Padding = new Thickness(0);
            btn.Tag = icon;
            return btn;
        }

        private Button CreateCustomButton(UIElement child, string tooltip)
        {
            Button btn = new Button();
            btn.ToolTip = tooltip;
            btn.Cursor = Cursors.Hand;
            btn.Focusable = false;
            btn.Padding = new Thickness(5, 3, 5, 3);
            btn.Margin = new Thickness(1, 0, 1, 0);
            btn.VerticalAlignment = VerticalAlignment.Center;

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "BtnBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);

            template.VisualTree = borderFactory;
            btn.Template = template;
            btn.Background = Brushes.Transparent;
            btn.Content = child;

            btn.MouseEnter += (s, e) =>
            {
                if (btn == _btnPin && _data.IsPinned)
                {
                    return;
                }
                btn.Background = ThemePalette.Get(_data.ThemeIndex).ButtonHoverBg;
            };
            btn.MouseLeave += (s, e) =>
            {
                if (btn == _btnPin && _data.IsPinned)
                {
                    btn.Background = ThemePalette.Get(_data.ThemeIndex).PinActiveBg;
                    return;
                }
                btn.Background = Brushes.Transparent;
            };

            return btn;
        }

        private Button CreateTextLinkButton(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 11.5;

            Button btn = CreateCustomButton(tb, "一键移除所有已打勾完成的事项");
            btn.Padding = new Thickness(5, 1, 5, 1);
            btn.Tag = tb;
            return btn;
        }

        // ================= WINDOW LIFECYCLE & WIN32 INTEROP =================

        private void OnWindowSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.TryApplyRoundedCorners(_hwnd);
            ApplyPinToNative(true);
            ApplyOpacityToNative();
        }

        private void OnWindowActivated(object sender, EventArgs e)
        {
            if (_data.IsPinned)
            {
                ApplyPinToNative(true);
            }
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            // Re-assert Win32 HWND_TOPMOST without stealing focus so full-screen / modern apps cannot bury it
            if (_data.IsPinned)
            {
                ApplyPinToNative(true);
            }
            // Force immediate disk flush whenever user clicks away from the note
            NotifyStateChanged(true);
        }

        private void OnWindowLocationChanged(object sender, EventArgs e)
        {
            if (_isInitializing || WindowState != WindowState.Normal)
            {
                return;
            }
            if (!double.IsNaN(Left) && !double.IsNaN(Top))
            {
                _data.Left = Left;
                _data.Top = Top;
                _data.HasPosition = true;
                NotifyStateChanged(false);
            }
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_isInitializing || WindowState != WindowState.Normal)
            {
                return;
            }
            if (ActualWidth >= MinWidth && ActualHeight >= MinHeight)
            {
                _data.Width = ActualWidth;
                _data.Height = ActualHeight;
                NotifyStateChanged(false);
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowRealClose)
            {
                e.Cancel = true;
                HideNoteToTray();
            }
        }

        private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try
                {
                    DragMove();
                }
                catch
                {
                    // Guard against ultra-fast tap release race
                }
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            ModifierKeys mods = Keyboard.Modifiers;
            if (mods == ModifierKeys.Control)
            {
                if (e.Key == Key.N)
                {
                    e.Handled = true;
                    if (_onRequestNewNote != null)
                    {
                        _onRequestNewNote();
                    }
                }
                else if (e.Key == Key.T)
                {
                    e.Handled = true;
                    TogglePin();
                }
                else if (e.Key == Key.Tab || e.Key == Key.M)
                {
                    e.Handled = true;
                    SetMode(_data.Mode == 0 ? 1 : 0);
                }
                else if (e.Key == Key.OemComma)
                {
                    e.Handled = true;
                    if (_onRequestOpenSettings != null)
                    {
                        _onRequestOpenSettings();
                    }
                }
                else if (e.Key == Key.OemPlus || e.Key == Key.Add)
                {
                    e.Handled = true;
                    AdjustFontSize(1.0);
                }
                else if (e.Key == Key.OemMinus || e.Key == Key.Subtract)
                {
                    e.Handled = true;
                    AdjustFontSize(-1.0);
                }
                else if (e.Key == Key.D0 || e.Key == Key.NumPad0)
                {
                    e.Handled = true;
                    _data.FontSize = 14.5;
                    ApplyFontSize();
                    NotifyStateChanged(false);
                }
            }
            else if (mods == ModifierKeys.None && e.Key == Key.Escape)
            {
                if (_editingTodoId != null)
                {
                    _editingTodoId = null;
                    RebuildTodoList();
                    e.Handled = true;
                }
            }
        }

        private void OnWindowPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                AdjustFontSize(e.Delta > 0 ? 1.0 : -1.0);
            }
        }

        // ================= POSITIONING & OFF-SCREEN SELF-HEALING =================

        private void ApplyInitialPosition(int cascadeIndex)
        {
            if (_data.HasPosition)
            {
                Left = _data.Left;
                Top = _data.Top;
                EnsureVisibleOnScreen(cascadeIndex);
            }
            else
            {
                PlaceAtDefaultSpot(cascadeIndex);
            }
        }

        public void PlaceAtDefaultSpot(int cascadeIndex)
        {
            Rect workArea = SystemParameters.WorkArea;
            double offset = (cascadeIndex % 6) * 28.0;
            double targetLeft = workArea.Right - Width - 28.0 - offset;
            double targetTop = workArea.Top + 36.0 + offset;

            if (targetLeft < workArea.Left + 10)
            {
                targetLeft = workArea.Left + 20;
            }
            if (targetTop + Height > workArea.Bottom - 10)
            {
                targetTop = workArea.Top + 20;
            }

            Left = Math.Round(targetLeft);
            Top = Math.Round(targetTop);
            _data.Left = Left;
            _data.Top = Top;
            _data.HasPosition = true;
        }

        public void EnsureVisibleOnScreen(int cascadeIndex)
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;

            // Ensure at least 90x36 px of the note's top header bar is reachable inside visible monitors
            bool horizontallyVisible = (Left + Width >= vLeft + 90) && (Left <= vRight - 90);
            bool verticallyVisible = (Top >= vTop - 8) && (Top <= vBottom - 48);

            if (!horizontallyVisible || !verticallyVisible)
            {
                PlaceAtDefaultSpot(cascadeIndex);
                NotifyStateChanged(true);
            }
        }

        // ================= PIN, OPACITY, THEME, MODE =================

        private void TogglePin()
        {
            _data.IsPinned = !_data.IsPinned;
            ApplyPinToNative(false);
            ApplyTheme();
            NotifyStateChanged(true);
        }

        public void SetPinned(bool pinned)
        {
            _data.IsPinned = pinned;
            ApplyPinToNative(true);
            ApplyTheme();
            NotifyStateChanged(true);
        }

        private void ApplyPinToNative(bool noActivate)
        {
            Topmost = _data.IsPinned;
            if (_hwnd != IntPtr.Zero)
            {
                NativeMethods.ApplyTopMost(_hwnd, _data.IsPinned, noActivate);
            }
        }

        private void CycleOpacity()
        {
            _data.OpacityLevel = (_data.OpacityLevel + 1) % 3;
            ApplyOpacityToNative();
            UpdateOpacityBadge();
            NotifyStateChanged(true);
        }

        private void ApplyOpacityToNative()
        {
            byte alpha = 255;
            if (_data.OpacityLevel == 1)
            {
                alpha = 218; // ~85%
            }
            else if (_data.OpacityLevel == 2)
            {
                alpha = 174; // ~68%
            }

            if (_hwnd != IntPtr.Zero)
            {
                NativeMethods.ApplyWindowOpacity(_hwnd, alpha);
            }
            UpdateOpacityBadge();
        }

        private void UpdateOpacityBadge()
        {
            if (_data.OpacityLevel == 0)
            {
                _opacityLabel.Text = "";
                _opacityLabel.Visibility = Visibility.Collapsed;
            }
            else if (_data.OpacityLevel == 1)
            {
                _opacityLabel.Text = "85%";
                _opacityLabel.Visibility = Visibility.Visible;
            }
            else
            {
                _opacityLabel.Text = "68%";
                _opacityLabel.Visibility = Visibility.Visible;
            }
        }

        private void CycleTheme()
        {
            _data.ThemeIndex = (_data.ThemeIndex + 1) % ThemePalette.All.Length;
            ApplyTheme();
            RebuildTodoList();
            NotifyStateChanged(true);
        }

        private void SetMode(int mode)
        {
            if (_data.Mode == mode)
            {
                FocusActiveInput();
                return;
            }
            _data.Mode = mode;
            ApplyModeView();
            ApplyTheme();
            FocusActiveInput();
            NotifyStateChanged(true);
        }

        private void ApplyModeView()
        {
            if (_data.Mode == 0)
            {
                _checklistContainer.Visibility = Visibility.Visible;
                _memoContainer.Visibility = Visibility.Collapsed;
            }
            else
            {
                _checklistContainer.Visibility = Visibility.Collapsed;
                _memoContainer.Visibility = Visibility.Visible;
            }
        }

        private void AdjustFontSize(double delta)
        {
            double next = _data.FontSize + delta;
            if (next < 11.0) next = 11.0;
            if (next > 26.0) next = 26.0;
            if (Math.Abs(next - _data.FontSize) > 0.01)
            {
                _data.FontSize = next;
                ApplyFontSize();
                RebuildTodoList();
                NotifyStateChanged(false);
            }
        }

        private void ApplyFontSize()
        {
            _quickInputBox.FontSize = Math.Max(12.5, _data.FontSize - 0.5);
            _quickInputWatermark.FontSize = _quickInputBox.FontSize;
            _memoTextBox.FontSize = _data.FontSize;
            _memoWatermark.FontSize = _data.FontSize;
        }

        private void ApplyTheme()
        {
            ThemePalette p = ThemePalette.Get(_data.ThemeIndex);

            _rootBorder.Background = p.WindowBg;
            _rootBorder.BorderBrush = p.WindowBorder;
            _headerBorder.Background = p.HeaderBg;
            _headerBorder.BorderBrush = p.WindowBorder;

            // Header icons color
            SetIconBrush(_btnNew, p.PrimaryText);
            SetIconBrush(_btnSettings, p.SecondaryText);
            SetIconBrush(_btnDeleteNote, p.SecondaryText);
            SetIconBrush(_btnHideNote, p.PrimaryText);

            Path opacityPath = _btnOpacity.Tag as Path;
            if (opacityPath != null)
            {
                opacityPath.Stroke = p.SecondaryText;
            }
            _opacityLabel.Foreground = p.SecondaryText;
            UpdateOpacityBadge();

            // Theme dot shows next/current accent clearly
            _themeDot.Fill = p.SwatchBrush;
            _themeDot.Stroke = p.SecondaryText;
            _btnTheme.ToolTip = string.Format("切换便签颜色（当前：{0}）", p.Name);

            // Mode switch tabs
            if (_data.Mode == 0)
            {
                _modeChecklistTab.Background = p.WindowBg;
                _modeChecklistText.Foreground = p.PrimaryText;
                _modeChecklistText.FontWeight = FontWeights.SemiBold;

                _modeMemoTab.Background = Brushes.Transparent;
                _modeMemoText.Foreground = p.SecondaryText;
                _modeMemoText.FontWeight = FontWeights.Normal;
            }
            else
            {
                _modeMemoTab.Background = p.WindowBg;
                _modeMemoText.Foreground = p.PrimaryText;
                _modeMemoText.FontWeight = FontWeights.SemiBold;

                _modeChecklistTab.Background = Brushes.Transparent;
                _modeChecklistText.Foreground = p.SecondaryText;
                _modeChecklistText.FontWeight = FontWeights.Normal;
            }

            // Pin button state
            if (_data.IsPinned)
            {
                _btnPin.Background = p.PinActiveBg;
                _pinIconPath.Stroke = p.PinActiveFg;
                _pinIconPath.Fill = p.PinActiveFg;
                _pinLabel.Text = "已钉";
                _pinLabel.Foreground = p.PinActiveFg;
                _btnPin.ToolTip = "当前已钉在最顶层（点击或按 Ctrl+T 取消置顶）";
            }
            else
            {
                _btnPin.Background = Brushes.Transparent;
                _pinIconPath.Stroke = p.SecondaryText;
                _pinIconPath.Fill = Brushes.Transparent;
                _pinLabel.Text = "置顶";
                _pinLabel.Foreground = p.SecondaryText;
                _btnPin.ToolTip = "当前未置顶（点击或按 Ctrl+T 钉在屏幕最顶层）";
            }

            // Quick Input & Memo colors
            _quickInputBorder.Background = p.InputBg;
            _quickInputBorder.BorderBrush = p.InputBorder;
            _quickInputBox.Foreground = p.PrimaryText;
            _quickInputBox.CaretBrush = p.PrimaryText;
            _quickInputWatermark.Foreground = p.DoneText;
            SetIconBrush(_quickAddBtn, p.AccentBrush);

            _statusText.Foreground = p.SecondaryText;
            TextBlock clearTb = _clearDoneBtn.Tag as TextBlock;
            if (clearTb != null)
            {
                clearTb.Foreground = p.AccentBrush;
            }

            _memoTextBox.Foreground = p.PrimaryText;
            _memoTextBox.CaretBrush = p.PrimaryText;
            _memoWatermark.Foreground = p.DoneText;
        }

        private static void SetIconBrush(Button btn, Brush brush)
        {
            Path icon = btn.Tag as Path;
            if (icon != null)
            {
                icon.Stroke = brush;
            }
        }

        // ================= CHECKLIST LOGIC =================

        private void CommitQuickInput()
        {
            string raw = _quickInputBox.Text;
            if (string.IsNullOrWhiteSpace(raw))
            {
                _quickInputBox.Focus();
                return;
            }

            TodoItemData item = new TodoItemData();
            item.Text = raw.Trim();
            item.IsDone = false;

            _data.Todos.Insert(0, item);
            _quickInputBox.Text = string.Empty;
            _editingTodoId = null;

            RebuildTodoList();
            _todoScrollViewer.ScrollToTop();
            _quickInputBox.Focus();
            NotifyStateChanged(true);
        }

        private void RebuildTodoList()
        {
            ThemePalette p = ThemePalette.Get(_data.ThemeIndex);
            _todoStack.Children.Clear();

            // Keep unfinished items at top, completed items at bottom (stable order)
            List<TodoItemData> activeItems = new List<TodoItemData>();
            List<TodoItemData> doneItems = new List<TodoItemData>();

            for (int i = 0; i < _data.Todos.Count; i++)
            {
                TodoItemData t = _data.Todos[i];
                if (t != null)
                {
                    if (t.IsDone)
                    {
                        doneItems.Add(t);
                    }
                    else
                    {
                        activeItems.Add(t);
                    }
                }
            }

            for (int i = 0; i < activeItems.Count; i++)
            {
                _todoStack.Children.Add(CreateTodoRow(activeItems[i], p));
            }
            for (int i = 0; i < doneItems.Count; i++)
            {
                _todoStack.Children.Add(CreateTodoRow(doneItems[i], p));
            }

            // Update footer summary
            int activeCount = activeItems.Count;
            int doneCount = doneItems.Count;
            if (activeCount == 0 && doneCount == 0)
            {
                string hk = _getHotKeyLabel != null ? _getHotKeyLabel() : "Ctrl + Alt + S";
                _statusText.Text = hk == "未启用"
                    ? "暂无待办 · 右上角齿轮可设快捷键"
                    : string.Format("暂无待办 · {0} 随时呼出", hk);
                _clearDoneBtn.Visibility = Visibility.Collapsed;
            }
            else if (activeCount == 0 && doneCount > 0)
            {
                _statusText.Text = string.Format("全部搞定！已完成 {0} 项", doneCount);
                _clearDoneBtn.Visibility = Visibility.Visible;
            }
            else
            {
                _statusText.Text = doneCount > 0
                    ? string.Format("待做 {0} 项 · 已完成 {1} 项", activeCount, doneCount)
                    : string.Format("待做 {0} 项", activeCount);
                _clearDoneBtn.Visibility = doneCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private UIElement CreateTodoRow(TodoItemData item, ThemePalette p)
        {
            Border rowBorder = new Border();
            rowBorder.CornerRadius = new CornerRadius(5);
            rowBorder.Padding = new Thickness(6, 5, 4, 5);
            rowBorder.Margin = new Thickness(0, 1, 0, 1);
            rowBorder.Background = Brushes.Transparent;

            Grid rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 1. Crisp Custom Checkbox
            Border checkBoxBorder = new Border();
            checkBoxBorder.Width = 17;
            checkBoxBorder.Height = 17;
            checkBoxBorder.CornerRadius = new CornerRadius(4);
            checkBoxBorder.BorderThickness = new Thickness(1.5);
            checkBoxBorder.Margin = new Thickness(0, 2, 8, 0);
            checkBoxBorder.VerticalAlignment = VerticalAlignment.Top;
            checkBoxBorder.Cursor = Cursors.Hand;

            if (item.IsDone)
            {
                checkBoxBorder.Background = p.AccentBrush;
                checkBoxBorder.BorderBrush = p.AccentBrush;
                Path checkMark = CreateVectorIcon(GeoCheck, 11, 2.2);
                checkMark.Stroke = Brushes.White;
                checkBoxBorder.Child = checkMark;
            }
            else
            {
                checkBoxBorder.Background = p.InputBg;
                checkBoxBorder.BorderBrush = p.SecondaryText;
            }

            checkBoxBorder.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                ToggleTodoDone(item);
            };
            Grid.SetColumn(checkBoxBorder, 0);
            rowGrid.Children.Add(checkBoxBorder);

            // 2. Item Content (Inline Edit or Display TextBlock)
            if (_editingTodoId == item.Id)
            {
                TextBox editBox = new TextBox();
                editBox.Text = item.Text;
                editBox.FontSize = _data.FontSize;
                editBox.Foreground = p.PrimaryText;
                editBox.CaretBrush = p.PrimaryText;
                editBox.Background = p.InputBg;
                editBox.BorderBrush = p.AccentBrush;
                editBox.BorderThickness = new Thickness(1);
                editBox.Padding = new Thickness(3, 1, 3, 1);
                editBox.TextWrapping = TextWrapping.Wrap;
                editBox.MaxLength = 500;

                bool committed = false;
                Action commitAction = () =>
                {
                    if (committed) return;
                    committed = true;
                    string updated = editBox.Text != null ? editBox.Text.Trim() : string.Empty;
                    _editingTodoId = null;
                    if (string.IsNullOrEmpty(updated))
                    {
                        _data.Todos.Remove(item);
                    }
                    else
                    {
                        item.Text = updated;
                    }
                    RebuildTodoList();
                    NotifyStateChanged(true);
                };

                editBox.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
                    {
                        e.Handled = true;
                        commitAction();
                    }
                    else if (e.Key == Key.Escape)
                    {
                        e.Handled = true;
                        committed = true;
                        _editingTodoId = null;
                        RebuildTodoList();
                    }
                };
                editBox.LostFocus += (s, e) => commitAction();
                editBox.Loaded += (s, e) =>
                {
                    editBox.Focus();
                    editBox.CaretIndex = editBox.Text.Length;
                };

                Grid.SetColumn(editBox, 1);
                rowGrid.Children.Add(editBox);
            }
            else
            {
                TextBlock tb = new TextBlock();
                tb.Text = item.Text;
                tb.FontSize = _data.FontSize;
                tb.TextWrapping = TextWrapping.Wrap;
                tb.VerticalAlignment = VerticalAlignment.Center;
                tb.LineHeight = _data.FontSize * 1.38;
                tb.Cursor = Cursors.Hand;
                tb.ToolTip = "单击前框打勾 · 双击文字可修改 · 右键更多操作";

                if (item.IsDone)
                {
                    tb.Foreground = p.DoneText;
                    tb.TextDecorations = TextDecorations.Strikethrough;
                }
                else
                {
                    tb.Foreground = p.PrimaryText;
                }

                tb.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount == 2)
                    {
                        e.Handled = true;
                        _editingTodoId = item.Id;
                        RebuildTodoList();
                    }
                };

                Grid.SetColumn(tb, 1);
                rowGrid.Children.Add(tb);
            }

            // 3. Subtle Delete Row Button (revealed on row hover)
            Button delBtn = CreateIconButton(GeoClose, 9.5, "删除此条");
            delBtn.Width = 20;
            delBtn.Height = 20;
            delBtn.VerticalAlignment = VerticalAlignment.Top;
            delBtn.Margin = new Thickness(4, 0, 0, 0);
            delBtn.Opacity = 0.0;
            SetIconBrush(delBtn, p.SecondaryText);
            delBtn.Click += (s, e) =>
            {
                _data.Todos.Remove(item);
                RebuildTodoList();
                NotifyStateChanged(true);
            };
            Grid.SetColumn(delBtn, 2);
            rowGrid.Children.Add(delBtn);

            // Hover & Right-click menu on row
            rowBorder.MouseEnter += (s, e) =>
            {
                rowBorder.Background = p.RowHoverBg;
                delBtn.Opacity = 0.85;
            };
            rowBorder.MouseLeave += (s, e) =>
            {
                rowBorder.Background = Brushes.Transparent;
                delBtn.Opacity = 0.0;
            };

            ContextMenu menu = new ContextMenu();
            MenuItem miCopy = new MenuItem { Header = "复制内容" };
            miCopy.Click += (s, e) =>
            {
                try { Clipboard.SetText(item.Text ?? string.Empty); } catch { }
            };
            MenuItem miEdit = new MenuItem { Header = "编辑内容" };
            miEdit.Click += (s, e) =>
            {
                _editingTodoId = item.Id;
                RebuildTodoList();
            };
            MenuItem miTop = new MenuItem { Header = "移到最上方" };
            miTop.Click += (s, e) =>
            {
                _data.Todos.Remove(item);
                _data.Todos.Insert(0, item);
                RebuildTodoList();
                NotifyStateChanged(true);
            };
            MenuItem miDelete = new MenuItem { Header = "删除此条" };
            miDelete.Click += (s, e) =>
            {
                _data.Todos.Remove(item);
                RebuildTodoList();
                NotifyStateChanged(true);
            };
            menu.Items.Add(miCopy);
            menu.Items.Add(miEdit);
            menu.Items.Add(miTop);
            menu.Items.Add(new Separator());
            menu.Items.Add(miDelete);
            rowBorder.ContextMenu = menu;

            rowBorder.Child = rowGrid;
            return rowBorder;
        }

        private void ToggleTodoDone(TodoItemData item)
        {
            item.IsDone = !item.IsDone;
            // Re-order in underlying list so done items sit cleanly after active items
            _data.Todos.Remove(item);
            if (item.IsDone)
            {
                // Insert at the start of done section
                int firstDoneIdx = _data.Todos.FindIndex(t => t != null && t.IsDone);
                if (firstDoneIdx < 0)
                {
                    _data.Todos.Add(item);
                }
                else
                {
                    _data.Todos.Insert(firstDoneIdx, item);
                }
            }
            else
            {
                // Move back to top of active items
                _data.Todos.Insert(0, item);
            }

            RebuildTodoList();
            NotifyStateChanged(true);
        }

        private void ClearCompletedTodos()
        {
            int removed = _data.Todos.RemoveAll(t => t != null && t.IsDone);
            if (removed > 0)
            {
                RebuildTodoList();
                NotifyStateChanged(true);
            }
        }

        // ================= MEMO MODE LOGIC =================

        private void SyncMemoText()
        {
            _suppressTextEvent = true;
            _memoTextBox.Text = _data.FreeText ?? string.Empty;
            _memoWatermark.Visibility = string.IsNullOrEmpty(_memoTextBox.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
            _suppressTextEvent = false;
        }

        private void OnMemoTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressTextEvent)
            {
                return;
            }
            _data.FreeText = _memoTextBox.Text ?? string.Empty;
            _memoWatermark.Visibility = string.IsNullOrEmpty(_data.FreeText)
                ? Visibility.Visible
                : Visibility.Collapsed;
            NotifyStateChanged(false);
        }

        // ================= PUBLIC ACTIONS FOR CONTROLLER =================

        public void ShowAndFocusInput()
        {
            _data.IsHidden = false;
            if (!IsVisible)
            {
                Show();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            ApplyPinToNative(false);
            ApplyOpacityToNative();
            if (_hwnd != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(_hwnd);
            }
            Activate();
            FocusActiveInput();
        }

        public void ShowWithoutStealingFocus()
        {
            _data.IsHidden = false;
            if (!IsVisible)
            {
                Show();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            ApplyPinToNative(true);
            ApplyOpacityToNative();
        }

        public void HideNoteToTray()
        {
            _data.IsHidden = true;
            Hide();
            NotifyStateChanged(true);
            if (_onNoteHidden != null)
            {
                _onNoteHidden(this);
            }
        }

        public void ForceCloseWindow()
        {
            _allowRealClose = true;
            Close();
        }

        public void FocusActiveInput()
        {
            if (_data.Mode == 0)
            {
                _quickInputBox.Focus();
            }
            else
            {
                _memoTextBox.Focus();
                _memoTextBox.CaretIndex = _memoTextBox.Text.Length;
            }
        }

        public void RefreshDynamicLabels()
        {
            if (_btnHideNote != null)
            {
                _btnHideNote.ToolTip = GetHideButtonTooltip();
            }
            RebuildTodoList();
        }

        private string GetHideButtonTooltip()
        {
            string hk = _getHotKeyLabel != null ? _getHotKeyLabel() : "Ctrl + Alt + S";
            if (hk == "未启用")
            {
                return "收起到右下角托盘（内容自动保存，点击托盘图标可随时唤回）";
            }
            return string.Format("收起到右下角托盘（内容自动保存，按 {0} 随时唤回）", hk);
        }

        private void NotifyStateChanged(bool immediate)
        {
            if (_isInitializing)
            {
                return;
            }
            if (_onStateChanged != null)
            {
                _onStateChanged(immediate);
            }
        }
    }
}
