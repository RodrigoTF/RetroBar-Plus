using System.Windows.Media.Animation;
using GongSolutions.Wpf.DragDrop;
using ManagedShell.AppBar;
using ManagedShell.WindowsTasks;
using ManagedShell.Common.Helpers;
using RetroBar.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RetroBar.Controls
{
    public partial class TaskList : UserControl, IDropTarget
    {
        private bool isLoaded;
        private bool isScrollable;
        private bool isRefreshing;
        private double DefaultButtonWidth;
        private double MinButtonWidth;
        private double TaskButtonLeftMargin;
        private double TaskButtonRightMargin;
        private ICollectionView taskbarItems;

        public static DependencyProperty ButtonWidthProperty = DependencyProperty.Register(nameof(ButtonWidth), typeof(double), typeof(TaskList), new PropertyMetadata(new double()));

        public double ButtonWidth
        {
            get { return (double)GetValue(ButtonWidthProperty); }
            set { SetValue(ButtonWidthProperty, value); }
        }

        public static DependencyProperty ButtonsPerRowProperty = DependencyProperty.Register(nameof(ButtonsPerRow), typeof(int), typeof(TaskList), new PropertyMetadata(0));

        public int ButtonsPerRow
        {
            get { return (int)GetValue(ButtonsPerRowProperty); }
            set { SetValue(ButtonsPerRowProperty, value); }
        }

        public static DependencyProperty ExtraWidthCountProperty = DependencyProperty.Register(nameof(ExtraWidthCount), typeof(int), typeof(TaskList), new PropertyMetadata(0));

        public int ExtraWidthCount
        {
            get { return (int)GetValue(ExtraWidthCountProperty); }
            set { SetValue(ExtraWidthCountProperty, value); }
        }

        public static DependencyProperty TasksProperty = DependencyProperty.Register(nameof(Tasks), typeof(Tasks), typeof(TaskList), new PropertyMetadata(TasksChangedCallback));

        public Tasks Tasks
        {
            get { return (Tasks)GetValue(TasksProperty); }
            set { SetValue(TasksProperty, value); }
        }

        public static DependencyProperty HostProperty = DependencyProperty.Register(nameof(Host), typeof(Taskbar), typeof(TaskList), new PropertyMetadata(TasksChangedCallback));

        public Taskbar Host
        {
            get { return (Taskbar)GetValue(HostProperty); }
            set { SetValue(HostProperty, value); }
        }

        public TaskList()
        {
            InitializeComponent();
        }

        public static string GetGroupKey(ApplicationWindow window)
        {
            if (window == null) return string.Empty;
            if (!string.IsNullOrEmpty(window.AppUserModelID))
                return window.AppUserModelID.ToLowerInvariant();
            if (!string.IsNullOrEmpty(window.WinFileName))
                return window.WinFileName.ToLowerInvariant();
            return window.Title ?? window.Handle.ToString();
        }

        public List<ApplicationWindow> GetGroupWindows(ApplicationWindow reference)
        {
            if (reference == null || Tasks?.GroupedWindows == null)
                return new List<ApplicationWindow>();

            string key = GetGroupKey(reference);
            var list = new List<ApplicationWindow>();

            foreach (var item in Tasks.GroupedWindows)
            {
                if (item is ApplicationWindow w && w.ShowInTaskbar && IsAllowedOnMonitor(w) && GetGroupKey(w) == key)
                {
                    list.Add(w);
                }
            }

            return list;
        }

        private bool IsAllowedOnMonitor(ApplicationWindow window)
        {
            if (!Settings.Instance.ShowMultiMon || Settings.Instance.MultiMonMode == MultiMonOption.AllTaskbars)
                return true;

            if (Settings.Instance.MultiMonMode == MultiMonOption.SameAsWindowAndPrimary && Host.Screen.Primary)
                return true;

            IntPtr hMonitor = window.HMonitor;
            if (Host.Screen.Primary && !Host.windowManager.IsValidHMonitor(hMonitor))
                return true;

            return hMonitor == Host.Screen.HMonitor;
        }

        private void SetStyles()
        {
            DefaultButtonWidth = Application.Current.FindResource("TaskButtonWidth") as double? ?? 0;
            MinButtonWidth = Application.Current.FindResource("TaskButtonMinWidth") as double? ?? 0;
            Thickness buttonMargin;

            if (Settings.Instance.Edge == AppBarEdge.Left || Settings.Instance.Edge == AppBarEdge.Right)
                buttonMargin = Application.Current.FindResource("TaskButtonVerticalMargin") as Thickness? ?? new Thickness();
            else
                buttonMargin = Application.Current.FindResource("TaskButtonMargin") as Thickness? ?? new Thickness();

            TaskButtonLeftMargin = buttonMargin.Left;
            TaskButtonRightMargin = buttonMargin.Right;
        }

        private void TaskList_OnLoaded(object sender, RoutedEventArgs e)
        {
            SetStyles();
            SetTasksCollection();
        }

        private void SetTasksCollection()
        {
            if (!isLoaded && Tasks != null && Host != null)
            {
                taskbarItems = Tasks.CreateGroupedWindowsCollection();
                if (taskbarItems != null)
                {
                    taskbarItems.CollectionChanged += GroupedWindows_CollectionChanged;
                    taskbarItems.Filter = Tasks_Filter;
                }

                TasksList.ItemsSource = taskbarItems;

                Settings.Instance.PropertyChanged += Settings_PropertyChanged;
                Host.hotkeyManager.TaskbarHotkeyPressed += TaskList_TaskbarHotkeyPressed;

                isLoaded = true;
            }
        }

        private static void TasksChangedCallback(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is TaskList taskList && e.OldValue == null && e.NewValue != null)
            {
                taskList.SetTasksCollection();
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.MultiMonMode))
            {
                taskbarItems?.Refresh();
            }
            else if ((e.PropertyName == nameof(Settings.CombineTaskbarButtons) || e.PropertyName == "CombineTaskbarButtons"))
            {
                taskbarItems?.Refresh();
                SetTaskButtonWidth();
            }
            else if (e.PropertyName == nameof(Settings.ShowMultiMon))
            {
                if (Settings.Instance.MultiMonMode != MultiMonOption.AllTaskbars)
                {
                    taskbarItems?.Refresh();
                }
            }
        }

        private void TaskList_TaskbarHotkeyPressed(object sender, HotkeyManager.TaskbarHotkeyEventArgs e)
        {
            if (Settings.Instance.WinNumHotkeysAction == WinNumHotkeysOption.SwitchTasks && Host.Screen.Primary)
            {
                try
                {
                    bool exists = taskbarItems.MoveCurrentToPosition(e.index);
                    if (exists)
                    {
                        ApplicationWindow window = taskbarItems.CurrentItem as ApplicationWindow;
                        if (e.isShiftPressed)
                        {
                            ShellHelper.StartProcess(window.IsUWP ? "appx:" + window.AppUserModelID : window.WinFileName);
                        }
                        else
                        {
                            if (window.State == ApplicationWindow.WindowState.Active && window.CanMinimize)
                                window.Minimize();
                            else
                                window.BringToFront();
                        }
                    }
                }
                catch (ArgumentOutOfRangeException) { }
            }
        }

        private bool Tasks_Filter(object obj)
        {
            if (obj is ApplicationWindow window)
            {
                if (!window.ShowInTaskbar || !IsAllowedOnMonitor(window))
                    return false;

                if (!Settings.Instance.CombineTaskbarButtons)
                    return true;

                string key = GetGroupKey(window);
                foreach (var item in Tasks.GroupedWindows)
                {
                    if (item is ApplicationWindow other && other.ShowInTaskbar && IsAllowedOnMonitor(other))
                    {
                        if (GetGroupKey(other) == key)
                        {
                            return other.Handle == window.Handle;
                        }
                    }
                }
            }

            return true;
        }

        private void TaskList_OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (taskbarItems != null)
            {
                taskbarItems.CollectionChanged -= GroupedWindows_CollectionChanged;
                taskbarItems.Filter = null;
            }

            if (Host != null)
                Host.hotkeyManager.TaskbarHotkeyPressed -= TaskList_TaskbarHotkeyPressed;

            Settings.Instance.PropertyChanged -= Settings_PropertyChanged;
            isLoaded = false;
        }

        private void GroupedWindows_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (!isRefreshing && taskbarItems != null)
            {
                isRefreshing = true;
                try
                {
                    taskbarItems.Refresh();
                }
                finally
                {
                    isRefreshing = false;
                }
            }
            SetTaskButtonWidth();
        }

        private void TaskList_OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            SetTaskButtonWidth();
        }

        private void SetTaskButtonWidth()
        {
            if (Host is null) return;

            if (Settings.Instance.Edge == AppBarEdge.Left || Settings.Instance.Edge == AppBarEdge.Right)
            {
                ExtraWidthCount = 0;
                ButtonWidth = ActualWidth;
                SetScrollable(true);
                return;
            }

            int rows = Host.Rows;
            int taskCount = TasksList.Items.Count;
            TasksList.AlternationCount = taskCount;

            double margin = TaskButtonLeftMargin + TaskButtonRightMargin;
            ButtonsPerRow = Math.Max(1, (int)Math.Ceiling((double)taskCount / rows));
            double maxWidth = TasksList.ActualWidth / ButtonsPerRow;
            double defaultWidth = DefaultButtonWidth + margin;
            double minWidth = MinButtonWidth + margin;

            if (maxWidth > defaultWidth)
            {
                ExtraWidthCount = 0;
                ButtonWidth = defaultWidth;
                SetScrollable(false);
            }
            else if (maxWidth < minWidth)
            {
                ExtraWidthCount = 0;
                ButtonWidth = Math.Ceiling(defaultWidth / 2);
                SetScrollable(true);
            }
            else
            {
                double baseWidth = Math.Floor(maxWidth);
                ButtonWidth = baseWidth;
                ExtraWidthCount = (int)Math.Floor(TasksList.ActualWidth) - (int)baseWidth * ButtonsPerRow;
                SetScrollable(false);
            }
        }

        private void SetScrollable(bool canScroll)
        {
            if (canScroll == isScrollable) return;
            TasksScrollViewer.VerticalScrollBarVisibility = canScroll ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            isScrollable = canScroll;
        }

        private void TasksScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!isScrollable && Settings.Instance.TaskWheelAction == TaskWheelActionOption.DoNothing)
                e.Handled = true;
        }
    
        private DateTime _lastSwapTime = DateTime.MinValue;
        private object _lastTargetItem;

        private void AnimateButtonSlide(FrameworkElement element, double fromX)
        {
            if (element == null || Math.Abs(fromX) < 2)
                return;

            var transform = element.RenderTransform as System.Windows.Media.TranslateTransform;
            if (transform == null)
            {
                transform = new System.Windows.Media.TranslateTransform();
                element.RenderTransform = transform;
            }

            var anim = new DoubleAnimation
            {
                From = fromX,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            transform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
        }

        private void MoveWindowInList(ManagedShell.WindowsTasks.ApplicationWindow sourceWindow, ManagedShell.WindowsTasks.ApplicationWindow targetWindow, bool fromDragOver = false)
        {
            if (ReferenceEquals(sourceWindow, targetWindow))
                return;

            if (fromDragOver)
            {
                if (ReferenceEquals(_lastTargetItem, targetWindow) && (DateTime.UtcNow - _lastSwapTime).TotalMilliseconds < 280)
                    return;

                if ((DateTime.UtcNow - _lastSwapTime).TotalMilliseconds < 180)
                    return;
            }

            if (Tasks?.GroupedWindows?.SourceCollection is not System.Collections.IList sourceList)
                return;

            int oldIndex = sourceList.IndexOf(sourceWindow);
            int targetIndex = sourceList.IndexOf(targetWindow);

            if (oldIndex < 0 || targetIndex < 0 || oldIndex == targetIndex)
                return;

            _lastSwapTime = DateTime.UtcNow;
            _lastTargetItem = targetWindow;

            var oldPositions = new System.Collections.Generic.Dictionary<object, double>();
            foreach (var item in TasksList.Items)
            {
                if (TasksList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container)
                {
                    var pt = container.TranslatePoint(new Point(0, 0), TasksList);
                    oldPositions[item] = pt.X;
                }
            }

            var moveMethod = sourceList.GetType().GetMethod("Move", new[] { typeof(int), typeof(int) });
            if (moveMethod != null)
            {
                moveMethod.Invoke(sourceList, new object[] { oldIndex, targetIndex });
            }
            else
            {
                sourceList.RemoveAt(oldIndex);
                sourceList.Insert(targetIndex, sourceWindow);
                taskbarItems?.Refresh();
            }

            SetTaskButtonWidth();

            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                foreach (var kvp in oldPositions)
                {
                    if (TasksList.ItemContainerGenerator.ContainerFromItem(kvp.Key) is FrameworkElement container)
                    {
                        var newPt = container.TranslatePoint(new Point(0, 0), TasksList);
                        double deltaX = kvp.Value - newPt.X;
                        if (Math.Abs(deltaX) > 2)
                        {
                            AnimateButtonSlide(container, deltaX);
                        }
                    }
                }
            }));
        }

        void IDropTarget.DragOver(IDropInfo dropInfo)
        {
            if (dropInfo.Data is ManagedShell.WindowsTasks.ApplicationWindow sourceWindow &&
                dropInfo.TargetItem is ManagedShell.WindowsTasks.ApplicationWindow targetWindow)
            {
                dropInfo.DropTargetAdorner = null;
                dropInfo.Effects = DragDropEffects.Move;

                if (ReferenceEquals(sourceWindow, targetWindow))
                    return;

                // Só troca quando o cursor passar da metade (50%) do botão alvo
                if (dropInfo.VisualTargetItem is FrameworkElement targetEl && targetEl.ActualWidth > 0 &&
                    Tasks?.GroupedWindows?.SourceCollection is System.Collections.IList sourceList)
                {
                    int oldIndex = sourceList.IndexOf(sourceWindow);
                    int targetIndex = sourceList.IndexOf(targetWindow);
                    Point posInTarget = dropInfo.DropPosition;
                    double targetCenterX = targetEl.TranslatePoint(new Point(targetEl.ActualWidth / 2.0, 0), dropInfo.VisualTarget).X;

                    if (oldIndex < targetIndex && posInTarget.X < targetCenterX)
                        return; // Arrastando pra direita: ainda não passou do meio do vizinho

                    if (oldIndex > targetIndex && posInTarget.X > targetCenterX)
                        return; // Arrastando pra esquerda: ainda não passou do meio do vizinho
                }

                MoveWindowInList(sourceWindow, targetWindow, fromDragOver: true);
            }
        }

        void IDropTarget.Drop(IDropInfo dropInfo)
        {
            _lastTargetItem = null;
        }
}
}









