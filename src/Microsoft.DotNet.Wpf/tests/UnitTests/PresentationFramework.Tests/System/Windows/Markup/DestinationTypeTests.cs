// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Xaml;

namespace System.Windows.Markup;

public sealed class DestinationTypeTests
{
    private const string Namespaces =
        "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        "xmlns:t='clr-namespace:System.Windows.Markup;assembly=PresentationFramework.Tests'";

    [WpfTheory]
    [InlineData("Content", typeof(object))]
    [InlineData("Width", typeof(double))]
    public void GetDestinationType_InProvideValue_ReturnsPropertyType(string property, Type expected)
    {
        XamlReader.Parse($"<Button {Namespaces} {property}='{{t:DestinationType}}' />");

        Assert.Equal(expected, DestinationTypeExtension.DestinationType);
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
