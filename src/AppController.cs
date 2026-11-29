using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace PinNote
{
    public sealed class AppController : IDisposable
    {
        private const int HotKeyId = 0x504E; // 'PN'
        private const string AutoRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoRunValueName = "PinNote";

        private readonly Application _app;
        private readonly StorageService _storage;
        private readonly uint _activateBroadcastMsg;
        private readonly List<NoteWindow> _windows = new List<NoteWindow>();

        private AppStateData _state;
        private NoteWindow _lastActiveWindow;
        private SettingsWindow _settingsWindow;
        private HwndSource _messageSink;
        private bool _hotKeyRegistered;
        private bool _hotKeyPausedForRecording;
        private bool _shownHideBalloonOnce;
        private bool _disposed;

        private Icon _trayDrawingIcon;
        private System.Windows.Media.ImageSource _wpfWindowIcon;
        private WinForms.NotifyIcon _notifyIcon;
        private WinForms.ContextMenuStrip _trayMenu;
        private WinForms.ToolStripMenuItem _miAutoStart;
        private WinForms.ToolStripMenuItem _miSettings;

        public uint HotKeyModifiers
        {
            get { return _state != null ? _state.HotKeyModifiers : HotKeyHelper.DefaultModifiers; }
        }

        public uint HotKeyVk
        {
            get { return _state != null ? _state.HotKeyVk : HotKeyHelper.DefaultVk; }
        }

        public bool IsHotKeyRegistered
        {
            get { return _hotKeyRegistered; }
        }

        public string DataDirectory
        {
            get { return _storage.DataDirectory; }
        }

        public AppController(Application app, uint activateBroadcastMsg)
        {
            _app = app;
            _activateBroadcastMsg = activateBroadcastMsg;
            _storage = new StorageService(app.Dispatcher);
        }

        public void Initialize()
        {
            InitializeIcons();
            _state = _storage.LoadOrInitialize();

            // If user had enabled Auto-Start previously and moved PinNote.exe, keep registry path synced automatically
            if (IsAutoStartEnabled())
            {
                SetAutoStartEnabled(true);
            }

            CreateHiddenMessageSink();
            RegisterConfiguredHotKey();
            InitializeTrayIcon();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            _app.SessionEnding += OnSessionEnding;

            // Create windows for all stored notes
            bool anyVisible = false;
            for (int i = 0; i < _state.Notes.Count; i++)
            {
                NoteData noteData = _state.Notes[i];
                NoteWindow win = CreateWindowForNote(noteData, i);
                if (!noteData.IsHidden)
                {
                    win.Show();
                    anyVisible = true;
                }
            }

            // If every single note was hidden on previous exit, unhide the first one on explicit launch so user sees feedback
            if (!anyVisible && _windows.Count > 0)
            {
                _windows[0].ShowAndFocusInput();
                SaveState(true);
            }
            else if (_windows.Count > 0)
            {
                _lastActiveWindow = _windows[0];
            }
        }

        private string GetFormattedCurrentHotKey()
        {
            if (_state == null)
            {
                return HotKeyHelper.Format(HotKeyHelper.DefaultModifiers, HotKeyHelper.DefaultVk);
            }
            return HotKeyHelper.Format(_state.HotKeyModifiers, _state.HotKeyVk);
        }

        private NoteWindow CreateWindowForNote(NoteData data, int cascadeIndex)
        {
            NoteWindow win = new NoteWindow(
                data,
                cascadeIndex,
                _wpfWindowIcon,
                GetFormattedCurrentHotKey,
                OnNoteStateChanged,
                CreateNewNoteInteractive,
                OpenSettingsWindow,
                DeleteNoteInteractive,
                OnNoteHiddenToTray);

            win.Activated += (s, e) => { _lastActiveWindow = win; };
            _windows.Add(win);
            return win;
        }

        private void OnNoteStateChanged(bool immediate)
        {
            SaveState(immediate);
        }

        private void SaveState(bool immediate)
        {
            if (_state == null)
            {
                return;
            }
            if (immediate)
            {
                _storage.RequestSave(_state);
                _storage.FlushImmediate();
            }
            else
            {
                _storage.RequestSave(_state);
            }
        }

        public void OpenSettingsWindow()
        {
            if (_settingsWindow != null)
            {
                if (_settingsWindow.WindowState == WindowState.Minimized)
                {
                    _settingsWindow.WindowState = WindowState.Normal;
                }
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(this, _wpfWindowIcon);
            _settingsWindow.Closed += (s, e) => { _settingsWindow = null; };
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        public void CreateNewNoteInteractive()
        {
            NoteData note = new NoteData();
            note.IsPinned = true;
            if (_lastActiveWindow != null)
            {
                note.ThemeIndex = (_lastActiveWindow.Data.ThemeIndex + 1) % ThemePalette.All.Length;
                note.FontSize = _lastActiveWindow.Data.FontSize;
            }

            _state.Notes.Add(note);
            NoteWindow win = CreateWindowForNote(note, _windows.Count - 1);

            if (_lastActiveWindow != null && _lastActiveWindow.IsVisible)
            {
                win.Left = _lastActiveWindow.Left + 28;
                win.Top = _lastActiveWindow.Top + 28;
                note.Left = win.Left;
                note.Top = win.Top;
                note.HasPosition = true;
                win.EnsureVisibleOnScreen(_windows.Count - 1);
            }

            win.ShowAndFocusInput();
            _lastActiveWindow = win;
            SaveState(true);
        }

        private void DeleteNoteInteractive(NoteWindow target)
        {
            if (target == null)
            {
                return;
            }

            if (target.Data.HasAnyContent())
            {
                MessageBoxResult res = MessageBox.Show(
                    target,
                    "确定要删除这张便签吗？其中的待办与文字将被清空。",
                    "PinNote 删除确认",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question,
                    MessageBoxResult.Cancel);

                if (res != MessageBoxResult.OK)
                {
                    return;
                }
            }

            if (_windows.Count <= 1)
            {
                target.Data.Todos.Clear();
                target.Data.FreeText = string.Empty;
                int theme = target.Data.ThemeIndex;
                double left = target.Left;
                double top = target.Top;
                double width = target.Width;
                double height = target.Height;

                _windows.Remove(target);
                _state.Notes.Remove(target.Data);
                target.ForceCloseWindow();

                NoteData fresh = new NoteData();
                fresh.ThemeIndex = theme;
                fresh.Left = left;
                fresh.Top = top;
                fresh.Width = width;
                fresh.Height = height;
                fresh.HasPosition = true;
                fresh.IsPinned = true;

                _state.Notes.Add(fresh);
                NoteWindow freshWin = CreateWindowForNote(fresh, 0);
                freshWin.ShowAndFocusInput();
                _lastActiveWindow = freshWin;
                SaveState(true);
                return;
            }

            _windows.Remove(target);
            _state.Notes.Remove(target.Data);
            if (_lastActiveWindow == target)
            {
                _lastActiveWindow = _windows.Count > 0 ? _windows[_windows.Count - 1] : null;
            }
            target.ForceCloseWindow();
            SaveState(true);
        }

        private void OnNoteHiddenToTray(NoteWindow hiddenWin)
        {
            bool anyStillVisible = false;
            for (int i = 0; i < _windows.Count; i++)
            {
                if (_windows[i].IsVisible)
                {
                    anyStillVisible = true;
                    break;
                }
            }

            if (!anyStillVisible && !_shownHideBalloonOnce && _notifyIcon != null)
            {
                _shownHideBalloonOnce = true;
                string hkText = GetFormattedCurrentHotKey();
                string msg = hkText == "未启用"
                    ? "内容已安全保存。单击右下角托盘图标可随时唤出。"
                    : string.Format("内容已安全保存。按 {0} 或单击托盘图标可随时唤出。", hkText);

                _notifyIcon.ShowBalloonTip(
                    2000,
                    "PinNote 已收起到托盘",
                    msg,
                    WinForms.ToolTipIcon.None);
            }
        }

        public void ActivateAndFocusPrimaryNote()
        {
            if (_windows.Count == 0)
            {
                CreateNewNoteInteractive();
                return;
            }

            bool anyUnhidden = false;
            for (int i = 0; i < _windows.Count; i++)
            {
                if (!_windows[i].Data.IsHidden)
                {
                    anyUnhidden = true;
                    break;
                }
            }

            for (int i = 0; i < _windows.Count; i++)
            {
                NoteWindow w = _windows[i];
                if (!anyUnhidden || !w.Data.IsHidden)
                {
                    w.EnsureVisibleOnScreen(i);
                    w.ShowWithoutStealingFocus();
                }
            }

            NoteWindow focusTarget = _lastActiveWindow;
            if (focusTarget == null || !focusTarget.IsVisible)
            {
                focusTarget = _windows[0];
            }

            focusTarget.ShowAndFocusInput();
            SaveState(true);
        }

        private void ShowAllNotes()
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                _windows[i].EnsureVisibleOnScreen(i);
                _windows[i].ShowWithoutStealingFocus();
            }
            if (_windows.Count > 0)
            {
                NoteWindow target = _lastActiveWindow ?? _windows[0];
                target.ShowAndFocusInput();
            }
            SaveState(true);
        }

        private void HideAllNotes()
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                _windows[i].Data.IsHidden = true;
                _windows[i].Hide();
            }
            SaveState(true);
        }

        private void ResetAllPositionsToMainScreen()
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                _windows[i].PlaceAtDefaultSpot(i);
                _windows[i].ShowWithoutStealingFocus();
            }
            if (_windows.Count > 0)
            {
                _windows[0].ShowAndFocusInput();
            }
            SaveState(true);
        }

        // ================= WIN32 MESSAGE SINK & GLOBAL HOTKEY =================

        private void CreateHiddenMessageSink()
        {
            HwndSourceParameters p = new HwndSourceParameters("PinNoteMessageSink");
            p.Width = 0;
            p.Height = 0;
            p.PositionX = -10000;
            p.PositionY = -10000;
            p.WindowStyle = 0;
            p.ExtendedWindowStyle = NativeMethods.WS_EX_TOOLWINDOW;
            p.ParentWindow = IntPtr.Zero;

            _messageSink = new HwndSource(p);
            _messageSink.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotKeyId)
            {
                handled = true;
                if (!_hotKeyPausedForRecording)
                {
                    ActivateAndFocusPrimaryNote();
                }
                return IntPtr.Zero;
            }

            if (_activateBroadcastMsg != 0 && (uint)msg == _activateBroadcastMsg)
            {
                handled = true;
                ActivateAndFocusPrimaryNote();
                return IntPtr.Zero;
            }

            return IntPtr.Zero;
        }

        public void PauseHotKeyForRecording()
        {
            _hotKeyPausedForRecording = true;
            UnregisterCurrentHotKey();
        }

        public void ResumeHotKeyAfterRecording()
        {
            if (!_hotKeyPausedForRecording)
            {
                return;
            }
            _hotKeyPausedForRecording = false;
            RegisterConfiguredHotKey();
        }

        private void RegisterConfiguredHotKey()
        {
            UnregisterCurrentHotKey();
            if (_messageSink == null || _state == null)
            {
                return;
            }
            if (_state.HotKeyVk == 0u)
            {
                return;
            }

            uint mods = _state.HotKeyModifiers | NativeMethods.MOD_NOREPEAT;
            _hotKeyRegistered = NativeMethods.RegisterHotKey(_messageSink.Handle, HotKeyId, mods, _state.HotKeyVk);
            if (!_hotKeyRegistered)
            {
                _hotKeyRegistered = NativeMethods.RegisterHotKey(_messageSink.Handle, HotKeyId, _state.HotKeyModifiers, _state.HotKeyVk);
            }
        }

        private void UnregisterCurrentHotKey()
        {
            if (_hotKeyRegistered && _messageSink != null && _messageSink.Handle != IntPtr.Zero)
            {
                NativeMethods.UnregisterHotKey(_messageSink.Handle, HotKeyId);
            }
            _hotKeyRegistered = false;
        }

        public void UpdateHotKey(uint modifiers, uint vk)
        {
            _hotKeyPausedForRecording = false;
            _state.HotKeyModifiers = modifiers;
            _state.HotKeyVk = vk;
            RegisterConfiguredHotKey();
            UpdateTrayTooltipAndMenu();

            for (int i = 0; i < _windows.Count; i++)
            {
                _windows[i].RefreshDynamicLabels();
            }

            SaveState(true);
        }

        // ================= TRAY ICON & AUTO-START =================

        private void InitializeIcons()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath))
                {
                    _trayDrawingIcon = Icon.ExtractAssociatedIcon(exePath);
                }
            }
            catch
            {
                _trayDrawingIcon = null;
            }

            if (_trayDrawingIcon == null)
            {
                _trayDrawingIcon = CreateFallbackPinIcon();
            }

            try
            {
                _wpfWindowIcon = Imaging.CreateBitmapSourceFromHIcon(
                    _trayDrawingIcon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                _wpfWindowIcon.Freeze();
            }
            catch
            {
                _wpfWindowIcon = null;
            }
        }

        private static Icon CreateFallbackPinIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (SolidBrush noteBrush = new SolidBrush(Color.FromArgb(255, 255, 228, 105)))
                    using (Pen borderPen = new Pen(Color.FromArgb(255, 198, 152, 20), 2f))
                    {
                        g.FillRectangle(noteBrush, 4, 5, 24, 24);
                        g.DrawRectangle(borderPen, 4, 5, 24, 24);
                    }

                    using (SolidBrush pinBrush = new SolidBrush(Color.FromArgb(255, 220, 58, 48)))
                    {
                        g.FillEllipse(pinBrush, 12, 2, 8, 8);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private void InitializeTrayIcon()
        {
            _trayMenu = new WinForms.ContextMenuStrip();
            _trayMenu.Font = new Font("Microsoft YaHei UI", 9f);

            WinForms.ToolStripMenuItem miShow = new WinForms.ToolStripMenuItem("显示并聚焦便签");
            miShow.Font = new Font(_trayMenu.Font, System.Drawing.FontStyle.Bold);
            miShow.Click += (s, e) => ActivateAndFocusPrimaryNote();

            WinForms.ToolStripMenuItem miNew = new WinForms.ToolStripMenuItem("新建便签 (+)");
            miNew.Click += (s, e) => CreateNewNoteInteractive();

            WinForms.ToolStripMenuItem miShowAll = new WinForms.ToolStripMenuItem("全部显示");
            miShowAll.Click += (s, e) => ShowAllNotes();

            WinForms.ToolStripMenuItem miHideAll = new WinForms.ToolStripMenuItem("全部收起");
            miHideAll.Click += (s, e) => HideAllNotes();

            WinForms.ToolStripMenuItem miResetPos = new WinForms.ToolStripMenuItem("找回便签（重置回主屏右上角）");
            miResetPos.Click += (s, e) => ResetAllPositionsToMainScreen();

            _miSettings = new WinForms.ToolStripMenuItem();
            _miSettings.Click += (s, e) => OpenSettingsWindow();

            _miAutoStart = new WinForms.ToolStripMenuItem("开机自动启动");
            _miAutoStart.Click += (s, e) =>
            {
                SetAutoStartEnabled(!IsAutoStartEnabled());
                if (_settingsWindow != null)
                {
                    _settingsWindow.RefreshAutoStartDisplay();
                }
            };

            WinForms.ToolStripMenuItem miOpenDataDir = new WinForms.ToolStripMenuItem("打开数据存档目录");
            miOpenDataDir.Click += (s, e) =>
            {
                try { Process.Start("explorer.exe", _storage.DataDirectory); } catch { }
            };

            WinForms.ToolStripMenuItem miVersionInfo = new WinForms.ToolStripMenuItem(string.Format("当前版本：PinNote v{0}", Program.AppVersion));
            miVersionInfo.Click += (s, e) => OpenSettingsWindow();

            WinForms.ToolStripMenuItem miExit = new WinForms.ToolStripMenuItem("彻底退出 PinNote");
            miExit.Click += (s, e) => ExitApplication();

            _trayMenu.Opening += (s, e) =>
            {
                _miAutoStart.Checked = IsAutoStartEnabled();
                _miSettings.Text = string.Format("设置快捷键与自启 ({0})...", GetFormattedCurrentHotKey());
            };

            _trayMenu.Items.Add(miShow);
            _trayMenu.Items.Add(miNew);
            _trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            _trayMenu.Items.Add(miShowAll);
            _trayMenu.Items.Add(miHideAll);
            _trayMenu.Items.Add(miResetPos);
            _trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            _trayMenu.Items.Add(_miSettings);
            _trayMenu.Items.Add(_miAutoStart);
            _trayMenu.Items.Add(miOpenDataDir);
            _trayMenu.Items.Add(miVersionInfo);
            _trayMenu.Items.Add(new WinForms.ToolStripSeparator());
            _trayMenu.Items.Add(miExit);

            _notifyIcon = new WinForms.NotifyIcon();
            _notifyIcon.Icon = _trayDrawingIcon;
            _notifyIcon.ContextMenuStrip = _trayMenu;
            _notifyIcon.Visible = true;
            _notifyIcon.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    ActivateAndFocusPrimaryNote();
                }
            };

            UpdateTrayTooltipAndMenu();
        }

        private void UpdateTrayTooltipAndMenu()
        {
            if (_notifyIcon == null)
            {
                return;
            }
            string hk = GetFormattedCurrentHotKey();
            string tip = string.Format("PinNote v{0} ({1})", Program.AppVersion, hk);
            if (tip.Length >= 63)
            {
                tip = tip.Substring(0, 62);
            }
            _notifyIcon.Text = tip;
        }

        public bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoRunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AutoRunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public bool SetAutoStartEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoRunKeyPath, true))
                {
                    if (key == null) return false;
                    if (!enable)
                    {
                        key.DeleteValue(AutoRunValueName, false);
                    }
                    else
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AutoRunValueName, "\"" + exePath + "\"");
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        // ================= SYSTEM EVENTS & CLEAN SHUTDOWN =================

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                if (_windows[i].IsVisible)
                {
                    _windows[i].EnsureVisibleOnScreen(i);
                }
            }
        }

        private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            _storage.FlushImmediate();
        }

        public void ExitApplication()
        {
            Dispose();
            _app.Shutdown(0);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _app.SessionEnding -= OnSessionEnding;

            _storage.FlushImmediate();
            UnregisterCurrentHotKey();

            if (_settingsWindow != null)
            {
                try { _settingsWindow.Close(); } catch { }
                _settingsWindow = null;
            }

            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_trayDrawingIcon != null)
            {
                _trayDrawingIcon.Dispose();
                _trayDrawingIcon = null;
            }

            for (int i = _windows.Count - 1; i >= 0; i--)
            {
                try { _windows[i].ForceCloseWindow(); } catch { }
            }
            _windows.Clear();

            if (_messageSink != null)
            {
                _messageSink.Dispose();
                _messageSink = null;
            }
        }
    }
}
