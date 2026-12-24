// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Controls.Primitives;

namespace System.Windows.Controls;

public sealed class PanelLayoutTests
{
    [WpfTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Canvas_ChildInsertedDuringMeasure_IsMeasuredAndArranged(int index)
    {
        LayoutElement added = new();
        LayoutElement sibling = new();
        Canvas canvas = new();
        LayoutElement mutator = new() { Measuring = () => canvas.Children.Insert(index, added) };
        canvas.Children.Add(mutator);
        canvas.Children.Add(sibling);

        Layout(canvas);

        Assert.Equal(3, canvas.Children.Count);
        Assert.Equal(new Size(10, 10), added.RenderSize);

        // Going over the children again doesn't measure the others twice.
        Assert.Equal(1, added.MeasureCount);
        Assert.Equal(1, mutator.MeasureCount);
        Assert.Equal(1, sibling.MeasureCount);
    }

    [WpfFact]
    public void Canvas_ChildReplacedDuringMeasure_IsMeasuredAndArranged()
    {
        LayoutElement added = new();
        Canvas canvas = new();
        canvas.Children.Add(new LayoutElement());
        canvas.Children.Add(new LayoutElement
        {
            Measuring = () =>
            {
                canvas.Children.RemoveAt(0);
                canvas.Children.Insert(0, added);
            }
        });

        Layout(canvas);

        // The arrange measures a child that was not measured, but without space for it.
        Assert.Equal(1, added.MeasureCount);
        Assert.Equal(new Size(10, 10), added.DesiredSize);
        Assert.Equal(new Size(10, 10), added.RenderSize);
    }

    [WpfFact]
    public void Canvas_ChildRemovedDuringMeasure_DoesNotThrow()
    {
        LayoutElement last = new();
        Canvas canvas = new();
        canvas.Children.Add(new LayoutElement { Measuring = () => canvas.Children.Remove(last) });
        canvas.Children.Add(last);

        Layout(canvas);

        Assert.Single(canvas.Children);
        Assert.Equal(0, last.MeasureCount);
    }

    [WpfTheory]
    [InlineData(typeof(Canvas))]
    [InlineData(typeof(UniformGrid))]
    public void Panel_ChildAddedDuringArrange_IsArranged(Type panelType)
    {
        LayoutElement added = new();
        Panel panel = (Panel)Activator.CreateInstance(panelType)!;
        panel.Children.Add(new LayoutElement { Arranging = () => panel.Children.Add(added) });
        panel.Children.Add(new LayoutElement());

        Layout(panel);

        // The next layout measures the new child, if it was not arranged in this one.
        panel.UpdateLayout();
        Assert.Equal(3, panel.Children.Count);
        Assert.True(added.IsArrangeValid);
        Assert.NotEqual(default, added.RenderSize);
    }

    private static void Layout(UIElement element)
    {
        element.Measure(new Size(100, 100));
        element.Arrange(new Rect(0, 0, 100, 100));
    }

    /// <summary>Runs an action the first time that it is measured or arranged.</summary>
    private sealed class LayoutElement : FrameworkElement
    {
        public Action? Measuring { get; set; }

        public Action? Arranging { get; set; }

        public int MeasureCount { get; private set; }

        protected override Size MeasureOverride(Size availableSize)
        {
            MeasureCount++;
            Action? action = Measuring;
            Measuring = null;
            action?.Invoke();
            return new Size(10, 10);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Action? action = Arranging;
            Arranging = null;
            action?.Invoke();
            return finalSize;
        }
    }
}
