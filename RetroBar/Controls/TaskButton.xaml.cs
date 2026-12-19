using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using ManagedShell.WindowsTasks;
using RetroBar.Converters;
using RetroBar.Utilities;

namespace RetroBar.Controls
{
    /// <summary>
    /// Interaction logic for TaskButton.xaml
    /// </summary>
    public partial class TaskButton : UserControl
    {
        public static DependencyProperty HostProperty = DependencyProperty.Register(nameof(Host), typeof(TaskList), typeof(TaskButton));

        public TaskList Host
        {
            get { return (TaskList)GetValue(HostProperty); }
            set { SetValue(HostProperty, value); }
        }

        private ApplicationWindow Window;
        private TaskButtonStyleConverter StyleConverter = new TaskButtonStyleConverter();
        private ApplicationWindow.WindowState PressedWindowState = ApplicationWindow.WindowState.Inactive;

        private DelayedActivationHandler dragHandler;
        private bool _isLoaded;

        public TaskButton()
        {
            InitializeComponent();
            SetStyle();
        }

        private void SetStyle()
        {
            MultiBinding multiBinding = new MultiBinding();
            multiBinding.Converter = StyleConverter;

            multiBinding.Bindings.Add(new Binding { RelativeSource = RelativeSource.Self });
            multiBinding.Bindings.Add(new Binding("State"));

            AppButton.SetBinding(StyleProperty, multiBinding);
        }

        private void ScrollIntoView()
        {
            if (Window == null)
            {
                return;
            }

            if (Window.State == ApplicationWindow.WindowState.Active)
            {
                BringIntoView();
            }
        }

        private void Animate()
        {
            var ease = new SineEase();
            ease.EasingMode = EasingMode.EaseInOut;

            DoubleAnimation animation = new DoubleAnimation();
            animation.From = 0;
            animation.To = Host?.ButtonWidth ?? ActualWidth;
            animation.Duration = new Duration(TimeSpan.FromMilliseconds(250));
            animation.FillBehavior = FillBehavior.Stop;
            animation.EasingFunction = ease;
            Storyboard.SetTarget(animation, this);
            Storyboard.SetTargetProperty(animation, new PropertyPath(WidthProperty));

            Storyboard storyboard = new Storyboard();
            storyboard.Children.Add(animation);
            storyboard.Begin();
        }

        private void TaskButton_OnLoaded(object sender, RoutedEventArgs e)
        {
            Window = DataContext as ApplicationWindow;

            Settings.Instance.PropertyChanged += Settings_PropertyChanged;

            dragHandler = new DelayedActivationHandler(() =>
            {
                Window?.BringToFront();
            });

            if (Window != null)
            {
                Window.GetButtonRect += Window_GetButtonRect;
                Window.PropertyChanged += Window_PropertyChanged;
            }

            if (Settings.Instance.SlideTaskbarButtons && Host?.Host?.Orientation == Orientation.Horizontal)
            {
                Animate();
            }

            _isLoaded = true;
        }

        private void Window_GetButtonRect(ref NativeMethods.ShortRect rect)
        {
            if (Host?.Host?.Screen.Primary != true && Settings.Instance.MultiMonMode != MultiMonOption.SameAsWindow)
            {
                // If there are multiple instances of a button, use the button on the primary display only
                return;
            }

            Point buttonTopLeft = PointToScreen(new Point(0, 0));
            Point buttonBottomRight = PointToScreen(new Point(ActualWidth, ActualHeight));
            rect.Top = (short)buttonTopLeft.Y;
            rect.Left = (short)buttonTopLeft.X;
            rect.Bottom = (short)buttonBottomRight.Y;
            rect.Right = (short)buttonBottomRight.X;
        }

