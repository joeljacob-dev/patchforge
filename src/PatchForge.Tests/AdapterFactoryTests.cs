using PatchForge.Core.Adapters;
using PatchForge.Core.Models;

namespace PatchForge.Tests;

public class AdapterFactoryTests
{
    [Fact]
    public void GetAdapter_ReturnsCorrectAdapterForEachCategory()
    {
        var factory = new AdapterFactory();

        var customization = factory.GetAdapter(PatchCategory.Customization);
        var functionality = factory.GetAdapter(PatchCategory.FunctionalityExtension);
        var binary = factory.GetAdapter(PatchCategory.BinaryModification);

        Assert.NotNull(customization);
        Assert.NotNull(functionality);
        Assert.NotNull(binary);

        Assert.Equal("customization", customization!.AdapterId);
        Assert.Equal("functionality", functionality!.AdapterId);
        Assert.Equal("binary", binary!.AdapterId);
    }

    [Fact]
    public void GetAdapterById_ReturnsCorrectAdapter()
    {
        var factory = new AdapterFactory();

        var adapter = factory.GetAdapterById("binary");

        Assert.NotNull(adapter);
        Assert.Equal(PatchCategory.BinaryModification, adapter!.Category);
    }

    [Fact]
    public void GetAdapterById_UnknownId_ReturnsNull()
    {
        var factory = new AdapterFactory();

        var adapter = factory.GetAdapterById("nonexistent");

        Assert.Null(adapter);
    }

    [Fact]
    public void GetAllAdapters_ReturnsThreeAdapters()
    {
        var factory = new AdapterFactory();

        var adapters = factory.GetAllAdapters().ToList();

        Assert.Equal(3, adapters.Count);
    }
}