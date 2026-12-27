using System.Xml;
using FluentValidation;

namespace FurnitureCostApi.Validators;

public static class NameRule
{
    /// <summary>A name is saved in PostgreSQL and drawn in an SVG file, so it cannot contain characters that one of them refuses.</summary>
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule)
        => rule.NotEmpty().MaximumLength(100)
            .Must(name => name is null || name.All(c => !char.IsControl(c) && (XmlConvert.IsXmlChar(c) || char.IsSurrogate(c))))
            .WithMessage("'{PropertyName}' contains a character that is not allowed.");
}
