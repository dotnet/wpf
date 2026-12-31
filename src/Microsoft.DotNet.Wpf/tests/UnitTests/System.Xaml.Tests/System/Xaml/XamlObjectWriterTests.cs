// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;
using System.Windows.Markup;
using Xunit;

namespace System.Xaml.Tests;

public class XamlObjectWriterTests
{
    [Theory]
    [InlineData("Text")]
    [InlineData("Text<DeferredContentHolder />")]
    public void Parse_DeferredTextContent_ThrowsXamlObjectWriterException(string content)
    {
        // XamlServices.Parse also disposes the writer after the error.
        XamlObjectWriterException exception = Assert.Throws<XamlObjectWriterException>(() => Parse(content));
        Assert.Contains(nameof(DeferredContentHolder.Content), exception.Message);
    }

    [Fact]
    public void Parse_DeferredObjectContent_LoadsContent()
    {
        DeferredContentHolder holder = Parse("<DeferredContentHolder />");
        Assert.Equal([XamlNodeType.StartObject, XamlNodeType.EndObject], holder.Content!.NodeTypes);
    }

    [Fact]
    public void Dispose_IncompleteDeferredTextContent_DoesNotThrow()
    {
        XamlObjectWriter writer = CreateWriterInsideDeferredContent();
        writer.WriteValue("Text");
        writer.Close();
        Assert.Null(Assert.IsType<DeferredContentHolder>(writer.Result).Content);
    }

    [Fact]
    public void WriteValue_DeferredXamlNodeList_LoadsContent()
    {
        XamlObjectWriter writer = CreateWriterInsideDeferredContent();
        var list = new XamlNodeList(writer.SchemaContext);
        list.Writer.WriteValue("Text");
        list.Writer.Close();

        writer.WriteValue(list);
        writer.WriteEndMember();
        writer.WriteEndObject();
        Assert.Equal([XamlNodeType.Value], ((DeferredContentHolder)writer.Result).Content!.NodeTypes);
    }

    private static DeferredContentHolder Parse(string content) => (DeferredContentHolder)XamlServices.Parse(
        $"<DeferredContentHolder xmlns=\"clr-namespace:System.Xaml.Tests;assembly=System.Xaml.Tests\">{content}</DeferredContentHolder>");

    private static XamlObjectWriter CreateWriterInsideDeferredContent()
    {
        var writer = new XamlObjectWriter(new XamlSchemaContext());
        XamlType type = writer.SchemaContext.GetXamlType(typeof(DeferredContentHolder));
        writer.WriteStartObject(type);
        writer.WriteStartMember(type.GetMember(nameof(DeferredContentHolder.Content)));
        return writer;
    }
}

[ContentProperty(nameof(Content))]
public class DeferredContentHolder
{
    [XamlDeferLoad(typeof(DeferredContentLoader), typeof(object))]
    public DeferredContent? Content { get; set; }
}

public class DeferredContent
{
    public List<XamlNodeType> NodeTypes { get; } = [];
}

public class DeferredContentLoader : XamlDeferringLoader
{
    public override object Load(XamlReader xamlReader, IServiceProvider serviceProvider)
    {
        var content = new DeferredContent();
        while (xamlReader.Read())
        {
            content.NodeTypes.Add(xamlReader.NodeType);
        }

        return content;
    }

    public override XamlReader Save(object value, IServiceProvider serviceProvider) => throw new NotSupportedException();
}
