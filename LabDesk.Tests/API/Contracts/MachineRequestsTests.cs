using System.ComponentModel.DataAnnotations;
using LabDesk.API.Contracts;

namespace LabDesk.Tests.API.Contracts;

public class MachineRequestsTests
{
    [Theory]
    [InlineData("PC-01")]
    [InlineData("  PC 01\t")]
    [InlineData("123456789012345678901234567890")]
    [InlineData("  123456789012345678901234567890  ")]
    public void ValidCode_IsTrimmedBeforeValidation(string code)
    {
        var request = new CreateMachineRequest { Code = code };

        Assert.Empty(Validate(request));
        Assert.Equal(code.Trim(), request.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public void MissingOrBlankCode_IsRejected(string? code)
    {
        var request = new CreateMachineRequest { Code = code! };

        var error = Assert.Single(Validate(request));
        Assert.Equal("Machine code is required.", error.ErrorMessage);
    }

    [Theory]
    [InlineData("1234567890123456789012345678901")]
    [InlineData("  1234567890123456789012345678901  ")]
    public void CodeWith31CharactersAfterTrim_IsRejected(string code)
    {
        var request = new CreateMachineRequest { Code = code };

        var error = Assert.Single(Validate(request));
        Assert.Equal("Machine code is too long.", error.ErrorMessage);
    }

    private static List<ValidationResult> Validate(CreateMachineRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }
}
