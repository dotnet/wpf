// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Controls;
using System.Xaml;

namespace System.Windows.Markup;

public sealed class DestinationTypeTests
{
    private const string Namespaces =
        "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' " +
        "xmlns:t='clr-namespace:System.Windows.Markup;assembly=PresentationFramework.Tests'";

    [WpfTheory]
    [InlineData("Content", typeof(object))]
    [InlineData("Width", typeof(double))]
    public void GetDestinationType_InProvideValue_ReturnsPropertyType(string property, Type expected)
    {
        XamlReader.Parse($"<Button {Namespaces} {property}='{{t:DestinationType}}' />");

        Assert.Equal(expected, DestinationTypeExtension.DestinationType);
    }

    [WpfTheory]
    [InlineData("<DoubleCollection {0}><t:DestinationType /></DoubleCollection>", typeof(double))]
    [InlineData("<ListBox {0}><t:DestinationType /></ListBox>", typeof(object))]
    [InlineData("<ResourceDictionary {0}><t:DestinationType x:Key='key' /></ResourceDictionary>", typeof(object))]
    public void GetDestinationType_InCollection_ReturnsItemType(string xaml, Type expected)
    {
        DestinationTypeExtension.DestinationType = null;

        XamlReader.Parse(xaml.Replace("{0}", Namespaces));

        Assert.Equal(expected, DestinationTypeExtension.DestinationType);
    }

    [WpfFact]
    public void GetDestinationType_InPositionalArgument_ReturnsNull()
    {
        DestinationTypeExtension.DestinationType = typeof(DestinationTypeTests);

        Button button = (Button)XamlReader.Parse($"<Button {Namespaces} Content='{{t:Argument {{t:DestinationType}}}}' />");

        Assert.Equal(1d, button.Content);
        Assert.Null(DestinationTypeExtension.DestinationType);
    }

    [WpfFact]
    public void GetDestinationType_InTemplate_ReturnsPropertyType()
    {
        DestinationTypeExtension.DestinationType = null;
        DataTemplate template = (DataTemplate)XamlReader.Parse(
            $"<DataTemplate {Namespaces}><Button Width='{{t:DestinationType}}' /></DataTemplate>");

        Button button = (Button)template.LoadContent();

        Assert.Equal(1d, button.Width);
        Assert.Equal(typeof(double), DestinationTypeExtension.DestinationType);
    }

    [WpfFact]
    public void GetDestinationType_AtRoot_ReturnsNull()
    {
        DestinationTypeExtension.DestinationType = typeof(DestinationTypeTests);

        XamlReader.Parse($"<t:DestinationType {Namespaces} />");

        Assert.Null(DestinationTypeExtension.DestinationType);
    }

    [WpfFact]
    public void GetDestinationType_AfterLoading_ReturnsNull()
    {
        XamlReader.Parse($"<Button {Namespaces} Content='{{t:DestinationType}}' />");

        Assert.NotNull(DestinationTypeExtension.Provider);
        Assert.Null(DestinationTypeExtension.Provider.GetDestinationType());
    }
}

public sealed class ArgumentExtension : MarkupExtension
{
    private readonly object _argument;

    public ArgumentExtension(object argument) => _argument = argument;

    public override object ProvideValue(IServiceProvider serviceProvider) => _argument;
}

public sealed class DestinationTypeExtension : MarkupExtension
{
    internal static Type? DestinationType { get; set; }

    internal static IDestinationTypeProvider? Provider { get; private set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        Provider = (IDestinationTypeProvider?)serviceProvider.GetService(typeof(IDestinationTypeProvider));
        DestinationType = Provider?.GetDestinationType();
        return 1d;
    }
}
