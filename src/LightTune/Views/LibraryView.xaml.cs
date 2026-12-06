using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LightTune.Localization;
using LightTune.Models;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune.Views
{
    public partial class LibraryView : UserControl
    {
        public LibraryView()
        {
            InitializeComponent();
            DataContextChanged += LibraryView_DataContextChanged;
        }

        private void LibraryView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is MainViewModel oldVm) oldVm.PropertyChanged -= Vm_PropertyChanged;
            if (e.NewValue is MainViewModel vm) vm.PropertyChanged += Vm_PropertyChanged;
        }

        private void Vm_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.CurrentTrack))
                ScrollCurrentTrackIntoView();
        }

        /// <summary>当前播放曲目不在可视区域内时，把曲目列表滚动到它所在的位置。</summary>
        private void ScrollCurrentTrackIntoView()
        {
            if (!(DataContext is MainViewModel vm)) return;
            TrackItem track = vm.CurrentTrack;
            if (track == null) return;

            ListBox list = LandscapeTracks.IsVisible ? LandscapeTracks
                : PortraitTracks.IsVisible ? PortraitTracks : null;
            if (list == null || !list.Items.Contains(track)) return;
            if (IsItemFullyVisible(list, track)) return;

            list.ScrollIntoView(track);
        }

        private static bool IsItemFullyVisible(ListBox list, object item)
        {
            if (!(list.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container)) return false;
            if (container.ActualWidth <= 0 || container.ActualHeight <= 0) return false;
            ScrollViewer viewer = FindScrollViewer(list);
            if (viewer == null) return false;

            try
            {
                Rect bounds = container.TransformToVisual(viewer)
                    .TransformBounds(new Rect(0, 0, container.ActualWidth, container.ActualHeight));
                Rect viewport = new Rect(0, 0, viewer.ViewportWidth, viewer.ViewportHeight);
                return viewport.Contains(bounds);
            }
            catch
            {
                return false;
            }
        }

        private void Track_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            var track = FindTrack(e.OriginalSource as DependencyObject);
            if (track == null) return;

            RippleService.ShowAt(this, e);
            if (DataContext is MainViewModel vm) vm.PlayTrackCommand.Execute(track);
            e.Handled = true;
        }

        /// <summary>双击歌单：先切换到该歌单，再立刻播放其中第一首曲目。</summary>
        private void Playlist_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null || vm.IsCreatingPlaylist) return;

            var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            var playlist = container?.DataContext as PlaylistItem
                           ?? (sender as ListBox)?.SelectedItem as PlaylistItem;
            if (playlist == null) return;

            RippleService.ShowAt(this, e);
            vm.OpenAndPlayPlaylist(playlist);
            e.Handled = true;
        }

        private static TrackItem FindTrack(DependencyObject node)
        {
            while (node != null)
            {
                if (node is FrameworkElement element && element.DataContext is TrackItem track) return track;
                node = VisualTreeHelper.GetParent(node) as DependencyObject ?? LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private void PortraitPlaylists_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            var viewer = FindScrollViewer(PortraitPlaylists);
            if (viewer == null || viewer.ScrollableWidth <= 0) return;

            viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset - e.Delta);
            e.Handled = true;
        }

        private const string TrackDragFormat = "LightTune.Track";
        private Point _dragOrigin;
        private bool _dragPending;
        private PlaylistItem _dropTarget;

        private void Tracks_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragOrigin = e.GetPosition(this);
            _dragPending = true;
        }

        private void Tracks_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _dragPending = false;
        }

        private void Tracks_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragPending || e.LeftButton != MouseButtonState.Pressed) return;

            Point position = e.GetPosition(this);
            if (Math.Abs(position.X - _dragOrigin.X) < 4 && Math.Abs(position.Y - _dragOrigin.Y) < 4) return;
            _dragPending = false;

            TrackItem track = FindTrack(e.OriginalSource as DependencyObject);
            if (track == null && DataContext is MainViewModel vm) track = vm.SelectedTrack;
            if (track == null) return;

            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(TrackDragFormat, track), DragDropEffects.Copy);
        }

        private void Library_DragOver(object sender, DragEventArgs e)
        {
            if (!(DataContext is MainViewModel)) return;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                SetDropTarget(null);
                e.Handled = true;
                return;
            }

            if (e.Data.GetDataPresent(TrackDragFormat))
            {
                PlaylistItem playlist = FindPlaylistUnderPointer(e);
                SetDropTarget(playlist);
                e.Effects = playlist != null ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            }
        }

        private void Library_Drop(object sender, DragEventArgs e)
        {
            if (!(DataContext is MainViewModel vm)) return;
            e.Handled = true;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                vm.AddFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
                SetDropTarget(null);
                return;
            }

            if (e.Data.GetDataPresent(TrackDragFormat))
            {
                TrackItem track = e.Data.GetData(TrackDragFormat) as TrackItem;
                PlaylistItem playlist = FindPlaylistUnderPointer(e);
                if (track != null && playlist != null) vm.AddTrackToPlaylist(track, playlist);
                SetDropTarget(null);
            }
        }

        private void Library_DragLeave(object sender, DragEventArgs e)
        {
            SetDropTarget(null);
        }

        private PlaylistItem FindPlaylistUnderPointer(DragEventArgs e)
        {
            // 不再用 VisualTreeHelper.HitTest：横屏侧栏的装饰分隔 Border 会先命中，
            // 沿视觉树向上找不到 ListBoxItem，导致横屏拖放目标始终为 null。
            // 改为直接按两个歌单 ListBox 的可见容器矩形定位，虚拟化未生成的项自动跳过。
            ListBox[] lists = { LandscapePlaylists, PortraitPlaylists };
            foreach (var list in lists)
            {
                if (list == null || !list.IsVisible) continue;
                Point inside = e.GetPosition(list);
                if (inside.X < 0 || inside.Y < 0 || inside.X > list.ActualWidth || inside.Y > list.ActualHeight) continue;

                for (int i = 0; i < list.Items.Count; i++)
                {
                    var container = list.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;
                    if (container == null || !container.IsVisible) continue;
                    Point local = e.GetPosition(container);
                    if (local.X < 0 || local.Y < 0 || local.X > container.ActualWidth || local.Y > container.ActualHeight) continue;
                    if (container.DataContext is PlaylistItem playlist) return playlist;
                }
            }
            return null;
        }

        private void SetDropTarget(PlaylistItem playlist)
        {
            if (ReferenceEquals(_dropTarget, playlist)) return;
            if (_dropTarget != null) _dropTarget.IsDropTarget = false;
            _dropTarget = playlist;
            if (_dropTarget != null) _dropTarget.IsDropTarget = true;
        }

        #region 右键菜单：歌单列表 / 歌单项 / 歌曲项

        /// <summary>
        /// 统一在 UserControl 根上拦截右键，按命中元素决定菜单内容。
        /// 菜单每次新建实例，避免 ContextMenu 作为共享资源时的逻辑父级冲突。
        /// </summary>
        private void Library_PreviewRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null || vm.IsCreatingPlaylist)
            {
                e.Handled = true;
                return;
            }

            var source = e.OriginalSource as DependencyObject;
            var container = FindAncestor<ListBoxItem>(source);
            var list = container != null ? FindAncestor<ListBox>(container) : FindAncestor<ListBox>(source);
            if (list == null)
            {
                // 横屏侧栏的「歌单」标题不在 ListBox 内，但同样属于歌单列表区域。
                if (!IsInsideNamed(source, LandscapePlaylistPane)) return;
                var paneMenu = BuildNewPlaylistMenu(vm);
                paneMenu.PlacementTarget = LandscapePlaylistPane;
                paneMenu.Placement = PlacementMode.MousePoint;
                paneMenu.IsOpen = true;
                e.Handled = true;
                return;
            }

            bool isPlaylistList = ReferenceEquals(list, LandscapePlaylists) || ReferenceEquals(list, PortraitPlaylists);
            ContextMenu menu = null;
            if (isPlaylistList)
            {
                var playlist = container?.DataContext as PlaylistItem;
                menu = playlist == null ? BuildNewPlaylistMenu(vm) : BuildPlaylistMenu(vm, playlist);
            }
            else
            {
                var track = container?.DataContext as TrackItem;
                if (track != null)
                {
                    // 右键同时选中该项，使用与单击一致的行底色，让用户明确操作对象。
                    vm.SelectedTrack = track;
                    menu = BuildTrackMenu(vm, track);
                }
            }

            if (menu != null)
            {
                menu.PlacementTarget = list;
                menu.Placement = PlacementMode.MousePoint;
                menu.IsOpen = true;
            }
            e.Handled = true;
        }

        private static T FindAncestor<T>(DependencyObject node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T match) return match;
                node = VisualTreeHelper.GetParent(node) as DependencyObject ?? LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private static bool IsInsideNamed(DependencyObject node, DependencyObject ancestor)
        {
            while (node != null)
            {
                if (ReferenceEquals(node, ancestor)) return true;
                node = VisualTreeHelper.GetParent(node) as DependencyObject ?? LogicalTreeHelper.GetParent(node);
            }
            return false;
        }

        private ContextMenu BuildNewPlaylistMenu(MainViewModel vm)
        {
            var menu = new ContextMenu();
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxNewPlaylist,
                () => vm.OpenNewPlaylistCommand.Execute(null)));
            return menu;
        }

        private ContextMenu BuildPlaylistMenu(MainViewModel vm, PlaylistItem playlist)
        {
            var menu = new ContextMenu();
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxAddSongs, () => AddSongsTo(vm, playlist)));
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxAddFolder, () => AddFolderTo(vm, playlist)));
            menu.Items.Add(new Separator());
            // 所有歌单（包括默认曲库）都允许清空和删除。
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxClearPlaylist,
                () => vm.ClearPlaylist(playlist)));
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxDeletePlaylist,
                () => vm.DeletePlaylist(playlist)));
            return menu;
        }

        private ContextMenu BuildTrackMenu(MainViewModel vm, TrackItem track)
        {
            var menu = new ContextMenu();
            menu.Items.Add(BuildTrackSubmenu(Strings.Instance.CtxAddToOther, vm, track, vm.AddTrackToPlaylist));
            menu.Items.Add(BuildTrackSubmenu(Strings.Instance.CtxMoveToOther, vm, track, vm.MoveTrackToPlaylist));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeMenuItem(Strings.Instance.CtxRemoveFromList,
                () => vm.RemoveTrackFromLibrary(track)));
            return menu;
        }

        /// <summary>「添加至 / 移动至其他歌单」共用子菜单，跳过当前歌单。</summary>
        private static MenuItem BuildTrackSubmenu(string header, MainViewModel vm, TrackItem track,
            Action<TrackItem, PlaylistItem> action)
        {
            var root = new MenuItem { Header = header };
            // 手动创建的 MenuItem 未必经过 PrepareContainer，显式在悬停时展开子菜单更可靠。
            root.MouseEnter += (s, e) => root.IsSubmenuOpen = true;

            int current = vm.PlaylistIndex;
            int count = 0;
            for (int i = 0; i < vm.Playlists.Count; i++)
            {
                PlaylistItem playlist = vm.Playlists[i];
                if (i == current) continue;
                PlaylistItem target = playlist;
                root.Items.Add(MakeMenuItem(target.DisplayName, () => action(track, target)));
                count++;
            }
            if (count == 0)
                root.Items.Add(MakeMenuItem(Strings.Instance.NoOtherPlaylist, null, false));
            return root;
        }

        private static MenuItem MakeMenuItem(string header, Action onClick, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            if (onClick != null) item.Click += (s, e) => onClick();
            return item;
        }

        private void AddSongsTo(MainViewModel vm, PlaylistItem playlist)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = Strings.Instance.AddSongsTitle,
                Filter = "Audio files|*.mp3;*.wav;*.aac;*.m4a;*.flac;*.ape|All files|*.*",
                Multiselect = true,
                CheckFileExists = true
            };
            if (dialog.ShowDialog() == true)
                vm.AddFilesToPlaylist(dialog.FileNames, playlist);
        }

        private void AddFolderTo(MainViewModel vm, PlaylistItem playlist)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = Strings.Instance.AddFolderTitle,
                ShowNewFolderButton = false
            })
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    vm.AddFilesToPlaylist(new[] { dialog.SelectedPath }, playlist);
            }
        }

        #endregion

        #region 新建歌单浮层

        private void NewPlaylistOverlay_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (NewPlaylistOverlay.Visibility != Visibility.Visible) return;

            // 右键菜单关闭时会把焦点抢回去，延迟到输入优先级再聚焦，保证用户直接打字即可。
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (NewPlaylistOverlay.Visibility != Visibility.Visible) return;
                NewPlaylistNameBox.Focus();
                NewPlaylistNameBox.SelectAll();
            }), DispatcherPriority.Input);
        }

        private void NewPlaylistBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
        {
            (DataContext as MainViewModel)?.CancelNewPlaylistCommand.Execute(null);
            e.Handled = true;
        }

        private void NewPlaylistNameBox_KeyDown(object sender, KeyEventArgs e)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null) return;
            if (e.Key == Key.Enter)
            {
                vm.ConfirmNewPlaylistCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                vm.CancelNewPlaylistCommand.Execute(null);
                e.Handled = true;
            }
        }

        #endregion

        private static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            if (root is ScrollViewer viewer) return viewer;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
                if (found != null) return found;
            }
            return null;
        }
    }
}
