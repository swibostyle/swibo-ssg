using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// A submitted form read into a type of the site, and what its validation attributes say about it.
/// </summary>
/// <typeparam name="T">The type the form was read into.</typeparam>
/// <param name="Value">The form as an object. A field that could not be read leaves its property as it was created.</param>
/// <param name="Errors">The first complaint for each property that is not valid, by property name. Empty when the form is valid.</param>
public sealed record FormModel<T>(T Value, IReadOnlyDictionary<string, string> Errors)
{
    /// <summary>Whether every property was read and passed its validation attributes.</summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>The complaint about a property, or <see langword="null"/> when it is valid.</summary>
    public string? ErrorFor(string property) => Errors.GetValueOrDefault(property);
}

/// <summary>
/// Reads a form into an object and validates it with the attributes of <see cref="System.ComponentModel.DataAnnotations"/>.
/// </summary>
internal static class FormModelBinder
{
    public const DynamicallyAccessedMemberTypes Members
        = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    public static FormModel<T> Bind<[DynamicallyAccessedMembers(Members)] T>(FormFields form)
        where T : class, new()
    {
        var value = new T();
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.SetMethod is not { IsPublic: true } || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            var displayName = property.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? property.Name;
            var text = form.FindForProperty(property.Name);
            if (text is not null && !TryRead(property, value, text))
            {
                errors[property.Name] = $"The value of {displayName} is not valid.";
                continue;
            }

            if (Complaint(property, property.GetValue(value), displayName) is { } complaint)
            {
                errors[property.Name] = complaint;
            }
        }

        return new(value, errors);
    }

    private static bool TryRead(PropertyInfo property, object target, string text)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(string))
        {
            property.SetValue(target, text);
            return true;
        }

        // An empty field of another type is a field left blank: the property keeps its initial value, and [Required] decides.
        if (text.Length == 0)
        {
            return true;
        }

        object? read = type switch
        {
            _ when type == typeof(int) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null,
            _ when type == typeof(long) => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null,
            _ when type == typeof(decimal) => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null,
            _ when type == typeof(double) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null,
            _ when type == typeof(bool) => text is "on" or "true" or "True" ? true : text is "false" or "False" ? false : null,
            _ when type == typeof(Guid) => Guid.TryParse(text, out var id) ? id : null,
            _ when type == typeof(DateOnly) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
            _ => throw new InvalidOperationException(
                $"The property {property.DeclaringType}.{property.Name} is a {property.PropertyType}. A form field binds to string, int, long, decimal, double, bool, Guid or DateOnly."),
        };
        if (read is null)
        {
            return false;
        }

        property.SetValue(target, read);
        return true;
    }

    /// <summary>
    /// Asks each validation attribute of a property about its value alone.
    /// An attribute that needs the whole object, such as one that compares two properties, is not supported:
    /// giving it the object would make it look up members through reflection that trimming may have removed.
    /// </summary>
    private static string? Complaint(PropertyInfo property, object? value, string displayName)
    {
        foreach (var attribute in property.GetCustomAttributes<ValidationAttribute>(inherit: true))
        {
            if (attribute.RequiresValidationContext)
            {
                throw new InvalidOperationException(
                    $"{attribute.GetType().Name} on {property.DeclaringType}.{property.Name} needs the whole object to decide, which is not supported. Check it in the handler.");
            }

            if (!attribute.IsValid(value))
            {
                return attribute.FormatErrorMessage(displayName);
            }
        }

        return null;
    }
}
