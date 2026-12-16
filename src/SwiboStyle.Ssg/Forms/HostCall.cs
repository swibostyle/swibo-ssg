namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Something a handler asks the host to do, because the rendering module cannot reach anything outside itself.
/// </summary>
/// <remarks>
/// A call is data. The handler describes it, the host performs it, and the handler continues with the <see cref="HostCallResult"/>.
/// Handlers usually make calls through <see cref="HostCalls"/>.
/// </remarks>
public abstract record HostCall
{
    private protected HostCall()
    {
    }

    /// <summary>Sends an HTTP <c>POST</c> request with form fields as its body.</summary>
    public static HostCall PostForm(HostText url, IEnumerable<KeyValuePair<string, HostText>> fields)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(fields);
        return new PostFormCall(url, fields.ToList());
    }

    /// <summary>Sends an HTTP <c>POST</c> request with JSON text as its body.</summary>
    public static HostCall PostJson(HostText url, string json)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(json);
        return new PostJsonCall(url, json);
    }

    /// <summary>
    /// Sends an HTTP <c>GET</c> request. The fields are appended to the URL as its query string.
    /// The result has the status and the text of the response.
    /// </summary>
    public static HostCall Get(HostText url, IEnumerable<KeyValuePair<string, HostText>>? query = null, string? accept = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        return new GetCall(url, query?.ToList() ?? [], accept);
    }

    /// <summary>Reads a note left by <see cref="Remember"/>. The result has the note as its body, or no body when there is none.</summary>
    public static HostCall Recall(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return new RecallCall(key);
    }

    /// <summary>
    /// Leaves a note that <see cref="Recall"/> finds until it expires.
    /// The host keeps notes on a best-effort basis: a note can be lost early, and is not shared between all locations of the host.
    /// </summary>
    public static HostCall Remember(string key, string note, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(note);
        ArgumentOutOfRangeException.ThrowIfLessThan(lifetime, TimeSpan.FromSeconds(1));
        return new RememberCall(key, note, (int)Math.Min(lifetime.TotalSeconds, int.MaxValue));
    }

    /// <summary>
    /// Runs SQL statements on a database of the host, all or none of them. The result has, as JSON, the rows of each statement in order.
    /// </summary>
    /// <param name="database">The name under which the database is configured on the host.</param>
    /// <param name="statements">The statements, at least one.</param>
    public static HostCall Database(string database, IEnumerable<DatabaseStatement> statements)
    {
        ArgumentException.ThrowIfNullOrEmpty(database);
        ArgumentNullException.ThrowIfNull(statements);
        var list = statements.ToList();
        ArgumentOutOfRangeException.ThrowIfZero(list.Count, nameof(statements));
        return new DatabaseCall(database, list);
    }

    /// <summary>Tells whether two texts are the same, without either of them entering the module. The result is completed when they are.</summary>
    public static HostCall Match(HostText text, HostText expected)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(expected);
        return new MatchCall(text, expected);
    }

    /// <summary>Runs a model of the host's inference service. The result has the model's answer as JSON.</summary>
    /// <param name="service">The name under which the service is configured on the host.</param>
    /// <param name="model">The name of the model.</param>
    /// <param name="inputJson">The input of the model, as JSON.</param>
    public static HostCall RunModel(string service, string model, string inputJson)
    {
        ArgumentException.ThrowIfNullOrEmpty(service);
        ArgumentException.ThrowIfNullOrEmpty(model);
        ArgumentException.ThrowIfNullOrEmpty(inputJson);
        return new RunModelCall(service, model, inputJson);
    }

    /// <summary>Stores an object in a bucket of the host, replacing what is there under the same key.</summary>
    /// <param name="bucket">The name under which the bucket is configured on the host.</param>
    /// <param name="key">The key of the object.</param>
    /// <param name="content">The bytes of the object.</param>
    /// <param name="contentType">The content type the object is served with.</param>
    public static HostCall PutObject(string bucket, string key, ReadOnlyMemory<byte> content, string contentType)
    {
        ArgumentException.ThrowIfNullOrEmpty(bucket);
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentException.ThrowIfNullOrEmpty(contentType);
        return new PutObjectCall(bucket, key, content, contentType);
    }

    /// <summary>
    /// Asks the host to run a task of the site after the answer has been sent. The answer does not wait for it.
    /// </summary>
    /// <param name="path">The path of a task mapped with <see cref="OnDemandRouter.MapTask(string, Delegate)"/>.</param>
    public static HostCall StartTask(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return new StartTaskCall(path);
    }
}

internal sealed record PostFormCall(HostText Url, IReadOnlyList<KeyValuePair<string, HostText>> Fields) : HostCall;

internal sealed record PostJsonCall(HostText Url, string Json) : HostCall;

internal sealed record GetCall(HostText Url, IReadOnlyList<KeyValuePair<string, HostText>> Query, string? Accept) : HostCall;

internal sealed record RecallCall(string Key) : HostCall;

internal sealed record RememberCall(string Key, string Note, int Seconds) : HostCall;

internal sealed record DatabaseCall(string Name, IReadOnlyList<DatabaseStatement> Statements) : HostCall;

internal sealed record MatchCall(HostText Text, HostText Expected) : HostCall;

internal sealed record RunModelCall(string Service, string Model, string InputJson) : HostCall;

internal sealed record PutObjectCall(string Bucket, string Key, ReadOnlyMemory<byte> Content, string ContentType) : HostCall;

internal sealed record StartTaskCall(string Path) : HostCall;
