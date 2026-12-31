// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace System.Windows.Controls;

public sealed class CalendarTests
{
    [WpfFact]
    public void DisplayDate_OneWayBinding_SurvivesChoosingAMonth()
    {
        DateSource source = new() { Date = new DateTime(2026, 5, 5) };
        Calendar calendar = new() { DisplayMode = CalendarMode.Decade };
        calendar.SetBinding(Calendar.DisplayDateProperty, new Binding(nameof(DateSource.Date)) { Source = source, Mode = BindingMode.OneWay });

        using HwndSource window = new(new HwndSourceParameters("Calendar", 300, 300)) { RootVisual = calendar };
        calendar.UpdateLayout();

        Choose(calendar, new DateTime(2024, 1, 1));
        Assert.Equal(CalendarMode.Year, calendar.DisplayMode);
        Assert.Equal(2024, calendar.DisplayDate.Year);

        calendar.UpdateLayout();
        Choose(calendar, new DateTime(2024, 3, 1));
        Assert.Equal(CalendarMode.Month, calendar.DisplayMode);
        Assert.Equal(3, calendar.DisplayDate.Month);

        Assert.NotNull(calendar.GetBindingExpression(Calendar.DisplayDateProperty));
        source.Date = new DateTime(2026, 12, 23);
        Assert.Equal(source.Date, calendar.DisplayDate);
    }

    private static void Choose(Calendar calendar, DateTime date)
    {
        CalendarButton? button = Find<CalendarButton>(calendar, date);
        Assert.NotNull(button);
        Raise(button, Mouse.MouseDownEvent);
        Raise(button, Mouse.MouseUpEvent);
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

    public sealed class DateSource : INotifyPropertyChanged
    {
        private DateTime _date;

        public event PropertyChangedEventHandler? PropertyChanged;

        public DateTime Date
        {
            get => _date;
            set
            {
                _date = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Date)));
            }
        }
    }
}