        private void Window_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "State")
            {
                ScrollIntoView();
            }
        }

        private void TaskButton_OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (!_isLoaded)
            {
                return;
            }

            Settings.Instance.PropertyChanged -= Settings_PropertyChanged;
            dragHandler?.Dispose();

            if (Window != null)
            {
                Window.GetButtonRect -= Window_GetButtonRect;
                Window.PropertyChanged -= Window_PropertyChanged;
            }

            _isLoaded = false;
        }

        private void AppButton_OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (Window == null)
            {
                return;
            }

            NativeMethods.WindowShowStyle wss = Window.ShowStyle;
            int ws = Window.WindowStyles;

            // disable window operations depending on current window state. originally tried implementing via bindings but found there is no notification we get regarding maximized state
            MaximizeMenuItem.IsEnabled = wss != NativeMethods.WindowShowStyle.ShowMaximized && (ws & (int)NativeMethods.WindowStyles.WS_MAXIMIZEBOX) != 0;
            MinimizeMenuItem.IsEnabled = wss != NativeMethods.WindowShowStyle.ShowMinimized && Window.CanMinimize;
            if (RestoreMenuItem.IsEnabled = wss != NativeMethods.WindowShowStyle.ShowNormal)
            {
                CloseMenuItem.FontWeight = FontWeights.Normal;
                RestoreMenuItem.FontWeight = FontWeights.Bold;
            }
            if (!RestoreMenuItem.IsEnabled || RestoreMenuItem.IsEnabled && !MaximizeMenuItem.IsEnabled)
            {
                CloseMenuItem.FontWeight = FontWeights.Bold;
                RestoreMenuItem.FontWeight = FontWeights.Normal;
            }
            MoveMenuItem.IsEnabled = wss == NativeMethods.WindowShowStyle.ShowNormal;
            SizeMenuItem.IsEnabled = wss == NativeMethods.WindowShowStyle.ShowNormal && (ws & (int)NativeMethods.WindowStyles.WS_MAXIMIZEBOX) != 0;
        }

        private void CloseMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Close();
        }

        private void EndTaskMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            if (Window != null)
            {
                ForceEndTask();
            }
        }

        private void ForceEndTask()
        {
            try
            {
                if (Window.ProcId.HasValue && Window.ProcId.Value != 0)
                {
                    // Don't kill RetroBar itself - just close the window gracefully
                    int currentProcId = Process.GetCurrentProcess().Id;
                    if (Window.ProcId.Value == currentProcId)
                    {
                        Window?.Close();
                        return;
                    }

                    Process process = Process.GetProcessById((int)Window.ProcId.Value);
                    process.Kill();
                }
            }
            catch (Exception)
            {
                Window?.Close();
            }
        }

        private void RestoreMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Restore();
        }

        private void MoveMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Move();
        }

        private void SizeMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Size();
        }

        private void MinimizeMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Minimize();
        }

        private void MaximizeMenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            Window?.Maximize();
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);

        [DllImport("dwmapi.dll")]
        private static extern int DwmUnregisterThumbnail(IntPtr thumb);

        [DllImport("dwmapi.dll")]
        private static extern int DwmUpdateThumbnailProperties(IntPtr hThumb, ref DWM_THUMBNAIL_PROPERTIES props);

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fSourceClientAreaOnly;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const uint DWM_TNP_RECTDESTINATION = 0x00000001;
        private const uint DWM_TNP_OPACITY = 0x00000004;
        private const uint DWM_TNP_VISIBLE = 0x00000008;
        private const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;

        private Popup _groupPopup;
        private DispatcherTimer _hoverOpenTimer;
        private DispatcherTimer _hoverCloseTimer;
        private ManagedShell.WindowsTasks.ApplicationWindow _lastActiveGroupWindow;
        private ManagedShell.WindowsTasks.ApplicationWindow _pressedActiveGroupWindow;
        private readonly List<IntPtr> _activeThumbs = new List<IntPtr>();

        private void EnsureHoverTimers()
        {
            if (_hoverOpenTimer == null)
            {
                _hoverOpenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                _hoverOpenTimer.Tick += (_, _) =>
                {
                    _hoverOpenTimer.Stop();
                    if (AppButton.IsMouseOver)
                        ShowGroupPopup();
                };
            }

            if (_hoverCloseTimer == null)
            {
                _hoverCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                _hoverCloseTimer.Tick += (_, _) =>
                {
                    _hoverCloseTimer.Stop();
                    if (!AppButton.IsMouseOver && (_groupPopup?.Child?.IsMouseOver != true))
                        CloseGroupPopup();
                };
            }
        }

        private void CloseGroupPopup()
        {
            if (_groupPopup != null)
            {
                _groupPopup.IsOpen = false;
                _groupPopup = null;
            }
            UnregisterAllThumbs();
        }

        private void UnregisterAllThumbs()
        {
            foreach (var thumbId in _activeThumbs)
            {
                DwmUnregisterThumbnail(thumbId);
            }
            _activeThumbs.Clear();
        }

        private void AppButton_OnToolTipOpening(object sender, ToolTipEventArgs e)
        {
            if (Settings.Instance.CombineTaskbarButtons && Window != null && Host != null && Host.GetGroupWindows(Window).Count > 1)
            {
                // Impede o ToolTip nativo de aparecer por cima do Popup de grupo
                e.Handled = true;
            }
        }

        private void AppButton_OnMouseEnter(object sender, MouseEventArgs e)
        {
            if (Window == null || Host == null)
                return;

            if (Settings.Instance.CombineTaskbarButtons && Host.GetGroupWindows(Window).Count > 1)
            {
                EnsureHoverTimers();
                _hoverCloseTimer.Stop();
                if (_groupPopup?.IsOpen != true)
                    _hoverOpenTimer.Start();
            }
        }

        private void AppButton_OnMouseLeave(object sender, MouseEventArgs e)
        {
            _hoverOpenTimer?.Stop();
            if (_groupPopup?.IsOpen == true)
            {
                EnsureHoverTimers();
                _hoverCloseTimer.Start();
            }
        }

        private void ShowGroupPopup()
        {
            if (Window == null || Host == null)
                return;

            var group = Host.GetGroupWindows(Window);
            if (group.Count <= 1)
                return;

            CloseGroupPopup();

            var cardTargets = new List<(FrameworkElement Area, IntPtr SrcHandle)>();

            var popup = new Popup
            {
                PlacementTarget = AppButton,
                Placement = PlacementMode.Top,
                StaysOpen = true,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Fade,
                VerticalOffset = -4
            };

            var outerBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(245, 28, 28, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(180, 95, 95, 105)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6)
            };

            outerBorder.MouseEnter += (_, _) => _hoverCloseTimer?.Stop();
            outerBorder.MouseLeave += (_, _) =>
            {
                EnsureHoverTimers();
                _hoverCloseTimer.Start();
            };

            var stack = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };

            foreach (var w in group)
            {
                var target = w;
                var isActive = target.State == ApplicationWindow.WindowState.Active;

                var header = new Grid { Margin = new Thickness(2, 0, 2, 4) };
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var iconImg = new Image
                {
                    Source = target.Icon,
                    Width = 14,
                    Height = 14,
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(iconImg, 0);

                var titleText = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(target.Title) ? "(Sem título)" : target.Title,
                    Foreground = Brushes.White,
                    FontSize = 11,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleText, 1);

                header.Children.Add(iconImg);
                header.Children.Add(titleText);

                var previewArea = new Border
                {
                    Width = 196,
                    Height = 112,
                    Background = new SolidColorBrush(Color.FromArgb(160, 15, 15, 18)),
                    CornerRadius = new CornerRadius(3)
                };

                var cardContent = new StackPanel();
                cardContent.Children.Add(header);
                cardContent.Children.Add(previewArea);

                var card = new Border
                {
                    Width = 208,
                    Background = new SolidColorBrush(isActive ? Color.FromArgb(95, 85, 145, 235) : Color.FromArgb(30, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(isActive ? Color.FromArgb(220, 110, 175, 255) : Colors.Transparent),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Margin = new Thickness(3, 0, 3, 0),
                    Padding = new Thickness(5),
                    Cursor = Cursors.Hand,
                    Child = cardContent
                };

                cardTargets.Add((previewArea, target.Handle));

                card.MouseEnter += (_, _) =>
                {
                    card.Background = new SolidColorBrush(Color.FromArgb(100, 255, 255, 255));
                };
                card.MouseLeave += (_, _) =>
                {
                    card.Background = new SolidColorBrush(isActive ? Color.FromArgb(95, 85, 145, 235) : Color.FromArgb(30, 255, 255, 255));
                };
                card.MouseLeftButtonUp += (_, _) =>
                {
                    CloseGroupPopup();
                    _lastActiveGroupWindow = target;
                    if (target.State == ApplicationWindow.WindowState.Active && target.CanMinimize)
                        target.Minimize();
                    else
                        target.BringToFront();
                };

                stack.Children.Add(card);
            }

            outerBorder.Child = stack;
            popup.Child = outerBorder;
            _groupPopup = popup;

            popup.Opened += (_, _) =>
            {
                outerBorder.UpdateLayout();
                popup.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                {
                    if (!(PresentationSource.FromVisual(outerBorder) is HwndSource hwndSource))
                        return;

                    IntPtr destHwnd = hwndSource.Handle;
                    var dpi = VisualTreeHelper.GetDpi(outerBorder);

                    foreach (var (area, srcHandle) in cardTargets)
                    {
                        if (DwmRegisterThumbnail(destHwnd, srcHandle, out IntPtr thumbId) == 0 && thumbId != IntPtr.Zero)
                        {
                            _activeThumbs.Add(thumbId);

                            Point pt = area.TransformToAncestor(hwndSource.RootVisual).Transform(new Point(0, 0));
                            var props = new DWM_THUMBNAIL_PROPERTIES
                            {
                                dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
                                opacity = 255,
                                fVisible = true,
                                fSourceClientAreaOnly = false,
                                rcDestination = new RECT
                                {
                                    Left = (int)Math.Round(pt.X * dpi.DpiScaleX),
                                    Top = (int)Math.Round(pt.Y * dpi.DpiScaleY),
                                    Right = (int)Math.Round((pt.X + area.ActualWidth) * dpi.DpiScaleX),
                                    Bottom = (int)Math.Round((pt.Y + area.ActualHeight) * dpi.DpiScaleY)
                                }
                            };
                            DwmUpdateThumbnailProperties(thumbId, ref props);
                        }
                    }
                }), DispatcherPriority.Loaded);
            };

            popup.Closed += (_, _) => UnregisterAllThumbs();
            popup.IsOpen = true;
        }

        private void AppButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (Window == null || Host == null)
                return;

            ManagedShell.WindowsTasks.ApplicationWindow targetWindow = Window;

            if (Settings.Instance.CombineTaskbarButtons)
            {
                var group = Host.GetGroupWindows(Window);
                if (group.Count > 1)
                {
                    _hoverOpenTimer?.Stop();
                    

                    // Prioridade: 1) janela do grupo que esta ativa agora, 2) ultima janela usada registrada, 3) Window base
                    var activeInGroup = System.Linq.Enumerable.FirstOrDefault(group, w => w.State == ApplicationWindow.WindowState.Active);
                    if (activeInGroup != null)
                    {
                        targetWindow = activeInGroup;
                    }
                    else if (_lastActiveGroupWindow != null && group.Contains(_lastActiveGroupWindow))
                    {
                        targetWindow = _lastActiveGroupWindow;
                    }

                    _lastActiveGroupWindow = targetWindow;

                    bool isTargetActive = (_pressedActiveGroupWindow != null && ReferenceEquals(targetWindow, _pressedActiveGroupWindow)) ||
                                          targetWindow.State == ApplicationWindow.WindowState.Active ||
                                          (ReferenceEquals(targetWindow, Window) && PressedWindowState == ApplicationWindow.WindowState.Active);

                    _pressedActiveGroupWindow = null;

                    if (isTargetActive)
                    {
                        if (_groupPopup?.IsOpen == true)
                            CloseGroupPopup();
                        else
                            ShowGroupPopup();
                    }
                    else
                    {
                        CloseGroupPopup();
                        targetWindow.BringToFront();
                    }
                    return;
                }
            }

            if (PressedWindowState == ApplicationWindow.WindowState.Active && Window.CanMinimize)
            {
                Window.Minimize();
            }
            else
            {
                Window.BringToFront();
            }
        }


        private void AppButton_OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Settings.Instance.TaskWheelAction == TaskWheelActionOption.DoNothing || (Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                return;
            }

            if (e.Delta > 0)
            {
                // SetForegroundWindow can fail if the process doesn't have foreground rights
                // We need to trigger a keyboard event for Windows to grant us this ability
                // The key code of 0xE8 is unassigned, so no apps should handle it
                var input = new NativeMethods.INPUT[]
                {
                    new() { type = NativeMethods.INPUT_KEYBOARD, mkhi = new() { ki = new() { wVk = 0xE8 } } },
                    new() { type = NativeMethods.INPUT_KEYBOARD, mkhi = new() { ki = new() { wVk = 0xE8, dwFlags = NativeMethods.KEYEVENTF_KEYUP } } }
                };
                NativeMethods.SendInput((uint)input.Length, input, Marshal.SizeOf<NativeMethods.INPUT>());
                Window?.BringToFront();
            }
            else if (Window?.CanMinimize == true)
            {
                Window?.Minimize();
            }
            e.Handled = true;
        }

        private void AppButton_OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _pressedActiveGroupWindow = null;
            if (Settings.Instance.CombineTaskbarButtons && Window != null && Host != null)
            {
                var group = Host.GetGroupWindows(Window);
                if (group.Count > 1)
                {
                    _pressedActiveGroupWindow = System.Linq.Enumerable.FirstOrDefault(group, w => w.State == ApplicationWindow.WindowState.Active);
                }
            }
            if (e.ChangedButton == MouseButton.Left)
            {
                PressedWindowState = Window.State;
            }
        }

        private void AppButton_OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle)
            {
                if (Window == null || Settings.Instance.TaskMiddleClickAction == TaskMiddleClickOption.DoNothing)
                {
                    return;
                }
                if (Settings.Instance.TaskMiddleClickAction == TaskMiddleClickOption.CloseTask !=
                    (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift)))
                {
                    Window?.Close();
                }
                else
                {
                    ShellHelper.StartProcess(Window.IsUWP ? "appx:" + Window.AppUserModelID : Window.WinFileName);
                }
            }
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.Theme))
            {
                SetStyle();
            }
        }

        private void AppButton_OnDragEnter(object sender, DragEventArgs e)
        {
            dragHandler?.OnDragEnter(e);
        }

        private void AppButton_OnDragLeave(object sender, DragEventArgs e)
        {
            dragHandler?.OnDragLeave();
        }

        private void ContextMenu_OpenedOrClosed(object sender, RoutedEventArgs e)
        {
            BindingOperations.GetMultiBindingExpression(AppButton, StyleProperty).UpdateTarget();
        }
    }
}








