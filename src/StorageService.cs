using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Threading;

namespace PinNote
{
    public sealed class StorageService
    {
        private readonly string _dataDir;
        private readonly string _mainPath;
        private readonly string _tmpPath;
        private readonly string _bakPath;
        private readonly object _ioLock = new object();
        private readonly DispatcherTimer _debounceTimer;

        private AppStateData _currentState;
        private bool _isDirty;

        public string DataDirectory
        {
            get { return _dataDir; }
        }

        public StorageService(Dispatcher dispatcher)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string portableMarker = Path.Combine(baseDir, "portable.flag");
            if (File.Exists(portableMarker))
            {
                _dataDir = Path.Combine(baseDir, "data");
            }
            else
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                _dataDir = Path.Combine(localAppData, "PinNote");
            }

            _mainPath = Path.Combine(_dataDir, "notes.json");
            _tmpPath = Path.Combine(_dataDir, "notes.json.tmp");
            _bakPath = Path.Combine(_dataDir, "notes.json.bak");

            _debounceTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, OnDebounceTick, dispatcher);
            _debounceTimer.Stop();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            // Stop immediately so zero CPU is used while idle
            _debounceTimer.Stop();
            FlushImmediate();
        }

        public AppStateData LoadOrInitialize()
        {
            lock (_ioLock)
            {
                EnsureDirectory();

                AppStateData loaded = TryReadFile(_mainPath);
                if (loaded == null)
                {
                    // Self-healing fallback to backup file if main file was missing or corrupted
                    loaded = TryReadFile(_bakPath);
                    if (loaded != null)
                    {
                        // Immediately mark dirty so the corrupted main file is repaired on disk right away
                        _isDirty = true;
                    }
                }

                if (loaded == null)
                {
                    loaded = CreateDefaultState();
                    _currentState = loaded;
                    _isDirty = true;
                    SaveInternal(_currentState);
                    _isDirty = false;
                }
                else
                {
                    loaded.Sanitize();
                    if (loaded.Notes.Count == 0)
                    {
                        loaded.Notes.Add(CreateWelcomeNote());
                        _isDirty = true;
                    }
                    _currentState = loaded;
                    if (_isDirty)
                    {
                        SaveInternal(_currentState);
                        _isDirty = false;
                    }
                }

                return _currentState;
            }
        }

        public void RequestSave(AppStateData state)
        {
            if (state == null)
            {
                return;
            }
            _currentState = state;
            _isDirty = true;
            // Reset 300ms debounce window
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        public void FlushImmediate()
        {
            _debounceTimer.Stop();
            lock (_ioLock)
            {
                if (!_isDirty || _currentState == null)
                {
                    return;
                }
                if (SaveInternal(_currentState))
                {
                    _isDirty = false;
                }
            }
        }

        private bool SaveInternal(AppStateData state)
        {
            try
            {
                EnsureDirectory();

                byte[] payload;
                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppStateData));
                    serializer.WriteObject(ms, state);
                    payload = ms.ToArray();
                }

                if (payload == null || payload.Length == 0)
                {
                    return false;
                }

                // Step 1: Write completely to .tmp and flush OS buffers to physical disk
                using (FileStream fs = new FileStream(_tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(payload, 0, payload.Length);
                    fs.Flush(true);
                }

                // Step 2: Atomically swap .tmp -> main and preserve previous good main -> .bak
                if (File.Exists(_mainPath))
                {
                    try
                    {
                        File.Replace(_tmpPath, _mainPath, _bakPath, true);
                    }
                    catch
                    {
                        File.Copy(_mainPath, _bakPath, true);
                        File.Copy(_tmpPath, _mainPath, true);
                        File.Delete(_tmpPath);
                    }
                }
                else
                {
                    File.Move(_tmpPath, _mainPath);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static AppStateData TryReadFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes == null || bytes.Length == 0)
                {
                    return null;
                }
                // Quick sanity check that file starts with JSON object
                int idx = 0;
                // Skip UTF-8 BOM if present
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                {
                    idx = 3;
                }
                while (idx < bytes.Length && (bytes[idx] == ' ' || bytes[idx] == '\t' || bytes[idx] == '\r' || bytes[idx] == '\n'))
                {
                    idx++;
                }
                if (idx >= bytes.Length || bytes[idx] != (byte)'{')
                {
                    return null;
                }

                using (MemoryStream ms = new MemoryStream(bytes, idx, bytes.Length - idx))
                {
                    DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppStateData));
                    AppStateData result = serializer.ReadObject(ms) as AppStateData;
                    if (result != null)
                    {
                        result.Sanitize();
                    }
                    return result;
                }
            }
            catch
            {
                return null;
            }
        }

        private void EnsureDirectory()
        {
            if (!Directory.Exists(_dataDir))
            {
                Directory.CreateDirectory(_dataDir);
            }
        }

        private static AppStateData CreateDefaultState()
        {
            AppStateData state = new AppStateData();
            state.Notes.Add(CreateWelcomeNote());
            return state;
        }

        public static NoteData CreateWelcomeNote()
        {
            NoteData note = new NoteData();
            note.IsPinned = true;
            note.ThemeIndex = 0;
            note.Mode = 0;

            TodoItemData item1 = new TodoItemData();
            item1.Text = "在上方输入要做的事，按回车立即钉住";
            item1.IsDone = false;

            TodoItemData item2 = new TodoItemData();
            item2.Text = "点右上角齿轮可自定义唤醒快捷键、开机自启与查看版本";
            item2.IsDone = false;

            note.Todos.Add(item1);
            note.Todos.Add(item2);
            note.FreeText = "这里可以随手记草稿、电话或临时备忘（Ctrl + 滚轮可缩放字号）。";
            return note;
        }
    }
}
