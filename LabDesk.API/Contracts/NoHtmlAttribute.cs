using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace LabDesk.API.Contracts;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed partial class NoHtmlAttribute : ValidationAttribute
{
    public NoHtmlAttribute() : base("HTML tags and comments are not allowed.")
    {
    }

    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return true;
        }

        return value is not string text || !HtmlPattern().IsMatch(text);
    }

    [GeneratedRegex(@"<[a-zA-Z/!]")]
    private static partial Regex HtmlPattern();
}
