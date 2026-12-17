namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The text fields of a submitted form, in the order they were sent.
/// </summary>
/// <remarks>
/// Lookups compare names one by one and never hash them. The names come from the client,
/// and the hash seed of the rendering module is predictable, so a hash table of them could be attacked with collisions.
/// The host limits how many fields a form may have.
/// </remarks>
public sealed class FormFields
{
    private readonly IReadOnlyList<KeyValuePair<string, string>> _fields;

    /// <summary>A form without fields.</summary>
    public static FormFields Empty { get; } = new([]);

    /// <summary>Wraps the fields of a form.</summary>
    public FormFields(IEnumerable<KeyValuePair<string, string>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        _fields = fields.ToList();
    }

    /// <summary>The value of the first field with the given name, or an empty string when the form has no such field.</summary>
    public string this[string name] => Find(name) ?? "";

    /// <summary>Whether the form has a field with the given name.</summary>
    public bool Has(string name) => Find(name) is not null;

    /// <summary>
    /// Reads the form into an object, property by property, and validates it with the attributes of
    /// <see cref="System.ComponentModel.DataAnnotations"/> on those properties, such as <c>[Required]</c> and <c>[StringLength]</c>.
    /// </summary>
    /// <typeparam name="T">A class with a public constructor without parameters. Each public settable property takes the field of the same name, compared without regard to case.</typeparam>
    /// <returns>The object, and the first complaint for each property that could not be read or is not valid.</returns>
    /// <exception cref="InvalidOperationException">
    /// A property has a type that a field does not bind to, or a validation attribute that needs the whole object.
    /// </exception>
    /// <remarks>
    /// A property binds to string, int, long, decimal, double, bool, Guid or DateOnly, or the nullable form of one of them.
    /// Text is taken as sent, without trimming. The message of a complaint comes from the attribute; set <c>ErrorMessage</c> to word it.
    /// </remarks>
    public FormModel<T> Bind<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(FormModelBinder.Members)] T>()
        where T : class, new()
        => FormModelBinder.Bind<T>(this);

    /// <summary>The value of the first field named like a property, without regard to case: the field <c>name</c> is read into the property <c>Name</c>.</summary>
    internal string? FindForProperty(string property)
    {
        foreach (var (fieldName, value) in _fields)
        {
            if (string.Equals(fieldName, property, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private string? Find(string name)
    {
        foreach (var (fieldName, value) in _fields)
        {
            if (string.Equals(fieldName, name, StringComparison.Ordinal))
            {
                return value;
            }
        }

        return null;
    }
}
