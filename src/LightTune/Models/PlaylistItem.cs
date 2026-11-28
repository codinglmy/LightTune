using System.ComponentModel;
using LightTune.Localization;

namespace LightTune.Models
{
    public class PlaylistItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public int Id { get; set; }
        public string Key { get; set; }
        public string NameZh { get; set; }
        public string NameEn { get; set; }
        private int _itemCount;
        private bool _isDropTarget;

        public int ItemCount
        {
            get => _itemCount;
            set
            {
                if (_itemCount == value) return;
                _itemCount = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemCount)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CountText)));
            }
        }

        public bool IsDropTarget
        {
            get => _isDropTarget;
            set
            {
                if (_isDropTarget == value) return;
                _isDropTarget = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDropTarget)));
            }
        }

        public string DisplayName => Strings.Instance.Lang == "en" ? NameEn : NameZh;

        public void Refresh()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CountText)));
        }

        public string CountText => ItemCount + " " + Strings.Instance.TracksUnit;
    }
}
