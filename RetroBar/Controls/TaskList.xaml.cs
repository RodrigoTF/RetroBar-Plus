using System.Windows.Media.Animation;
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
    public partial class TaskList : UserControl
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
                TasksList.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(TasksList_PreviewMouseLeftButtonDown), true);
                TasksList.AddHandler(UIElement.PreviewMouseMoveEvent, new MouseEventHandler(TasksList_PreviewMouseMove), true);
                TasksList.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(TasksList_PreviewMouseLeftButtonUp), true);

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
    
        private FrameworkElement _draggedContainer;
        private ManagedShell.WindowsTasks.ApplicationWindow _draggedWindow;
        private Point _dragStartPoint;
        private bool _isDragging;
        private double _dragOriginOffsetX;

        private FrameworkElement FindContainerAtPoint(Point ptInList, out ManagedShell.WindowsTasks.ApplicationWindow win)
        {
            win = null;
            foreach (var item in TasksList.Items)
            {
                if (item is not ManagedShell.WindowsTasks.ApplicationWindow appWin)
                    continue;
                if (TasksList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container)
                {
                    double left = container.TranslatePoint(new Point(0, 0), TasksList).X;
                    double right = left + container.ActualWidth;
                    if (ptInList.X >= left && ptInList.X <= right)
                    {
                        win = appWin;
                        return container;
                    }
                }
            }
            return null;
        }

        private void TasksList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = false;
            _draggedContainer = null;
            _draggedWindow = null;
            _dragOriginOffsetX = 0;

            Point pt = e.GetPosition(TasksList);
            var container = FindContainerAtPoint(pt, out var win);
            if (container != null && win != null)
            {
                _draggedContainer = container;
                _draggedWindow = win;
                _dragStartPoint = pt;
            }
        }

                private void TasksList_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_draggedContainer == null || _draggedWindow == null || e.LeftButton != MouseButtonState.Pressed)
                return;

            Point currentPt = e.GetPosition(TasksList);
            double deltaX = currentPt.X - _dragStartPoint.X;

            if (!_isDragging)
            {
                if (Math.Abs(deltaX) < 8)
                    return;

                _isDragging = true;
                Panel.SetZIndex(_draggedContainer, 999);
                TasksList.CaptureMouse();
            }

            // Revalida após Mouse.Capture caso LostMouseCapture tenha disparado
            var draggedContainer = _draggedContainer;
            var draggedWindow = _draggedWindow;
            if (draggedContainer == null || draggedWindow == null)
                return;

            // Move o botão arrastado pixel por pixel na horizontal junto com o mouse
            var transform = draggedContainer.RenderTransform as System.Windows.Media.TranslateTransform;
            if (transform == null)
            {
                transform = new System.Windows.Media.TranslateTransform();
                draggedContainer.RenderTransform = transform;
            }
            transform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            transform.X = deltaX - _dragOriginOffsetX;

            if (Tasks?.GroupedWindows?.SourceCollection is not System.Collections.IList sourceList)
                return;

            double draggedCenterX = draggedContainer.TranslatePoint(new Point(draggedContainer.ActualWidth / 2.0, 0), TasksList).X;
            int oldIndex = sourceList.IndexOf(draggedWindow);
            if (oldIndex < 0)
                return;

            foreach (var item in TasksList.Items)
            {
                if (ReferenceEquals(item, draggedWindow) || item is not ManagedShell.WindowsTasks.ApplicationWindow targetWin)
                    continue;

                if (TasksList.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement targetContainer)
                    continue;

                double targetLeft = targetContainer.TranslatePoint(new Point(0, 0), TasksList).X;
                double targetCenterX = targetLeft + (targetContainer.ActualWidth / 2.0);
                int targetIndex = sourceList.IndexOf(targetWin);
                if (targetIndex < 0)
                    continue;

                bool crossedRight = oldIndex < targetIndex && draggedCenterX > targetCenterX;
                bool crossedLeft = oldIndex > targetIndex && draggedCenterX < targetCenterX;

                if (crossedRight || crossedLeft)
                {
                    double beforeX = draggedContainer.TranslatePoint(new Point(0, 0), TasksList).X;
                    var moveMethod = sourceList.GetType().GetMethod("Move", new[] { typeof(int), typeof(int) });
                    if (moveMethod != null)
                    {
                        moveMethod.Invoke(sourceList, new object[] { oldIndex, targetIndex });
                    }
                    else
                    {
                        sourceList.RemoveAt(oldIndex);
                        sourceList.Insert(targetIndex, draggedWindow);
                        taskbarItems?.Refresh();
                    }

                    TasksList.UpdateLayout();
                    double afterX = draggedContainer.TranslatePoint(new Point(0, 0), TasksList).X;
                    _dragOriginOffsetX += (afterX - beforeX);
                    transform.X = deltaX - _dragOriginOffsetX;
                    break;
                }
            }
        }

        private void TasksList_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
                return;

            if (_isDragging && _draggedContainer != null)
            {
                Panel.SetZIndex(_draggedContainer, 0);
                var transform = _draggedContainer.RenderTransform as System.Windows.Media.TranslateTransform;
                if (transform != null)
                {
                    var anim = new DoubleAnimation
                    {
                        To = 0,
                        Duration = TimeSpan.FromMilliseconds(120),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    transform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
                }
            }

            _isDragging = false;
            _draggedContainer = null;
            _draggedWindow = null;
            _dragOriginOffsetX = 0;
        }

        private void TasksList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging && _draggedContainer != null)
            {
                Mouse.Capture(null);
                Panel.SetZIndex(_draggedContainer, 0);

                var transform = _draggedContainer.RenderTransform as System.Windows.Media.TranslateTransform;
                if (transform != null)
                {
                    var anim = new DoubleAnimation
                    {
                        To = 0,
                        Duration = TimeSpan.FromMilliseconds(120),
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    transform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
                }
                e.Handled = true;
            }

            _isDragging = false;
            _draggedContainer = null;
            _draggedWindow = null;
            _dragOriginOffsetX = 0;
        }
}
}














