using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Enums;
using RetroBar.Utilities;

namespace RetroBar.Controls
{
    /// <summary>
    /// Interaction logic for Toolbar.xaml
    /// </summary>
    public partial class Toolbar : UserControl
    {
        private bool _ignoreNextUpdate;
        private bool _isLoaded;
        private readonly List<ShellFile> _overflowFiles = new();
                private bool _isDraggingChevron;
        private bool _chevronDidDrag;
        private Point _chevronDragStart;
        private int _chevronStartMaxIcons;

        private enum MenuItem : uint
        {
            OpenParentFolder = CommonContextMenuItem.Paste + 1
        }

        public static DependencyProperty PathProperty = DependencyProperty.Register(nameof(Path), typeof(string), typeof(Toolbar), new PropertyMetadata(OnPathChanged));

        public string Path
        {
            get => (string)GetValue(PathProperty);
            set
            {
                SetValue(PathProperty, value);
                SetupFolder(value);
            }
        }

        private static DependencyProperty FolderProperty = DependencyProperty.Register(nameof(Folder), typeof(ShellFolder), typeof(Toolbar));

        public static DependencyProperty HostProperty = DependencyProperty.Register(nameof(Host), typeof(Taskbar), typeof(Toolbar), new PropertyMetadata(HostChangedCallback));

        public Taskbar Host
        {
            get { return (Taskbar)GetValue(HostProperty); }
            set { SetValue(HostProperty, value); }
        }

        public ToolbarDropHandler DropHandler { get; set; }

        private ShellFolder Folder
        {
            get => (ShellFolder)GetValue(FolderProperty);
            set
            {
                SetValue(FolderProperty, value);
                SetItemsSource();
            }
        }

        public Toolbar()
        {
            DropHandler = new ToolbarDropHandler(this);

            InitializeComponent();
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if ((e.PropertyName == nameof(Settings.CombineTaskbarButtons) || (e.PropertyName == nameof(Settings.QuickLaunchMaxIcons) || e.PropertyName == nameof(Settings.UsePinnedTaskbarItems))) && Folder != null)
            {
                Refresh();
                return;
            }

            if (e.PropertyName == nameof(Settings.QuickLaunchOrder))
            {
                if (_ignoreNextUpdate)
                {
                    _ignoreNextUpdate = false;
                    return;
                }

                Refresh();
            }
            else if (e.PropertyName == nameof(Settings.TaskbarScale))
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (Folder == null)
            {
                return;
            }

            ListCollectionView cvs = (ListCollectionView)CollectionViewSource.GetDefaultView(Folder.Files);
            ApplyPinnedDeduplicationFilter(cvs);
            RefreshPinnedUwpItems();
            cvs.Refresh();
        }

        private static string ResolveShortcutTarget(string lnkPath)
        {
            if (string.IsNullOrEmpty(lnkPath) || !lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                return lnkPath;

            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return lnkPath;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                string target = shortcut.TargetPath as string;
                return string.IsNullOrWhiteSpace(target) ? lnkPath : target;
            }
            catch
            {
                return lnkPath;
            }
        }

                private void EnsureOverflowButton()
        {
            // Botao definido diretamente no Toolbar.xaml (OverflowButton)
        }

        private void OverflowButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isDraggingChevron = true;
            _chevronDidDrag = false;
            _chevronDragStart = e.GetPosition(this);
            _chevronStartMaxIcons = Settings.Instance.QuickLaunchMaxIcons > 0
                ? Settings.Instance.QuickLaunchMaxIcons
                : (ToolbarItems.Items.Count > 0 ? ToolbarItems.Items.Count : 1);
            OverflowButton.CaptureMouse();
        }

