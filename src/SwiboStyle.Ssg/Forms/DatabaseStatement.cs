using System.Globalization;
using System.Text.Json;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// A value bound to a <c>?</c> placeholder of a <see cref="DatabaseStatement"/>: text, a number, or nothing.
/// </summary>
/// <remarks>
/// Values are always bound, never pasted into the SQL text, so text from a visitor cannot change the statement.
/// </remarks>
public readonly record struct DatabaseValue
{
    private readonly string? _text;
    private readonly long _integer;
    private readonly double _real;
    private readonly Kind _kind;

    private DatabaseValue(Kind kind, string? text = null, long integer = 0, double real = 0)
    {
        _kind = kind;
        _text = text;
        _integer = integer;
        _real = real;
    }

    // The largest integer a double-precision number holds exactly: 2^53 - 1.
    private const long MaxExactInteger = 9_007_199_254_740_991;

    private enum Kind
    {
        Null,
        Text,
        Integer,
        Real,
    }

    /// <summary>The SQL value <c>NULL</c>.</summary>
    public static DatabaseValue Null => default;

    /// <summary>Binds text, or <c>NULL</c> for <see langword="null"/>.</summary>
    public static implicit operator DatabaseValue(string? text) => text is null ? Null : new(Kind.Text, text: text);

    /// <summary>Binds an integer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The integer is beyond ±(2^53 − 1), which the host cannot bind without changing it.</exception>
    public static implicit operator DatabaseValue(long number)
        => number is >= -MaxExactInteger and <= MaxExactInteger
            ? new(Kind.Integer, integer: number)
            : throw new ArgumentOutOfRangeException(
                nameof(number),
                number,
                "The host binds numbers as double-precision values, which would change an integer this large. Pass it as text and convert it in the statement, for example with CAST(? AS INTEGER).");

    /// <summary>Binds an integer.</summary>
    public static implicit operator DatabaseValue(int number) => new(Kind.Integer, integer: number);

    /// <summary>Binds a floating-point number.</summary>
    public static implicit operator DatabaseValue(double number) => new(Kind.Real, real: number);

    /// <summary>Binds <c>1</c> or <c>0</c>.</summary>
    public static implicit operator DatabaseValue(bool flag) => new(Kind.Integer, integer: flag ? 1 : 0);

    internal void WriteTo(Utf8JsonWriter writer)
    {
        switch (_kind)
        {
            case Kind.Text:
                writer.WriteStringValue(_text);
                break;
            case Kind.Integer:
                writer.WriteNumberValue(_integer);
                break;
            case Kind.Real:
                writer.WriteNumberValue(_real);
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }

    /// <inheritdoc />
    public override string ToString()
        => _kind switch
        {
            Kind.Text => _text!,
            Kind.Integer => _integer.ToString(CultureInfo.InvariantCulture),
            Kind.Real => _real.ToString(CultureInfo.InvariantCulture),
            _ => "NULL",
        };
}

/// <summary>
/// One SQL statement with the values for its <c>?</c> placeholders, in order.
/// </summary>
public sealed record DatabaseStatement
{
    /// <summary>Creates a statement.</summary>
    /// <param name="sql">The SQL text, with a <c>?</c> for each value.</param>
    /// <param name="parameters">The values, in the order of the placeholders.</param>
    public DatabaseStatement(string sql, params DatabaseValue[] parameters)
    {
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        Sql = sql;
        Parameters = [.. parameters];
    }

    /// <summary>The SQL text.</summary>
    public string Sql { get; }

    /// <summary>The values for the placeholders.</summary>
    public IReadOnlyList<DatabaseValue> Parameters { get; }
}

/// <summary>
/// What came of a database statement: its rows, when the host ran it.
/// </summary>
/// <param name="Outcome">Whether the host ran the statement.</param>
/// <param name="Rows">The rows the statement returned. Empty when it returned none or was not run.</param>
public sealed record DatabaseResult(HostCallOutcome Outcome, IReadOnlyList<DatabaseRow> Rows)
{
    /// <summary>Whether the host ran the statement.</summary>
    public bool IsSuccess => Outcome == HostCallOutcome.Completed;

    /// <summary>Reads the rows of each statement from what the host reported, or <see langword="null"/> when the host did not run them.</summary>
    internal static IReadOnlyList<DatabaseResult>? FromAll(HostCallResult result)
    {
        if (result.Outcome != HostCallOutcome.Completed || result.Body is null)
        {
            return null;
        }

        try
        {
            using var parsed = JsonDocument.Parse(result.Body);
            return parsed.RootElement.Clone().EnumerateArray().Select(rows => new DatabaseResult(HostCallOutcome.Completed, RowsOf(rows))).ToList();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The outcome to report when the host answered, but not with rows.</summary>
    internal static HostCallOutcome Failure(HostCallResult result)
        => result.Outcome == HostCallOutcome.Completed ? HostCallOutcome.Failed : result.Outcome;

    private static List<DatabaseRow> RowsOf(JsonElement rows) => rows.EnumerateArray().Select(row => new DatabaseRow(row)).ToList();
}

/// <summary>
/// One row of a <see cref="DatabaseResult"/>. Columns are looked up by name.
/// </summary>
public sealed class DatabaseRow
{
    private readonly JsonElement _row;

    internal DatabaseRow(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A database row is not an object.");
        }

        _row = row;
    }

    /// <summary>The text in a column, or <see langword="null"/> when the row has no such column or it holds <c>NULL</c>. A number is returned as its digits.</summary>
    public string? GetString(string column)
        => _row.TryGetProperty(column, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;

    /// <summary>The integer in a column, or <see langword="null"/> when the row has no such column or it holds something else.</summary>
    public long? GetInt64(string column)
        => _row.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;

    /// <summary>The number in a column, or <see langword="null"/> when the row has no such column or it holds something else.</summary>
    public double? GetDouble(string column)
        => _row.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
}
