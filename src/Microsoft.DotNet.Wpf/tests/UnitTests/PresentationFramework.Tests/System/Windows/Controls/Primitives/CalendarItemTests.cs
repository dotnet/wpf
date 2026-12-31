// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace System.Windows.Controls.Primitives;

public sealed class CalendarItemTests
{
    [WpfTheory]
    [InlineData(CalendarSelectionMode.SingleDate)]
    [InlineData(CalendarSelectionMode.SingleRange)]
    [InlineData(CalendarSelectionMode.MultipleRange)]
    [InlineData(CalendarSelectionMode.None)]
    public void MouseUp_OnDay_ReleasesMouse(CalendarSelectionMode selectionMode)
    {
        DateTime date = new(2026, 8, 12);
        Calendar calendar = new() { DisplayDate = date, SelectionMode = selectionMode };
        using HwndSource window = new(new HwndSourceParameters("Calendar", 300, 300)) { RootVisual = calendar };
        calendar.UpdateLayout();
        CalendarDayButton? day = Find<CalendarDayButton>(calendar, date);
        Assert.NotNull(day);

        try
        {
            Raise(day, Mouse.MouseDownEvent);
            Assert.IsType<CalendarItem>(Mouse.Captured);

            Raise(day, Mouse.MouseUpEvent);
            Assert.Null(Mouse.Captured);
            Assert.Equal(selectionMode == CalendarSelectionMode.None ? null : date, calendar.SelectedDate);
        }
        finally
        {
            Mouse.Capture(null);
        }
    }

    private static T? Find<T>(DependencyObject root, DateTime date) where T : FrameworkElement
    {
        if (root is T element && Equals(element.DataContext, date))
        {
            return element;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (Find<T>(VisualTreeHelper.GetChild(root, i), date) is T found)
            {
                return found;
            }
        }

        return null;
    }

    private static void Raise(UIElement element, RoutedEvent routedEvent) =>
        element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routedEvent });
}
