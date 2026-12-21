using LabDesk.Domain.Entities;

namespace LabDesk.Tests.Domain;

public sealed class LabTests
{
    [Fact]
    public void Create_WithEmptyName_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Lab.Create(" ", "Tầng 2"));
    }

    [Fact]
    public void Create_WithValidData_SetsFields()
    {
        var lab = Lab.Create("  Phòng A  ", "  Tầng 2  ");

        Assert.NotEqual(Guid.Empty, lab.Id);
        Assert.Equal("Phòng A", lab.Name);
        Assert.Equal("Tầng 2", lab.Location);
    }

    [Fact]
    public void Create_NameTooLong_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Lab.Create(new string('A', 101), "Tầng 2"));
    }

    [Fact]
    public void Rename_WithEmptyName_ThrowsArgumentException()
    {
        var lab = Lab.Create("Phòng A", "Tầng 2");

        Assert.Throws<ArgumentException>(() => lab.Rename(string.Empty, "Tầng 3"));
        Assert.Equal("Phòng A", lab.Name);
        Assert.Equal("Tầng 2", lab.Location);
    }
}
