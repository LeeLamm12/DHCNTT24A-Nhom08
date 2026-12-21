using LabDesk.Application.Common;

namespace LabDesk.Tests.Application;

public sealed class PageRequestTests
{
    [Fact]
    public void Constructor_WithNoValues_UsesDefaults()
    {
        var request = new PageRequest();

        Assert.Equal(1, request.Page);
        Assert.Equal(20, request.PageSize);
        Assert.Equal(0, request.Skip);
    }

    [Fact]
    public void Constructor_WithValidValues_ComputesSkip()
    {
        var request = new PageRequest(page: 3, pageSize: 10);

        Assert.Equal(20, request.Skip);
    }

    [Fact]
    public void Constructor_WithPageBelowOne_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRequest(page: 0));
    }

    [Fact]
    public void Constructor_WithPageSizeAboveMaximum_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRequest(pageSize: 101));
    }
}
