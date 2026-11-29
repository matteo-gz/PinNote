using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace PinNote
{
    [DataContract]
    public sealed class TodoItemData
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        [DataMember(Order = 2)]
        public string Text { get; set; }

        [DataMember(Order = 3)]
        public bool IsDone { get; set; }

        [DataMember(Order = 4)]
        public long CreatedTicks { get; set; }

        public TodoItemData()
        {
            Id = Guid.NewGuid().ToString("N");
            Text = string.Empty;
            IsDone = false;
            CreatedTicks = DateTime.UtcNow.Ticks;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            if (string.IsNullOrEmpty(Id))
            {
                Id = Guid.NewGuid().ToString("N");
            }
            if (Text == null)
            {
                Text = string.Empty;
            }
        }
    }

    [DataContract]
    public sealed class NoteData
    {
        [DataMember(Order = 1)]
        public string Id { get; set; }

        // 0 = Todo Checklist Mode, 1 = Free Memo Mode
        [DataMember(Order = 2)]
        public int Mode { get; set; }

        // 0 = Warm Yellow, 1 = Mint Green, 2 = Sky Blue, 3 = Obsidian Dark
        [DataMember(Order = 3)]
        public int ThemeIndex { get; set; }

        [DataMember(Order = 4)]
        public bool IsPinned { get; set; }

        // 0 = 100%, 1 = 75%, 2 = 50%, 3 = 25%
        [DataMember(Order = 5)]
        public int OpacityLevel { get; set; }

        [DataMember(Order = 6)]
        public double FontSize { get; set; }

        [DataMember(Order = 7)]
        public bool HasPosition { get; set; }

        [DataMember(Order = 8)]
        public double Left { get; set; }

        [DataMember(Order = 9)]
        public double Top { get; set; }

        [DataMember(Order = 10)]
        public double Width { get; set; }

        [DataMember(Order = 11)]
        public double Height { get; set; }

        [DataMember(Order = 12)]
        public bool IsHidden { get; set; }

        [DataMember(Order = 13)]
        public string FreeText { get; set; }

        [DataMember(Order = 14)]
        public List<TodoItemData> Todos { get; set; }

        public NoteData()
        {
            Id = Guid.NewGuid().ToString("N");
            Mode = 0;
            ThemeIndex = 0;
            IsPinned = true;
            OpacityLevel = 0;
            FontSize = 14.5;
            HasPosition = false;
            Width = 342;
            Height = 360;
            IsHidden = false;
            FreeText = string.Empty;
            Todos = new List<TodoItemData>();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            Sanitize();
        }

        public void Sanitize()
        {
            if (string.IsNullOrEmpty(Id))
            {
                Id = Guid.NewGuid().ToString("N");
            }
            if (Mode < 0 || Mode > 1)
            {
                Mode = 0;
            }
            if (ThemeIndex < 0 || ThemeIndex > 3)
            {
                ThemeIndex = 0;
            }
            if (OpacityLevel < 0 || OpacityLevel > 3)
            {
                OpacityLevel = 0;
            }
            if (double.IsNaN(FontSize) || double.IsInfinity(FontSize) || FontSize < 11.0 || FontSize > 26.0)
            {
                FontSize = 14.5;
            }
            if (double.IsNaN(Width) || double.IsInfinity(Width) || Width < 302.0)
            {
                Width = 342.0;
            }
            if (double.IsNaN(Height) || double.IsInfinity(Height) || Height < 200.0)
            {
                Height = 340.0;
            }
            if (double.IsNaN(Left) || double.IsInfinity(Left) || double.IsNaN(Top) || double.IsInfinity(Top))
            {
                HasPosition = false;
                Left = 0;
                Top = 0;
            }
            if (FreeText == null)
            {
                FreeText = string.Empty;
            }
            if (Todos == null)
            {
                Todos = new List<TodoItemData>();
            }
        }

        public bool HasAnyContent()
        {
            if (!string.IsNullOrWhiteSpace(FreeText))
            {
                return true;
            }
            if (Todos != null && Todos.Count > 0)
            {
                return true;
            }
            return false;
        }
    }

    [DataContract]
    public sealed class AppStateData
    {
        [DataMember(Order = 1)]
        public int Version { get; set; }

        [DataMember(Order = 2)]
        public uint HotKeyModifiers { get; set; }

        [DataMember(Order = 3)]
        public uint HotKeyVk { get; set; }

        [DataMember(Order = 4)]
        public List<NoteData> Notes { get; set; }

        public AppStateData()
        {
            Version = 1;
            // Default: Ctrl (0x0002) + Alt (0x0001) + S (0x53)
            HotKeyModifiers = 0x0002u | 0x0001u;
            HotKeyVk = 0x53u;
            Notes = new List<NoteData>();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            Sanitize();
        }

        public void Sanitize()
        {
            if (Version <= 0)
            {
                Version = 1;
            }
            if (HotKeyModifiers == 0 || HotKeyVk == 0)
            {
                HotKeyModifiers = 0x0002u | 0x0001u;
                HotKeyVk = 0x53u;
            }
            if (Notes == null)
            {
                Notes = new List<NoteData>();
            }
            for (int i = Notes.Count - 1; i >= 0; i--)
            {
                if (Notes[i] == null)
                {
                    Notes.RemoveAt(i);
                }
                else
                {
                    Notes[i].Sanitize();
                }
            }

            // Enforce single-window design: non-destructively merge any extra legacy notes into Notes[0]
            if (Notes.Count > 1)
            {
                NoteData primary = Notes[0];
                for (int i = 1; i < Notes.Count; i++)
                {
                    NoteData extra = Notes[i];
                    if (extra.Todos != null && extra.Todos.Count > 0)
                    {
                        primary.Todos.AddRange(extra.Todos);
                    }
                    if (!string.IsNullOrWhiteSpace(extra.FreeText) && extra.FreeText != primary.FreeText)
                    {
                        primary.FreeText = string.IsNullOrWhiteSpace(primary.FreeText)
                            ? extra.FreeText
                            : (primary.FreeText.TrimEnd() + "\r\n\r\n" + extra.FreeText.Trim());
                    }
                }
                Notes.RemoveRange(1, Notes.Count - 1);
            }
        }
    }
}
