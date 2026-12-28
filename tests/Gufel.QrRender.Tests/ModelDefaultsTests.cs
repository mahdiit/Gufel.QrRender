using System.Drawing;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
using Xunit;

namespace Gufel.QrRender.Tests;

public class ModelDefaultsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    [Fact]
    public void QrLogoDefaultDataIsNonNull()
    {
        var logo = new QrLogo();

        Assert.Equal(string.Empty, logo.Data);
        Assert.False(logo.IsSvg);
        Assert.Equal(SizeF.Empty, logo.LogoSize);
    }

    [Fact]
    public void QrLogoDataIsAnnotatedNonNullable()
    {
        var nullability = new NullabilityInfoContext()
            .Create(typeof(QrLogo).GetProperty(nameof(QrLogo.Data))!);

        Assert.Equal(NullabilityState.NotNull, nullability.ReadState);
    }

    [Fact]
    public void GraphicDataItemRequiredStringsDefaultToEmptyAndOptionalFieldsStayNull()
    {
        var item = new GraphicDataItem();

        Assert.Equal(string.Empty, item.GraphicID);
        Assert.Equal(string.Empty, item.GraphicData);
        Assert.Null(item.TopLeft);
        Assert.Null(item.TopRight);
        Assert.Null(item.BottomLeft);
    }

    [Fact]
    public void GraphicDataItemDeserializationWithOmittedFieldsIsSafe()
    {
        var item = JsonSerializer.Deserialize<GraphicDataItem>(
            """
            {
              "GraphicID": "1-0000",
              "GraphicTypeCode": 3,
              "GraphicData": "<rect />",
              "GraphicSize": 100
            }
            """,
            JsonOptions)!;

        Assert.Equal("1-0000", item.GraphicID);
        Assert.Equal("<rect />", item.GraphicData);
        Assert.Null(item.TopLeft);
        Assert.Null(item.TopRight);
        Assert.Null(item.BottomLeft);

        var defaults = JsonSerializer.Deserialize<GraphicDataItem>("{}", JsonOptions)!;
        Assert.Equal(string.Empty, defaults.GraphicID);
        Assert.Equal(string.Empty, defaults.GraphicData);
    }

    [Fact]
    public void GraphicDataItemNullabilityAnnotationsMatchOptionalTransforms()
    {
        var context = new NullabilityInfoContext();

        Assert.Equal(NullabilityState.NotNull,
            context.Create(typeof(GraphicDataItem).GetProperty(nameof(GraphicDataItem.GraphicID))!).ReadState);
        Assert.Equal(NullabilityState.NotNull,
            context.Create(typeof(GraphicDataItem).GetProperty(nameof(GraphicDataItem.GraphicData))!).ReadState);
        Assert.Equal(NullabilityState.Nullable,
            context.Create(typeof(GraphicDataItem).GetProperty(nameof(GraphicDataItem.TopLeft))!).ReadState);
        Assert.Equal(NullabilityState.Nullable,
            context.Create(typeof(GraphicDataItem).GetProperty(nameof(GraphicDataItem.TopRight))!).ReadState);
        Assert.Equal(NullabilityState.Nullable,
            context.Create(typeof(GraphicDataItem).GetProperty(nameof(GraphicDataItem.BottomLeft))!).ReadState);
    }

    [Fact]
    public void TemplateDataItemOptionalStringsDeserializeAsNull()
    {
        var item = JsonSerializer.Deserialize<TemplateDataItem>("""{ "Code": 1 }""", JsonOptions)!;

        Assert.Equal(1, item.Code);
        Assert.Null(item.BodyColor);
        Assert.Null(item.FrameColor);
        Assert.Null(item.BallColor);
        Assert.Null(item.BackgroundColor);
        Assert.Null(item.Logo);
        Assert.Null(item.Name);
        Assert.Null(item.BodyColorGradient);
        Assert.Null(item.LogoBackground);
        Assert.Null(item.LogoPadding);
    }

    [Fact]
    public void TemplateDataItemOptionalStringsAreAnnotatedNullable()
    {
        var context = new NullabilityInfoContext();
        var propertyNames = new[]
        {
            nameof(TemplateDataItem.BodyColor),
            nameof(TemplateDataItem.FrameColor),
            nameof(TemplateDataItem.BallColor),
            nameof(TemplateDataItem.BackgroundColor),
            nameof(TemplateDataItem.Logo),
            nameof(TemplateDataItem.Name),
            nameof(TemplateDataItem.BodyColorGradient),
            nameof(TemplateDataItem.LogoBackground)
        };

        foreach (var propertyName in propertyNames)
        {
            var nullability = context.Create(typeof(TemplateDataItem).GetProperty(propertyName)!);

            Assert.Equal(NullabilityState.Nullable, nullability.ReadState);
        }
    }
}
