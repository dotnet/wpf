// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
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
        using MenuHost host = new();
        host.EnableAndOpenSubmenu();
        int clicks = 0;
        host.SubmenuItem.Click += (_, _) => clicks++;

        host.MoveMouseTo(host.SubmenuItem);
        host.PressLeftButtonOver(host.SubmenuItem);
        Assert.True(host.Menu.IsOpen);
        host.ReleaseLeftButtonOver(host.SubmenuItem);

        Assert.Equal(1, clicks);
        Assert.False(host.Menu.IsOpen);
    }

    [WpfFact]
    public void EnabledWhileOpen_Escape_ClosesOneLevel()
    {
        using MenuHost host = new();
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
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int MK_LBUTTON = 0x0001;

        private readonly Window _window;
        private readonly Button _button = new();
        private readonly NativePoint _initialMousePosition;

        public MenuHost()
        {
            GetCursorPos(out _initialMousePosition);

            SubmenuItem = new MenuItem { Width = 100, Height = 20 };
            Item = new MenuItem { Width = 100, Height = 20 };
            Item.Items.Add(SubmenuItem);
            Menu = new ContextMenu
            {
                IsEnabled = false,
                PlacementTarget = _button,
                Placement = PlacementMode.Bottom
            };
            Menu.Items.Add(Item);

            // The menu closes when the application is deactivated, so do not depend on its activation
            _window = new Window
            {
                Content = _button,
                Left = 50,
                Top = 50,
                Width = 300,
                Height = 200,
                ShowActivated = false,
                ShowInTaskbar = false,
                Topmost = true
            };
            _window.Show();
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

        /// <summary>Enables the open menu, focuses it so that it enters menu mode, and opens its submenu.</summary>
        public void EnableAndOpenSubmenu()
        {
            MoveMouseOutsideMenu();
            Menu.IsEnabled = true;

            // The window of the menu can only take the focus if another window of the thread has it
            Assert.True(_button.Focus());
            Assert.True(Menu.Focus());
            Assert.True(Menu.IsMouseCaptureWithin);

            // Windows does not find a transparent popup under the mouse until it is rendered, on another thread
            Popup popup = Assert.IsType<Popup>(Item.Template.FindName("PART_Popup", Item));
            popup.AllowsTransparency = false;
            Item.IsSubmenuOpen = true;
            DoEvents();
            Assert.True(SubmenuItem.IsVisible);
        }

        public void MoveMouseTo(FrameworkElement element) => SendMouseMessage(element, GetCenter(element), WM_MOUSEMOVE);

        public void PressLeftButtonOver(FrameworkElement element) =>
            SendMouseMessage(element, GetCenter(element), WM_LBUTTONDOWN, MK_LBUTTON);

        public void ReleaseLeftButtonOver(FrameworkElement element) =>
            SendMouseMessage(element, GetCenter(element), WM_LBUTTONUP);

        /// <summary>Moves the mouse over the window, above the menu that is below the button.</summary>
        public void MoveMouseOutsideMenu() => SendMouseMessage(_button, new Point(5, 5), WM_MOUSEMOVE);

        private static Point GetCenter(FrameworkElement element) => new(element.ActualWidth / 2, element.ActualHeight / 2);

        /// <summary>
        ///  Moves the pointer and sends the message to the window of the element: Windows delivers its own mouse messages
        ///  with a delay.
        /// </summary>
        private static void SendMouseMessage(FrameworkElement element, Point position, int message, nint wParam = 0)
        {
            Point screenPosition = element.PointToScreen(position);
            NativePoint point = new() { X = (int)screenPosition.X, Y = (int)screenPosition.Y };
            Assert.True(SetCursorPos(point.X, point.Y));

            nint window = ((HwndSource)PresentationSource.FromVisual(element)).Handle;
            Assert.True(ScreenToClient(window, ref point));
            SendMessage(window, message, wParam, (point.Y << 16) | (point.X & 0xFFFF));
            DoEvents();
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

        /// <summary>Sends a mouse button through the input manager, at the current position of the mouse.</summary>
        public void MouseDown(MouseButton button)
        {
            InputManager.Current.ProcessInput(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button)
            {
                RoutedEvent = Mouse.PreviewMouseDownEvent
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

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(nint window, ref NativePoint point);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
    }
}
