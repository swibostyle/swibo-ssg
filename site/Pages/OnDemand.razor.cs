using Microsoft.AspNetCore.Components;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Docs.Pages;

public partial class OnDemand
{
    private DateTimeOffset? _lastSubmission;

    [Inject]
    public HostCalls Host { get; set; } = default!;

    /// <summary>Asks the host when the form of <see cref="Form"/> was last submitted at this location, before the page is rendered.</summary>
    protected override async Task OnParametersSetAsync()
        => _lastSubmission = FormHandler.ParseTime(await Host.RecallAsync(FormHandler.LastSubmissionKey));
}
