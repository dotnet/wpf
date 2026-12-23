// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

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

    private sealed class MenuHost : IDisposable
    {
        private readonly Window _window;
        private readonly Button _button = new();

        public MenuHost()
        {
            // Open the menu away from the mouse, wherever that is, so that a mouse event is always outside it
            Menu = new ContextMenu
            {
                IsEnabled = false,
                PlacementTarget = _button,
                Placement = Primitives.PlacementMode.MousePoint,
                HorizontalOffset = 50,
                VerticalOffset = 50
            };
            Menu.Items.Add(new MenuItem { Width = 100, Height = 20 });

            // The menu closes when the application is deactivated, so don't activate it
            _window = new Window
            {
                Content = _button,
                Width = 300,
                Height = 200,
                ShowActivated = false,
                ShowInTaskbar = false
            };
            _window.Show();
            Open();
        }

        public ContextMenu Menu { get; }

        public void Open()
        {
            Menu.IsOpen = true;

            // The popup raises Opened asynchronously
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.True(Menu.IsOpen);
        }

        /// <summary>Sends a key through the input manager and returns true if it did not reach the application.</summary>
        public bool Press(Key key)
        {
            KeyEventArgs e = new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(_window), Environment.TickCount, key)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            };

            bool received = false;
            ProcessInputEventHandler postProcess = (_, args) => received |= args.StagingItem.Input == e;
            InputManager.Current.PostProcessInput += postProcess;
            try
            {
                InputManager.Current.ProcessInput(e);
            }
            finally
            {
                InputManager.Current.PostProcessInput -= postProcess;
            }

            return !received;
        }

        public void MouseDown(MouseButton button)
        {
            InputManager.Current.ProcessInput(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, button)
            {
                RoutedEvent = Mouse.PreviewMouseDownEvent
            });
        }

        public void Dispose()
        {
            Menu.IsOpen = false;
            _window.Close();
        }
    }
}
