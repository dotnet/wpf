// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Threading;

namespace System.Windows.Controls;

public sealed class ContextMenuTests
{
    [WpfFact]
    public void Disabled_Escape_ClosesMenuAndHandlesKey()
    {
        using MenuHost host = new();

        Assert.True(host.Press(Key.Escape));

        Assert.False(host.Menu.IsOpen);

        // The menu no longer watches the input
        Assert.False(host.Press(Key.Escape));
    }

    [WpfFact]
    public void Disabled_OtherKey_KeepsMenuOpen()
    {
        using MenuHost host = new();

        Assert.False(host.Press(Key.A));

        Assert.True(host.Menu.IsOpen);
    }

    [WpfTheory]
    [InlineData(MouseButton.Left)]
    [InlineData(MouseButton.Right)]
    public void Disabled_MouseDownOutside_ClosesMenu(MouseButton button)
    {
        using MenuHost host = new();

        host.MoveMouseOutsideMenu();
        host.MouseDown(button);

        Assert.False(host.Menu.IsOpen);
    }

    [WpfFact]
    public void Disabled_OpenAgainAfterClose_ClosesMenu()
    {
        using MenuHost host = new();

        for (int i = 0; i < 2; i++)
        {
            Assert.True(host.Press(Key.Escape));
            Assert.False(host.Menu.IsOpen);

            host.Open();
        }

        Assert.True(host.Menu.IsOpen);
    }

    [WpfFact]
    public void EnabledWhileOpen_ClickSubmenuItem_RaisesClick()
    {
        using MenuHost host = new(activate: true);
        host.EnableAndOpenSubmenu();
        int clicks = 0;
        host.SubmenuItem.Click += (_, _) => clicks++;

        host.MoveMouseTo(host.SubmenuItem);
        host.MouseDown(MouseButton.Left);
        Assert.True(host.Menu.IsOpen);
        host.MouseUp(MouseButton.Left);

        Assert.Equal(1, clicks);
        Assert.False(host.Menu.IsOpen);
    }

    [WpfFact]
    public void EnabledWhileOpen_Escape_ClosesOneLevel()
    {
        using MenuHost host = new(activate: true);
        host.EnableAndOpenSubmenu();

        host.Press(Key.Escape);
        Assert.False(host.Item.IsSubmenuOpen);
        Assert.True(host.Menu.IsOpen);

        host.Press(Key.Escape);
        Assert.False(host.Menu.IsOpen);
    }

    [WpfFact]
    public void EnabledWhileOpen_MouseNotMovedOverMenu_MouseDownOutsideClosesMenu()
    {
        using MenuHost host = new();
        host.MoveMouseOutsideMenu();
        host.Menu.IsEnabled = true;

        host.MouseDown(MouseButton.Left);

        Assert.False(host.Menu.IsOpen);
    }

    private sealed class MenuHost : IDisposable
    {
        private readonly Window _window;
        private readonly Button _button = new();
        private readonly NativePoint _initialMousePosition;

        public MenuHost(bool activate = false)
        {
            GetCursorPos(out _initialMousePosition);

            SubmenuItem = new MenuItem { Width = 100, Height = 20 };
            Item = new MenuItem { Width = 100, Height = 20 };
            Item.Items.Add(SubmenuItem);
            Menu = new ContextMenu
            {
                IsEnabled = false,
                PlacementTarget = _button,
                Placement = Primitives.PlacementMode.Bottom
            };
            Menu.Items.Add(Item);

            // The menu closes when the application is deactivated, so only activate it for the tests that need the focus
            _window = new Window
            {
                Content = _button,
                Left = 50,
                Top = 50,
                Width = 300,
                Height = 200,
                ShowActivated = activate,
                ShowInTaskbar = false,
                Topmost = true
            };
            _window.Show();
            if (activate)
            {
                Assert.True(_window.Activate());
                _button.Focus();
            }

            Open();
        }

        public ContextMenu Menu { get; }

        public MenuItem Item { get; }

        public MenuItem SubmenuItem { get; }

        public void Open()
        {
            Menu.IsOpen = true;

            // The popup raises Opened asynchronously
            DoEvents();
            Assert.True(Menu.IsOpen);
        }

        /// <summary>Enables the open menu, moves the mouse over it so that it enters menu mode, and opens its submenu.</summary>
        public void EnableAndOpenSubmenu()
        {
            MoveMouseOutsideMenu();
            Menu.IsEnabled = true;
            MoveMouseTo(Item);
            WaitFor(() => Menu.IsMouseCaptureWithin);

            Item.IsSubmenuOpen = true;
            DoEvents();
            Assert.True(SubmenuItem.IsVisible);
        }

        public void MoveMouseTo(FrameworkElement element)
        {
            MoveMouse(element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2)));
            WaitFor(() => element.IsMouseOver);
        }

        /// <summary>Moves the mouse over the window, above the menu that is below the button.</summary>
        public void MoveMouseOutsideMenu()
        {
            MoveMouse(_button.PointToScreen(new Point(5, 5)));
            WaitFor(() => !Menu.IsMouseOver);
        }

        private static void MoveMouse(Point point)
        {
            Assert.True(SetCursorPos((int)point.X, (int)point.Y));
            DoEvents();
        }

        /// <summary>Processes messages until the condition is true: Windows delivers a mouse move with a delay.</summary>
        private static void WaitFor(Func<bool> condition)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (!condition() && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
            {
                Thread.Sleep(10);
                DoEvents();
            }

            Assert.True(condition());
        }

        private static void DoEvents() =>
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        /// <summary>Sends a key through the input manager and returns true if it was handled.</summary>
        public bool Press(Key key)
        {
            bool handled = InputManager.Current.ProcessInput(
                new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(_window), Environment.TickCount, key)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                });
            DoEvents();

            return handled;
        }

        public void MouseDown(MouseButton button) => SendMouseButton(button, Mouse.PreviewMouseDownEvent);

        public void MouseUp(MouseButton button) => SendMouseButton(button, Mouse.PreviewMouseUpEvent);

        private static void SendMouseButton(MouseButton button, RoutedEvent routedEvent)
        {
            InputManager.Current.ProcessInput(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button)
            {
                RoutedEvent = routedEvent
            });
            DoEvents();
        }

        public void Dispose()
        {
            Menu.IsOpen = false;
            _window.Close();
            SetCursorPos(_initialMousePosition.X, _initialMousePosition.Y);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);
    }
}
