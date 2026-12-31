// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Data;
using System.Windows.Controls;

namespace System.Windows.Data;

public sealed class BindingToItemPropertyTests
{
    [WpfFact]
    public void Target_SetToNull_UpdatesPropertyNamedItem()
    {
        // The binding only looks at the name of the property when System.Data is loaded.
        using DataTable table = new();

        Source source = new() { Item = "a" };
        ListBox list = new() { ItemsSource = new[] { "a", "b" } };
        list.SetBinding(ListBox.SelectedItemProperty, new Binding(nameof(Source.Item)) { Source = source, Mode = BindingMode.TwoWay });
        Assert.Equal("a", list.SelectedItem);

        list.SelectedItem = null;

        Assert.Null(source.Item);
    }

    public sealed class Source : INotifyPropertyChanged
    {
        private object? _item;

        public event PropertyChangedEventHandler? PropertyChanged;

        public object? Item
        {
            get => _item;
            set
            {
                _item = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Item)));
            }
        }
    }
}
