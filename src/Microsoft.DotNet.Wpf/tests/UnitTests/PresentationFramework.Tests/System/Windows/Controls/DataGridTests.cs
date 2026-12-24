// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Interop;

namespace System.Windows.Controls;

public sealed class DataGridTests
{
    [WpfTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemsSource_ChangeWhileSortedRowIsEdited_EndsEdit(bool handlerRefuses)
    {
        ObservableCollection<Person> people = [new("b"), new("a")];
        using HwndSource window = Show(people, out DataGrid grid);
        grid.Items.SortDescriptions.Add(new SortDescription(nameof(Person.Name), ListSortDirection.Ascending));
        grid.UpdateLayout();
        if (handlerRefuses)
        {
            grid.RowEditEnding += (_, e) => e.Cancel = true;
        }

        BeginEdit(grid, people[0]);
        Assert.True(View(grid).IsEditingItem);

        Person other = new("c");
        grid.ItemsSource = new ObservableCollection<Person> { other };

        Assert.False(View(grid).IsEditingItem);
        Assert.Empty(grid.Items.SortDescriptions);
        Assert.Same(other, grid.Items[0]);
        Assert.Equal("b", people[0].Name);

        // The view of the previous items is not left in the edit either.
        Assert.False(((IEditableCollectionView)CollectionViewSource.GetDefaultView(people)).IsEditingItem);
    }

    [WpfTheory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public void ItemsSource_ChangeInEditEndingHandler_ShowsNewItems(bool rowEvent, bool onlyOnCommit, bool sorted)
    {
        ObservableCollection<Person> people = [new("b"), new("a")];
        using HwndSource window = Show(people, out DataGrid grid);
        if (sorted)
        {
            grid.Items.SortDescriptions.Add(new SortDescription(nameof(Person.Name), ListSortDirection.Ascending));
            grid.UpdateLayout();
        }

        Person other = new("c");
        int callCount = 0;
        if (rowEvent)
        {
            grid.RowEditEnding += (_, e) => Load(e.EditAction);
        }
        else
        {
            grid.CellEditEnding += (_, e) => Load(e.EditAction);
        }

        BeginEdit(grid, people[0]);
        ((TextBox)grid.Columns[0].GetCellContent(people[0])).Text = "typed";
        grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);

        Assert.Same(other, grid.Items[0]);
        Assert.Empty(grid.Items.SortDescriptions);
        if (!sorted)
        {
            // Nothing has to end the edit here, so it goes on: the row is committed after its event. In the event of the
            // cell, its value is not in the item yet, and the cell is gone with the previous items.
            Assert.Equal(1, callCount);
            Assert.Equal(rowEvent ? "typed" : "b", people[0].Name);
        }

        void Load(DataGridEditAction action)
        {
            // Ending the edit must not raise the event for the same edit without end.
            Assert.True(++callCount < 10);
            if (!onlyOnCommit || action == DataGridEditAction.Commit)
            {
                grid.ItemsSource = new ObservableCollection<Person> { other };
            }
        }
    }

    [WpfFact]
    public void IsEnabled_FalseWhileRowIsAdded_CancelsNewRow()
    {
        ObservableCollection<Person> people = [new("a"), new("b")];
        using HwndSource window = Show(people, out DataGrid grid);
        BeginEdit(grid, CollectionView.NewItemPlaceholder);
        Assert.True(View(grid).IsAddingNew);

        List<DataGridEditAction> actions = [];
        grid.RowEditEnding += (_, e) => actions.Add(e.EditAction);
        grid.IsEnabled = false;

        Assert.False(View(grid).IsAddingNew);
        Assert.Equal(NewItemPlaceholderPosition.None, View(grid).NewItemPlaceholderPosition);
        Assert.Equal(2, people.Count);
        Assert.Equal([DataGridEditAction.Cancel], actions);

        // A row can be added again when the grid is enabled.
        grid.IsEnabled = true;
        grid.UpdateLayout();
        Assert.Equal(NewItemPlaceholderPosition.AtEnd, View(grid).NewItemPlaceholderPosition);
        BeginEdit(grid, CollectionView.NewItemPlaceholder);
        Assert.True(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        Assert.Equal(3, people.Count);
    }

    [WpfFact]
    public void CanUserAddRows_FalseWhileRowIsAdded_CancelsNewRow()
    {
        ObservableCollection<Person> people = [new("a")];
        using HwndSource window = Show(people, out DataGrid grid);
        BeginEdit(grid, CollectionView.NewItemPlaceholder);
        Assert.True(View(grid).IsAddingNew);

        grid.CanUserAddRows = false;

        Assert.False(View(grid).IsAddingNew);
        Assert.Single(people);
        Assert.Single(grid.Items);
    }

    [WpfFact]
    public void IsEnabled_FalseWhileRowIsEdited_KeepsEdit()
    {
        ObservableCollection<Person> people = [new("a"), new("b")];
        using HwndSource window = Show(people, out DataGrid grid);
        BeginEdit(grid, people[0]);

        grid.IsEnabled = false;

        Assert.True(View(grid).IsEditingItem);
    }

    private static IEditableCollectionView View(DataGrid grid) => grid.Items;

    private static HwndSource Show(ObservableCollection<Person> people, out DataGrid grid)
    {
        grid = new()
        {
            AutoGenerateColumns = false,
            ItemsSource = people
        };

        grid.Columns.Add(new DataGridTextColumn { Width = 100, Binding = new Binding(nameof(Person.Name)) });
        HwndSource window = new(new HwndSourceParameters("DataGrid", 300, 200)) { RootVisual = grid };
        grid.UpdateLayout();
        return window;
    }

    private static void BeginEdit(DataGrid grid, object item)
    {
        grid.CurrentCell = new DataGridCellInfo(item, grid.Columns[0]);
        grid.Focus();
        Assert.True(grid.BeginEdit());
        grid.UpdateLayout();
    }

    public sealed class Person
    {
        public Person() : this(string.Empty) { }

        public Person(string name) => Name = name;

        public string Name { get; set; }
    }
}
