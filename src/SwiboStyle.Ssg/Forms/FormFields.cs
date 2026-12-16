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
