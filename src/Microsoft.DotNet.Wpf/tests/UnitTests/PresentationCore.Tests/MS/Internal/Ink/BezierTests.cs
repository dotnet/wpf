// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Ink;
using System.Windows.Input;

namespace MS.Internal.Ink;

public sealed class BezierTests
{
    private const double Tolerance = 1e-6;
    private const double MiddleSampleTolerance = 0.01;

    [Fact]
    public void GetBezierStylusPoints_ArcWithCloseSamples_StaysOnArc()
    {
        ValidateArc(16);
        ValidateArc(16, 59);
        ValidateArc(3, 29, 39, 59);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetBezierStylusPoints_UnevenTriplet_PreservesRangeAndCorner(bool reverse)
    {
        StylusPoint a = new(0, 0);
        StylusPoint p = new(50, 0);
        StylusPoint c = new(50, 1);
        var input = new StylusPointCollection { reverse ? c : a, p, reverse ? a : c };
        Assert.True(new Bezier().ConstructBezierState(input, 0));
        var stroke = new Stroke(input, new DrawingAttributes
        {
            FitToCurve = true,
            Width = 3,
            Height = 3,
            IgnorePressure = true
        });

        bool keptCorner = false;
        foreach (StylusPoint point in stroke.GetBezierStylusPoints())
        {
            Assert.True(
                double.IsFinite(point.X) && double.IsFinite(point.Y)
                && point.X >= -Tolerance && point.X <= 50 + Tolerance
                && point.Y >= -Tolerance && point.Y <= 1 + Tolerance,
                $"Ink triplet overshoot (reverse: {reverse}).");
            keptCorner |= SamePosition(point, p);
        }

        Assert.True(keptCorner, $"Ink lost the corner (reverse: {reverse}).");
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.5)]
    [InlineData(0.9)]
    public void ConstructBezierState_ThreePointParabola_PassesThroughMiddleSample(double t)
    {
        const double chord = 100;
        StylusPoint a = new(0, 0);
        StylusPoint p = new(chord * t, 0);
        StylusPoint c = new(chord * t, chord * (1 - t));
        var input = new StylusPointCollection { a, p, c };

        var bezier = new Bezier();
        Assert.True(bezier.ConstructBezierState(input, 0));

        double minDistance2 = double.MaxValue;
        foreach (var point in bezier.Flatten(1e-4))
        {
            double dx = point.X - p.X;
            double dy = point.Y - p.Y;
            minDistance2 = Math.Min(minDistance2, dx * dx + dy * dy);
        }

        Assert.True(
            minDistance2 <= MiddleSampleTolerance * MiddleSampleTolerance,
            $"Curve misses the middle sample by {Math.Sqrt(minDistance2)} DIP (t = {t}).");
    }

    [Theory]
    [InlineData(0.09, false)]
    [InlineData(0.11, true)]
    public void ConstructBezierState_ThreePointParabola_MatchesGainBound(double t, bool curved)
    {
        const double chord = 100;
        var input = new StylusPointCollection
        {
            new StylusPoint(0, 0),
            new StylusPoint(chord * t, 0),
            new StylusPoint(chord * t, chord * (1 - t))
        };

        var bezier = new Bezier();
        Assert.True(bezier.ConstructBezierState(input, 0));

        var flattened = bezier.Flatten(1e-4);
        if (curved)
        {
            Assert.True(flattened.Count > 3, $"Curve collapsed to lines (t = {t}).");
        }
        else
        {
            Assert.Equal(3, flattened.Count);
        }

        double minDistance2 = double.MaxValue;
        foreach (var point in flattened)
        {
            double dx = point.X - chord * t;
            double dy = point.Y;
            minDistance2 = Math.Min(minDistance2, dx * dx + dy * dy);
        }

        Assert.True(
            minDistance2 <= MiddleSampleTolerance * MiddleSampleTolerance,
            $"Curve misses the middle sample by {Math.Sqrt(minDistance2)} DIP (t = {t}).");
    }

    [Fact]
    public void ConstructBezierState_CuspBoundedTriplet_PassesMiddleSample()
    {
        double height = 50 * Math.Sqrt(3);
        var input = new StylusPointCollection
        {
            new StylusPoint(0, 0),
            new StylusPoint(100, 0),
            new StylusPoint(150, height),
            new StylusPoint(50, height),
            new StylusPoint(-50, height),
            new StylusPoint(-150, height)
        };

        var bezier = new Bezier();
        Assert.True(bezier.ConstructBezierState(input, 0));

        double minDistance2 = double.MaxValue;
        foreach (var point in bezier.Flatten(1e-4))
        {
            double dx = point.X - 100;
            double dy = point.Y;
            minDistance2 = Math.Min(minDistance2, dx * dx + dy * dy);
        }

        Assert.True(
            minDistance2 <= MiddleSampleTolerance * MiddleSampleTolerance,
            $"Curve misses the cusp-bounded middle sample by {Math.Sqrt(minDistance2)} DIP.");
    }

    private static void ValidateArc(double width, params int[] closeSamples)
    {
        const double radius = 450;
        var input = new StylusPointCollection();
        for (int i = 0; i <= 72; ++i)
        {
            double angle = -Math.PI / 3 - i * Math.PI / 54;
            AddArcPoint(input, angle);
            if (Array.IndexOf(closeSamples, i) >= 0)
            {
                // Both samples are on the arc, just 0.25 DIPs apart. A missing
                // predecessor used to pull this part of the curve over 40 DIPs inward.
                AddArcPoint(input, angle - 0.25 / radius);
            }
        }

        Assert.True(new Bezier().ConstructBezierState(input, 0));

        var stroke = new Stroke(input, new DrawingAttributes
        {
            FitToCurve = true,
            Width = width,
            Height = width,
            IgnorePressure = true
        });
        StylusPointCollection fitted = stroke.GetBezierStylusPoints();
        Assert.True(
            fitted.Count >= 3 && SamePosition(fitted[0], input[0]) && SamePosition(fitted[^1], input[^1]),
            "Ink fitting lost the arc or moved an endpoint.");

        double peak = 0;
        foreach (StylusPoint point in fitted)
        {
            double dx = point.X - 750;
            double dy = point.Y - 570;
            double error = Math.Abs(Math.Sqrt(dx * dx + dy * dy) - radius);
            peak = Math.Max(peak, error);
        }

        Assert.True(
            double.IsFinite(peak) && peak <= 3,
            $"Unexpected ink radius error {peak} DIP (close samples: {closeSamples.Length}).");
    }

    private static void AddArcPoint(StylusPointCollection points, double angle)
    {
        const double radius = 450;
        points.Add(new StylusPoint(750 + radius * Math.Cos(angle), 570 + radius * Math.Sin(angle)));
    }

    private static bool SamePosition(StylusPoint a, StylusPoint b)
    {
        return Math.Abs(a.X - b.X) <= Tolerance && Math.Abs(a.Y - b.Y) <= Tolerance;
    }
}
