using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace PinNote
{
    public sealed class SettingsWindow : Window
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        private static readonly SolidColorBrush BgBrush = MakeBrush("#FFFFFF");
        private static readonly SolidColorBrush HeaderBgBrush = MakeBrush("#F7F8FA");
        private static readonly SolidColorBrush CardBgBrush = MakeBrush("#F8F9FB");
        private static readonly SolidColorBrush BorderLineBrush = MakeBrush("#E1E4EB");
        private static readonly SolidColorBrush FocusBorderBrush = MakeBrush("#2563EB");
        private static readonly SolidColorBrush FocusBgBrush = MakeBrush("#EFF6FF");
        private static readonly SolidColorBrush TitleTextBrush = MakeBrush("#181B20");
        private static readonly SolidColorBrush SubTextBrush = MakeBrush("#646B78");
        private static readonly SolidColorBrush AccentBtnBrush = MakeBrush("#2563EB");
        private static readonly SolidColorBrush AccentBtnHoverBrush = MakeBrush("#1D4ED8");
        private static readonly SolidColorBrush SecondaryBtnBrush = MakeBrush("#EEF0F4");
        private static readonly SolidColorBrush SecondaryBtnHoverBrush = MakeBrush("#E2E6ED");
        private static readonly SolidColorBrush OkTextBrush = MakeBrush("#15803D");
        private static readonly SolidColorBrush WarnTextBrush = MakeBrush("#B45309");
        private static readonly SolidColorBrush BadgeBgBrush = MakeBrush("#FEF3C7");
        private static readonly SolidColorBrush BadgeBorderBrush = MakeBrush("#F59E0B");
        private static readonly SolidColorBrush BadgeTextBrush = MakeBrush("#92400E");

        private readonly AppController _controller;

        private uint _pendingMods;
        private uint _pendingVk;
        private bool _isRecording;

        private Border _recorderBorder;
        private TextBlock _recorderText;
        private TextBlock _hotKeyStatusText;
        private CheckBox _autoStartCheckBox;
        private TextBlock _autoStartStatusText;

        private static SolidColorBrush MakeBrush(string hex)
        {
            Color c = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public SettingsWindow(AppController controller, ImageSource icon)
        {
            _controller = controller;
            _pendingMods = controller.HotKeyModifiers;
            _pendingVk = controller.HotKeyVk;

            Title = "PinNote 设置与关于";
            if (icon != null)
            {
                Icon = icon;
            }
            FontFamily = UiFont;
            Width = 400;
            Height = 420;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            ShowInTaskbar = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.GlassFrameThickness = new Thickness(1);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(this, chrome);

            BuildUi();
            RefreshHotKeyDisplay();
            RefreshAutoStartDisplay();

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.TryApplyRoundedCorners(hwnd);
                NativeMethods.ApplyTopMost(hwnd, true, false);
            };

            PreviewKeyDown += OnWindowPreviewKeyDown;
            Closed += (s, e) =>
            {
                // Ensure global hotkey is resumed if user was mid-recording when closing
                _controller.ResumeHotKeyAfterRecording();
            };
        }

        private void BuildUi()
        {
            Border root = new Border();
            root.Background = BgBrush;
            root.BorderBrush = BorderLineBrush;
            root.BorderThickness = new Thickness(1);

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ---- Top Title Bar ----
            Border header = new Border();
            header.Background = HeaderBgBrush;
            header.BorderBrush = BorderLineBrush;
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Padding = new Thickness(14, 0, 10, 0);
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            DockPanel headerDock = new DockPanel();
            TextBlock headerTitle = new TextBlock();
            headerTitle.Text = "设置与关于";
            headerTitle.FontSize = 13.5;
            headerTitle.FontWeight = FontWeights.SemiBold;
            headerTitle.Foreground = TitleTextBrush;
            headerTitle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(headerTitle, Dock.Left);

            Button closeBtn = CreateFlatButton("✕", SecondaryBtnBrush, SecondaryBtnHoverBrush, TitleTextBrush);
            closeBtn.Width = 28;
            closeBtn.Height = 28;
            closeBtn.Padding = new Thickness(0);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Click += (s, e) => Close();
            DockPanel.SetDock(closeBtn, Dock.Right);

            headerDock.Children.Add(headerTitle);
            headerDock.Children.Add(closeBtn);
            header.Child = headerDock;
            Grid.SetRow(header, 0);
            mainGrid.Children.Add(header);

            // ---- Content Stack ----
            StackPanel body = new StackPanel();
            body.Margin = new Thickness(16, 14, 16, 14);

            // 1. Global Hotkey Card
            Border hkCard = CreateSectionCard();
            StackPanel hkStack = new StackPanel();

            TextBlock hkTitle = new TextBlock();
            hkTitle.Text = "全局唤醒快捷键";
            hkTitle.FontSize = 13;
            hkTitle.FontWeight = FontWeights.SemiBold;
            hkTitle.Foreground = TitleTextBrush;
            hkStack.Children.Add(hkTitle);

            TextBlock hkDesc = new TextBlock();
            hkDesc.Text = "点击下方按键框后，直接按下你想设置的组合键（如 Ctrl+Alt+S、Alt+Q、F9 等）：";
            hkDesc.FontSize = 11.5;
            hkDesc.Foreground = SubTextBrush;
            hkDesc.TextWrapping = TextWrapping.Wrap;
            hkDesc.Margin = new Thickness(0, 3, 0, 8);
            hkStack.Children.Add(hkDesc);

            Grid hkRow = new Grid();
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _recorderBorder = new Border();
            _recorderBorder.CornerRadius = new CornerRadius(6);
            _recorderBorder.BorderThickness = new Thickness(1.5);
            _recorderBorder.Padding = new Thickness(10, 6, 10, 6);
            _recorderBorder.Cursor = Cursors.Hand;
            _recorderBorder.Focusable = true;
            _recorderBorder.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                BeginRecording();
            };
            _recorderBorder.LostFocus += (s, e) =>
            {
                if (_isRecording)
                {
                    CancelRecording();
                }
            };

            _recorderText = new TextBlock();
            _recorderText.FontSize = 13;
            _recorderText.FontWeight = FontWeights.SemiBold;
            _recorderText.VerticalAlignment = VerticalAlignment.Center;
            _recorderBorder.Child = _recorderText;
            Grid.SetColumn(_recorderBorder, 0);
            hkRow.Children.Add(_recorderBorder);

            Button resetHkBtn = CreateFlatButton("恢复默认", SecondaryBtnBrush, SecondaryBtnHoverBrush, TitleTextBrush);
            resetHkBtn.Margin = new Thickness(6, 0, 0, 0);
            resetHkBtn.Click += (s, e) =>
            {
                ApplyNewHotKey(HotKeyHelper.DefaultModifiers, HotKeyHelper.DefaultVk);
            };
            Grid.SetColumn(resetHkBtn, 1);
            hkRow.Children.Add(resetHkBtn);

            Button clearHkBtn = CreateFlatButton("禁用", SecondaryBtnBrush, SecondaryBtnHoverBrush, SubTextBrush);
            clearHkBtn.Margin = new Thickness(6, 0, 0, 0);
            clearHkBtn.Click += (s, e) =>
            {
                ApplyNewHotKey(0u, 0u);
            };
            Grid.SetColumn(clearHkBtn, 2);
            hkRow.Children.Add(clearHkBtn);

            hkStack.Children.Add(hkRow);

            _hotKeyStatusText = new TextBlock();
            _hotKeyStatusText.FontSize = 11.5;
            _hotKeyStatusText.Margin = new Thickness(2, 6, 0, 0);
            hkStack.Children.Add(_hotKeyStatusText);

            hkCard.Child = hkStack;
            body.Children.Add(hkCard);

            // 2. Startup Card
            Border startCard = CreateSectionCard();
            startCard.Margin = new Thickness(0, 10, 0, 0);
            StackPanel startStack = new StackPanel();

            TextBlock startTitle = new TextBlock();
            startTitle.Text = "启动设置";
            startTitle.FontSize = 13;
            startTitle.FontWeight = FontWeights.SemiBold;
            startTitle.Foreground = TitleTextBrush;
            startStack.Children.Add(startTitle);

            _autoStartCheckBox = new CheckBox();
            _autoStartCheckBox.Content = "开机自动启动 PinNote（登录 Windows 时自动恢复桌面便签）";
            _autoStartCheckBox.FontSize = 12.5;
            _autoStartCheckBox.Foreground = TitleTextBrush;
            _autoStartCheckBox.Margin = new Thickness(0, 8, 0, 4);
            _autoStartCheckBox.Cursor = Cursors.Hand;
            _autoStartCheckBox.Click += OnAutoStartCheckClicked;
            startStack.Children.Add(_autoStartCheckBox);

            _autoStartStatusText = new TextBlock();
            _autoStartStatusText.FontSize = 11;
            _autoStartStatusText.Foreground = SubTextBrush;
            _autoStartStatusText.TextTrimming = TextTrimming.CharacterEllipsis;
            startStack.Children.Add(_autoStartStatusText);

            startCard.Child = startStack;
            body.Children.Add(startCard);

            // 3. Version & About Card
            Border aboutCard = CreateSectionCard();
            aboutCard.Margin = new Thickness(0, 10, 0, 0);
            DockPanel aboutDock = new DockPanel();

            StackPanel aboutLeft = new StackPanel();
            DockPanel.SetDock(aboutLeft, Dock.Left);

            StackPanel verLine = new StackPanel();
            verLine.Orientation = Orientation.Horizontal;

            TextBlock appNameTb = new TextBlock();
            appNameTb.Text = "PinNote 置顶便签";
            appNameTb.FontSize = 13.5;
            appNameTb.FontWeight = FontWeights.Bold;
            appNameTb.Foreground = TitleTextBrush;
            appNameTb.VerticalAlignment = VerticalAlignment.Center;
            verLine.Children.Add(appNameTb);

            Border verBadge = new Border();
            verBadge.Background = BadgeBgBrush;
            verBadge.BorderBrush = BadgeBorderBrush;
            verBadge.BorderThickness = new Thickness(1);
            verBadge.CornerRadius = new CornerRadius(4);
            verBadge.Padding = new Thickness(6, 1, 6, 1);
            verBadge.Margin = new Thickness(8, 0, 0, 0);
            verBadge.VerticalAlignment = VerticalAlignment.Center;

            TextBlock verTb = new TextBlock();
            verTb.Text = "当前版本 v" + Program.AppVersion;
            verTb.FontSize = 11;
            verTb.FontWeight = FontWeights.SemiBold;
            verTb.Foreground = BadgeTextBrush;
            verBadge.Child = verTb;
            verLine.Children.Add(verBadge);

            aboutLeft.Children.Add(verLine);

            TextBlock aboutSub = new TextBlock();
            aboutSub.Text = "原生 C# / WPF 构建 · 零第三方依赖 · 原子防丢存储";
            aboutSub.FontSize = 11;
            aboutSub.Foreground = SubTextBrush;
            aboutSub.Margin = new Thickness(0, 5, 0, 8);
            aboutLeft.Children.Add(aboutSub);

            StackPanel actionRow = new StackPanel();
            actionRow.Orientation = Orientation.Horizontal;

            Button openDataBtn = CreateFlatButton("打开存档目录", SecondaryBtnBrush, SecondaryBtnHoverBrush, TitleTextBrush);
            openDataBtn.FontSize = 11.5;
            openDataBtn.Padding = new Thickness(8, 4, 8, 4);
            openDataBtn.Click += (s, e) =>
            {
                try { Process.Start("explorer.exe", _controller.DataDirectory); } catch { }
            };
            actionRow.Children.Add(openDataBtn);

            Button githubBtn = CreateFlatButton("GitHub 仓库", AccentBtnBrush, AccentBtnHoverBrush, Brushes.White);
            githubBtn.FontSize = 11.5;
            githubBtn.Padding = new Thickness(10, 4, 10, 4);
            githubBtn.Margin = new Thickness(8, 0, 0, 0);
            githubBtn.Click += (s, e) =>
            {
                try { Process.Start("https://github.com/matteo-gz/PinNote"); } catch { }
            };
            actionRow.Children.Add(githubBtn);

            aboutLeft.Children.Add(actionRow);
            aboutDock.Children.Add(aboutLeft);
            aboutCard.Child = aboutDock;
            body.Children.Add(aboutCard);

            Grid.SetRow(body, 1);
            mainGrid.Children.Add(body);

            root.Child = mainGrid;
            Content = root;
        }

        private static Border CreateSectionCard()
        {
            Border b = new Border();
            b.Background = CardBgBrush;
            b.BorderBrush = BorderLineBrush;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(8);
            b.Padding = new Thickness(12, 10, 12, 10);
            return b;
        }

        private static Button CreateFlatButton(string text, SolidColorBrush normalBg, SolidColorBrush hoverBg, Brush fg)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Foreground = fg;
            btn.Background = normalBg;
            btn.FontSize = 12;
            btn.Padding = new Thickness(10, 5, 10, 5);
            btn.Cursor = Cursors.Hand;
            btn.Focusable = false;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);

            tpl.VisualTree = bd;
            btn.Template = tpl;

            btn.MouseEnter += (s, e) => { btn.Background = hoverBg; };
            btn.MouseLeave += (s, e) => { btn.Background = normalBg; };
            return btn;
        }

        // ================= HOTKEY RECORDING =================

        private void BeginRecording()
        {
            _isRecording = true;
            _controller.PauseHotKeyForRecording();
            _recorderBorder.Focus();
            _recorderBorder.Background = FocusBgBrush;
            _recorderBorder.BorderBrush = FocusBorderBrush;
            _recorderText.Text = "请直接按下新快捷键（Esc 取消）...";
            _recorderText.Foreground = FocusBorderBrush;
            _hotKeyStatusText.Text = "支持 Ctrl / Alt / Shift / Win 组合键，或单按 F1~F12 功能键";
            _hotKeyStatusText.Foreground = SubTextBrush;
        }

        private void CancelRecording()
        {
            _isRecording = false;
            _controller.ResumeHotKeyAfterRecording();
            RefreshHotKeyDisplay();
        }

        private void ApplyNewHotKey(uint mods, uint vk)
        {
            _isRecording = false;
            _pendingMods = mods;
            _pendingVk = vk;
            _controller.UpdateHotKey(mods, vk);
            RefreshHotKeyDisplay();
        }

        private void RefreshHotKeyDisplay()
        {
            _pendingMods = _controller.HotKeyModifiers;
            _pendingVk = _controller.HotKeyVk;

            _recorderBorder.Background = BgBrush;
            _recorderBorder.BorderBrush = BorderLineBrush;
            _recorderText.Text = HotKeyHelper.Format(_pendingMods, _pendingVk);
            _recorderText.Foreground = _pendingVk == 0 ? SubTextBrush : TitleTextBrush;

            if (_pendingVk == 0)
            {
                _hotKeyStatusText.Text = "全局快捷键已禁用（仍可通过右下角托盘图标唤出）";
                _hotKeyStatusText.Foreground = SubTextBrush;
            }
            else if (_controller.IsHotKeyRegistered)
            {
                _hotKeyStatusText.Text = "✓ 快捷键已生效，随时可一键唤醒并聚焦便签";
                _hotKeyStatusText.Foreground = OkTextBrush;
            }
            else
            {
                _hotKeyStatusText.Text = "⚠ 该快捷键已被系统或其他软件占用，请点击输入框换一个组合键";
                _hotKeyStatusText.Foreground = WarnTextBrush;
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isRecording)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Close();
                }
                return;
            }

            e.Handled = true;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
            {
                CancelRecording();
                return;
            }

            if ((key == Key.Back || key == Key.Delete) && Keyboard.Modifiers == ModifierKeys.None)
            {
                ApplyNewHotKey(0u, 0u);
                return;
            }

            if (HotKeyHelper.IsModifierOnlyKey(key))
            {
                // Show live held modifiers while user is still pressing
                uint heldMods = HotKeyHelper.GetCurrentWin32Modifiers();
                if (heldMods != 0)
                {
                    string preview = HotKeyHelper.Format(heldMods, 0x20u);
                    int idx = preview.LastIndexOf("+");
                    if (idx > 0)
                    {
                        _recorderText.Text = preview.Substring(0, idx + 1) + " ...";
                    }
                }
                return;
            }

            uint mods = HotKeyHelper.GetCurrentWin32Modifiers();
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            if (vk == 0u)
            {
                return;
            }

            // Require at least one modifier key unless user pressed F1..F24
            if (mods == 0u && !HotKeyHelper.IsFunctionKey(vk))
            {
                _hotKeyStatusText.Text = "⚠ 普通按键请至少搭配 Ctrl / Alt / Shift / Win 之一（如 Alt + Q）";
                _hotKeyStatusText.Foreground = WarnTextBrush;
                return;
            }

            ApplyNewHotKey(mods, vk);
        }

        // ================= AUTO-START TOGGLE =================

        private void OnAutoStartCheckClicked(object sender, RoutedEventArgs e)
        {
            bool targetState = _autoStartCheckBox.IsChecked == true;
            bool ok = _controller.SetAutoStartEnabled(targetState);
            RefreshAutoStartDisplay();
            if (!ok)
            {
                _autoStartStatusText.Text = "⚠ 无法写入启动项注册表，可能被安全软件拦截";
                _autoStartStatusText.Foreground = WarnTextBrush;
            }
        }

        public void RefreshAutoStartDisplay()
        {
            bool enabled = _controller.IsAutoStartEnabled();
            _autoStartCheckBox.IsChecked = enabled;
            if (enabled)
            {
                _autoStartStatusText.Text = "✓ 已开启开机自启（当前绑定当前运行的 PinNote.exe 路径）";
                _autoStartStatusText.Foreground = OkTextBrush;
            }
            else
            {
                _autoStartStatusText.Text = "当前未开启开机自启，仅在你手动打开时运行";
                _autoStartStatusText.Foreground = SubTextBrush;
            }
        }
    }
}