        private void OverflowButton_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDraggingChevron || e.LeftButton != MouseButtonState.Pressed)
                return;

            var current = e.GetPosition(this);
            double deltaX = current.X - _chevronDragStart.X;

            if (Math.Abs(deltaX) >= 5)
            {
                _chevronDidDrag = true;
                OverflowButton.Cursor = Cursors.SizeWE;

                int iconStep = (int)Math.Round(deltaX / 24.0);
                int totalAvailable = ToolbarItems.Items.Count + _overflowFiles.Count;
                int newMax = Math.Max(1, Math.Min(totalAvailable, _chevronStartMaxIcons + iconStep));

                if (newMax != Settings.Instance.QuickLaunchMaxIcons)
                {
                    Settings.Instance.QuickLaunchMaxIcons = newMax;
                }
            }
        }

        private void OverflowButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDraggingChevron)
                return;

            _isDraggingChevron = false;
            OverflowButton.ReleaseMouseCapture();
            OverflowButton.Cursor = Cursors.Arrow;

            if (!_chevronDidDrag)
            {
                var menu = new ContextMenu();
                foreach (var sf in _overflowFiles)
                {
                    var item = new System.Windows.Controls.MenuItem
                    {
                        Header = System.IO.Path.GetFileNameWithoutExtension(sf.DisplayName),
                        Icon = sf.SmallIcon != null
                            ? new System.Windows.Controls.Image
                            {
                                Source = sf.SmallIcon,
                                Width = 16,
                                Height = 16
                            }
                            : null
                    };
                    var pathToRun = sf.Path;
                    item.Click += (_, _) => ShellHelper.StartProcess(pathToRun);
                    menu.Items.Add(item);
                }
                if (menu.Items.Count > 0)
                {
                    menu.PlacementTarget = OverflowButton;
                    menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                    menu.IsOpen = true;
                }
            }
        }

        private void ApplyPinnedDeduplicationFilter(ListCollectionView cvs)
        {
            if (cvs == null || Folder == null) return;

            _overflowFiles.Clear();
            int maxIcons = Settings.Instance.QuickLaunchMaxIcons;
            bool combine = Settings.Instance.CombineTaskbarButtons;

            var allowedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int visibleCount = 0;

            foreach (var obj in Folder.Files)
            {
                if (obj is ShellFile sf)
                {
                    if (combine)
                    {
                        string target = ResolveShortcutTarget(sf.Path);
                        if (!seenTargets.Add(target))
                            continue;
                    }

                    if (maxIcons > 0 && visibleCount >= maxIcons)
                    {
                        _overflowFiles.Add(sf);
                        continue;
                    }

                    allowedPaths.Add(sf.Path);
                    visibleCount++;
                }
            }

            if (!combine && maxIcons <= 0)
            {
                cvs.Filter = null;
            }
            else
            {
                cvs.Filter = obj => obj is not ShellFile sf || allowedPaths.Contains(sf.Path);
            }

            EnsureOverflowButton();
            if (OverflowButton != null)
            {
                OverflowButton.Visibility = _overflowFiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void FolderFiles_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (Folder == null)
                return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Folder == null)
                    return;

                ListCollectionView cvs = (ListCollectionView)CollectionViewSource.GetDefaultView(Folder.Files);
                ApplyPinnedDeduplicationFilter(cvs);
            RefreshPinnedUwpItems();
                cvs.Refresh();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

                private void RefreshPinnedUwpItems()
        {
            if (PinnedUwpItems == null)
                return;

            if (!Settings.Instance.UsePinnedTaskbarItems)
            {
                PinnedUwpItems.ItemsSource = null;
                PinnedUwpItems.Visibility = Visibility.Collapsed;
                return;
            }

            var apps = PinnedUwpHelper.GetPinnedUwpApps(32);
            PinnedUwpItems.ItemsSource = apps;
            PinnedUwpItems.Visibility = apps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void PinnedUwpButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string launchPath && !string.IsNullOrWhiteSpace(launchPath))
            {
                ShellHelper.StartProcess(launchPath);
            }
        }

        private void SetupFolder(string path)
        {
            if (Folder?.Files is INotifyCollectionChanged oldCollection)
            {
                oldCollection.CollectionChanged -= FolderFiles_CollectionChanged;
            }
            Folder?.Dispose();
            Folder = new ShellFolder(Environment.ExpandEnvironmentVariables(path), IntPtr.Zero, true);
        }

        private void UnloadFolder()
        {
            if (Folder?.Files is INotifyCollectionChanged oldCollection)
            {
                oldCollection.CollectionChanged -= FolderFiles_CollectionChanged;
            }
            Folder?.Dispose();
            Folder = null;
        }

        private void SetItemsSource()
        {
            if (Folder != null)
            {
                ToolbarItems.ItemsSource = Folder.Files;
                ListCollectionView cvs = (ListCollectionView)CollectionViewSource.GetDefaultView(Folder.Files);
                cvs.CustomSort = new ToolbarSorter(this);
                ApplyPinnedDeduplicationFilter(cvs);
            RefreshPinnedUwpItems();

                if (Folder.Files is INotifyCollectionChanged newCollection)
                {
                    newCollection.CollectionChanged -= FolderFiles_CollectionChanged;
                    newCollection.CollectionChanged += FolderFiles_CollectionChanged;
                }
            }
        }

        public void SaveItemOrder()
        {
            List<string> itemPaths = new List<string>();

            foreach (ShellFile file in ((ListCollectionView)CollectionViewSource.GetDefaultView(Folder.Files)).OfType<ShellFile>())
            {
                itemPaths.Add(file.Path);
            }

            foreach (ShellFile file in _overflowFiles)
            {
                if (!itemPaths.Contains(file.Path))
                {
                    itemPaths.Add(file.Path);
                }
            }

            // small optimization, only other toolbars with this folder need to reload when the setting is saved.
            _ignoreNextUpdate = true;

            Settings.Instance.QuickLaunchOrder = itemPaths;
        }
        public void AddToSource(StringCollection filesToAdd)
        {
            string sourcePath = Environment.ExpandEnvironmentVariables(Path);

            foreach (string itemPath in filesToAdd)
            {
                // Create shortcut to each dragged file
                try
                {
                    string destinationFileName = System.IO.Path.GetFileNameWithoutExtension(itemPath);
                    string destinationPath = System.IO.Path.Combine(sourcePath, destinationFileName + ".lnk");
                    int dupCount = 0;

                    while (ShellHelper.Exists(destinationPath))
                    {
                        dupCount++;

                        destinationPath = System.IO.Path.Combine(sourcePath, $"{destinationFileName} ({dupCount}).lnk");
                    }

                    ShellLinkHelper.CreateAndSave(itemPath, destinationPath);
                }
                catch (Exception e)
                {
                    ShellLogger.Error($"Toolbar: Unable to save shortcut to {itemPath}", e);
                }
            }
        }

        #region Events
        private static void OnPathChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is Toolbar toolbar)
            {
                toolbar.SetupFolder((string)e.NewValue);
            }
        }

        private void ToolbarIcon_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ToolbarButton icon = sender as ToolbarButton;
            if (icon == null)
            {
                return;
            }

            Mouse.Capture(null);
            ShellFile file = icon.DataContext as ShellFile;

            if (file == null || string.IsNullOrWhiteSpace(file.Path))
            {
                return;
            }

            if (InvokeContextMenu(file, false))
            {
                e.Handled = true;
            }
        }

        private void ToolbarIcon_OnPreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            ToolbarButton icon = sender as ToolbarButton;
            if (icon == null)
            {
                return;
            }
            
            ShellFile file = icon.DataContext as ShellFile;

            if (InvokeContextMenu(file, true))
            {
                e.Handled = true;
            }
        }

        private void UserControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is bool visible)
            {
                if (visible)
                {
                    if (Folder != null)
                    {
                        return;
                    }

                    SetupFolder(Path);
                }
                else
                {
                    UnloadFolder();
                }
            }
        }

        private void Toolbar_TaskbarHotkeyPressed(object sender, HotkeyManager.TaskbarHotkeyEventArgs e)
        {
            if (Settings.Instance.WinNumHotkeysAction == WinNumHotkeysOption.InvokeQuickLaunch && Host.Screen.Primary)
            {
                try
                {
                    ListCollectionView items = (ListCollectionView)CollectionViewSource.GetDefaultView(Folder.Files);

                    bool exists = items.MoveCurrentToPosition(e.index);
                    
                    if (exists) InvokeContextMenu((ShellFile)items.CurrentItem, false);

                }
                catch (ArgumentOutOfRangeException) { }
            }
        }
        #endregion

        #region Context menu
        private ShellMenuCommandBuilder GetFileCommandBuilder(ShellFile file)
        {
            if (file == null)
            {
                return new ShellMenuCommandBuilder();
            }

            ShellMenuCommandBuilder builder = new ShellMenuCommandBuilder();

            builder.AddSeparator();
            builder.AddCommand(new ShellMenuCommand
            {
                Flags = MFT.BYCOMMAND,
                Label = (string)FindResource("open_folder"),
                UID = (uint)MenuItem.OpenParentFolder
            });

            return builder;
        }

        private bool InvokeContextMenu(ShellFile file, bool isInteractive)
        {
            if (file == null)
            {
                return false;
            }
            
            var _ = new ShellItemContextMenu(new ShellItem[] { file }, Folder, IntPtr.Zero, HandleFileAction, isInteractive, false, new ShellMenuCommandBuilder(), GetFileCommandBuilder(file));
            return true;
        }

        private bool HandleFileAction(string action, ShellItem[] items, bool allFolders)
        {
            if (action == ((uint)MenuItem.OpenParentFolder).ToString())
            {
                ShellHelper.StartProcess(Folder.Path);
                return true;
            }

            return false;
        }
        #endregion

        private void Initialize()
        {
            if (!_isLoaded && Host != null)
            {
                Settings.Instance.PropertyChanged += Settings_PropertyChanged;
                Host.hotkeyManager.TaskbarHotkeyPressed += Toolbar_TaskbarHotkeyPressed;

                _isLoaded = true;
            }
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            Initialize();
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            Settings.Instance.PropertyChanged -= Settings_PropertyChanged;
            if (Host != null)
            {
                Host.hotkeyManager.TaskbarHotkeyPressed -= Toolbar_TaskbarHotkeyPressed;
            }

            _isLoaded = false;
        }

        private static void HostChangedCallback(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is Toolbar toolbar && e.OldValue == null && e.NewValue != null)
            {
                toolbar.Initialize();
            }
        }
    }
}




