using System;
using System.ComponentModel;
using System.IO;

namespace LightTune.Models
{
    public class TrackItem : INotifyPropertyChanged
    {
        private bool _isCurrent;
        private bool _isSelected;

        public event PropertyChangedEventHandler PropertyChanged;

        public int Id { get; set; }
        public int Index { get; set; }
        public string FilePath { get; set; }
        public string Title { get; set; }
        public double DurationSeconds { get; set; }

        public string DisplayDuration
        {
            get
            {
                if (DurationSeconds <= 0) return "--:--";
                int total = (int)Math.Round(DurationSeconds);
                return (total / 60) + ":" + (total % 60).ToString("00");
            }
        }

        public string Folder => string.IsNullOrEmpty(FilePath) ? string.Empty : Path.GetDirectoryName(FilePath);

        public bool IsCurrent
        {
            get => _isCurrent;
            set
            {
                if (_isCurrent == value) return;
                _isCurrent = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCurrent)));
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public void Refresh()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayDuration)));
        }
    }
}
