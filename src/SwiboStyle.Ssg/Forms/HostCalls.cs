namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What a handler asks its host to do: the only things a handler can <see langword="await"/>.
/// </summary>
/// <remarks>
/// <para>
/// The rendering module cannot reach the network or keep anything by itself. Each call here is described as data and handed to the host,
/// which performs it while the handler is suspended, and the handler continues with the result.
/// Awaiting anything else, such as a timer or <see cref="Task.Run(Action)"/>, never completes there; the request is reported as a failure.
/// </para>
/// <para>
/// A test can pass its own subclass to a handler to stand in for the host.
/// </para>
/// </remarks>
public abstract class HostCalls
{
    /// <summary>Asks the host to perform a call. The task completes with what came of it; it does not fail when the call does.</summary>
    public abstract Task<HostCallResult> CallAsync(HostCall call);

    /// <summary>Sends an HTTP <c>POST</c> request with form fields as its body.</summary>
    public Task<HostCallResult> PostFormAsync(HostText url, IEnumerable<KeyValuePair<string, HostText>> fields)
        => CallAsync(HostCall.PostForm(url, fields));

    /// <summary>Sends an HTTP <c>POST</c> request with JSON text as its body.</summary>
    public Task<HostCallResult> PostJsonAsync(HostText url, string json)
        => CallAsync(HostCall.PostJson(url, json));

    /// <summary>
    /// Sends an HTTP <c>GET</c> request, with the fields as the query string of the URL.
    /// Nothing is sent when a field names a variable that is not configured on the host.
    /// </summary>
    public Task<HostCallResult> GetAsync(HostText url, IEnumerable<KeyValuePair<string, HostText>>? query = null, string? accept = null)
        => CallAsync(HostCall.Get(url, query, accept));

    /// <summary>Reads a note left by <see cref="RememberAsync"/>, or <see langword="null"/> when there is none.</summary>
    public async Task<string?> RecallAsync(string key)
        => (await CallAsync(HostCall.Recall(key)).ConfigureAwait(false)).Body;

    /// <summary>
    /// Leaves a note that <see cref="RecallAsync"/> finds until it expires, and tells whether the host kept it.
    /// The host keeps notes on a best-effort basis: a note can be lost early, and is not shared between all locations of the host.
    /// </summary>
    public async Task<bool> RememberAsync(string key, string note, TimeSpan lifetime)
        => (await CallAsync(HostCall.Remember(key, note, lifetime)).ConfigureAwait(false)).Outcome == HostCallOutcome.Completed;

    /// <summary>Runs one SQL statement on a database of the host and returns its rows.</summary>
    /// <param name="database">The name under which the database is configured on the host.</param>
    /// <param name="sql">The SQL text, with a <c>?</c> for each value.</param>
    /// <param name="parameters">The values, in the order of the placeholders. They are bound, never pasted into the SQL text.</param>
    public async Task<DatabaseResult> QueryAsync(string database, string sql, params DatabaseValue[] parameters)
    {
        var result = await CallAsync(HostCall.Database(database, [new(sql, parameters)])).ConfigureAwait(false);
        return DatabaseResult.FromAll(result) is [var only] ? only : new(DatabaseResult.Failure(result), []);
    }

    /// <summary>
    /// Runs SQL statements on a database of the host, all or none of them, and returns the rows of each in order.
    /// When the host did not run them, the list is empty.
    /// </summary>
    /// <param name="database">The name under which the database is configured on the host.</param>
    /// <param name="statements">The statements, at least one.</param>
    public async Task<DatabaseBatchResult> BatchAsync(string database, IEnumerable<DatabaseStatement> statements)
    {
        var result = await CallAsync(HostCall.Database(database, statements)).ConfigureAwait(false);
        return DatabaseResult.FromAll(result) is { } all
            ? new(HostCallOutcome.Completed, all)
            : new(DatabaseResult.Failure(result), []);
    }

    /// <summary>
    /// Tells whether a text is the expected one, such as the request's bearer token and a secret of the host.
    /// The host compares them in constant time; neither enters the module. An expected text that is not configured matches nothing.
    /// </summary>
    public async Task<bool> MatchesAsync(HostText text, HostText expected)
        => (await CallAsync(HostCall.Match(text, expected)).ConfigureAwait(false)).Outcome == HostCallOutcome.Completed;

    /// <summary>Runs a model of the host's inference service. The body of the result is the model's answer as JSON.</summary>
    public Task<HostCallResult> RunModelAsync(string service, string model, string inputJson)
        => CallAsync(HostCall.RunModel(service, model, inputJson));

    /// <summary>Stores an object in a bucket of the host, and tells whether it was stored.</summary>
    public async Task<bool> PutObjectAsync(string bucket, string key, ReadOnlyMemory<byte> content, string contentType)
        => (await CallAsync(HostCall.PutObject(bucket, key, content, contentType)).ConfigureAwait(false)).Outcome == HostCallOutcome.Completed;

    /// <summary>
    /// Asks the host to run a task of the site after the answer has been sent, and tells whether the host accepted it.
    /// The answer does not wait for the task, and never learns what came of it. A task cannot start another task.
    /// </summary>
    /// <param name="path">The path of a task mapped with <see cref="OnDemandRouter.MapTask(string, Delegate)"/>.</param>
    public async Task<bool> StartTaskAsync(string path)
        => (await CallAsync(HostCall.StartTask(path)).ConfigureAwait(false)).Outcome == HostCallOutcome.Completed;
}

/// <summary>What came of a batch of database statements.</summary>
/// <param name="Outcome">Whether the host ran the statements.</param>
/// <param name="Results">The result of each statement, in order. Empty when the host did not run them.</param>
public sealed record DatabaseBatchResult(HostCallOutcome Outcome, IReadOnlyList<DatabaseResult> Results)
{
    /// <summary>Whether the host ran the statements.</summary>
    public bool IsSuccess => Outcome == HostCallOutcome.Completed;
}
